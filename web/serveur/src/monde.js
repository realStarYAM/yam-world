// Autorité du jeu en ligne : mêmes règles et mêmes messages que Monde.cs. Toute intention passe par execute(),
// qui valide la forme, le débit puis la règle. Le client n'annonce jamais un solde, un prix ou une récompense.
import { D, Cars, Furniture, Moves, Rooms, Games, Emotes, has, isNum, int, clamp, copy, flat, area, areaOf, inside, kind, article, price, eventAt, cityKind, cleanLook, Worlds, baseOf, local } from "./catalogue.js";
import { Grille, WALK, RUN, DIRS, dirOf, along, same, gap, key, minus } from "./grille.js";
import * as V from "./voitures.js";
import * as P from "./profil.js";
import * as F from "./filtre.js";
import { Fusion, MOST } from "./fusion.js";
import { tranche, ecrit, DUOS, duoPermis } from "./ages.js";
import { Aide, manuel } from "./aide.js";
import { Actions, FORMES, readPlace, placeId, lotOf, vipOn, vipItem } from "./modules.js";

const REACH = 1.9, CAPACITY = 30, HOME_CAP = 60, BUS_PLACES = 12, HAND_TIME = 30, REFUS = 300;
const set = (s) => new Set(s.split(" "));
const NOT_DRIVING = set("move run interact collect emote shake duo aide car_try car_pick car_buy bus_board");
const NOT_RIDING = set("move run interact collect shake duo aide car_enter car_try car_buy car_home bus_board");
const ok = (data = {}) => ({ ok: true, error: "", data });
const err = (error) => ({ ok: false, error, data: {} });
const hex = (n) => [...crypto.getRandomValues(new Uint8Array(n))].map((b) => b.toString(16).padStart(2, "0")).join("");

/** Actions autorisées et type exact de chaque champ : i entier, f nombre, s texte, t texte long, b booléen, d objet. */
const SHAPES = Object.fromEntries(Object.entries({
  hello: "lang:s?", set_world: "lang:s", create_profile: "name:s look:d", set_look: "look:d", buy: "item:s", shop_buy: "item:s cur:s price:i order:s", shop_gift: "", travel: "room:s",
  move: "x:i y:i", run: "x:i y:i", interact: "uid:i", collect: "uid:i", emote: "id:s", shake: "id:s", duo: "id:s kind:s", duo_no: "id:s", set_duos: "mode:i", aide: "id:s", aide_stop: "", aide_mode: "on:i", set_access: "mode:i", chat: "text:s", quick: "index:i",
  home_place: "item:s x:i y:i rot:i", home_move: "uid:i x:i y:i rot:i", home_store: "uid:i", home_style: "floor:i wall:i", home_open: "open:b",
  block: "id:s", unblock: "id:s", report: "id:s reason:s msg:s?", set_guided: "on:b", game_start: "game:s", game_finish: "token:s score:i", fusion_finish: "token:s moves:t",
  car_enter: "", car_lights: "beam:i blink:i", car_exit: "", car_home: "", car_try: "car:s", car_buy: "car:s", car_pick: "car:s paint:i", car_move: "x:f y:f a:f v:f",
  car_style: "car:s light:i glow:i cloth:i", car_hit: "zone:i force:f", car_repair: "car:s", bus_door: "open:b", bus_board: "id:s", bus_leave: "",
  ...FORMES,
}).map(([k, s]) => [k, s.split(" ").filter(Boolean).map((f) => f.split(":"))]));

function shapeOk(p, shape) {
  if (p === null || typeof p !== "object" || Array.isArray(p) || Object.keys(p).length !== shape.filter(([k, t]) => t !== "s?" || has(p, k)).length) return false;
  return shape.every(([k, t]) => {
    if (!has(p, k)) return t === "s?"; // champ facultatif : une ancienne version du jeu ne l'envoie pas
    const v = p[k];
    switch (t) {
      case "i": return Number.isInteger(v) && Math.abs(v) < 2147483648;
      case "f": return isNum(v);
      case "b": return typeof v === "boolean";
      case "s": case "s?": return typeof v === "string" && v.length <= 400;
      case "t": return typeof v === "string" && v.length <= MOST;
      default: return v !== null && typeof v === "object" && !Array.isArray(v) && Object.keys(v).length <= 64;
    }
  });
}

/** Joueur présent. */
class Seance {
  constructor(pid, profile, bot) {
    Object.assign(this, { pid, profile, bot, room: "", state: "", bus: "", car: null, dirty: false, path: [], t0: 0, speed: WALK, tile: [0, 0], dir: 0, place: -1, game: "", token: "", dance: "", hand: "", handKind: "", handAt: 0, aide: null, refus: new Map(), naissance: "", gameT0: 0, carAt: 0, carRoom: 0, carFast: 0, carFastAt: 0, carTiles: [], notice: "", counted: 0, petOn: false, vipShown: undefined });
    this.limiter = new P.Debit();
  }
  get look() { return this.profile.look; }
  get garage() { return this.profile.garage; }
  get name() { return this.profile.name; }
  get carId() { return this.car?.id ?? ""; }
}

export class Monde {
  /**
   * emit(pid, événement, données) ; save(pid, profil, important) ; proof(pid, genre, trouvé) garde une trace à vérifier par une personne ;
   * report(signalement) ; receipt(pid, reçu) ; clock() en secondes ; random() entre 0 et 1.
   */
  constructor({ emit, save, proof, report, receipt, blocking, placeKept, admin, clock = () => Date.now() / 1000, random = Math.random, token = () => hex(12) }) {
    Object.assign(this, { emit, store: save, proof, reporter: report, receipt: receipt ?? (() => {}), blocking: blocking ?? (() => {}), placeKept: placeKept ?? (() => {}), adminId: admin ?? (() => ""), clock, random, newToken: token });
    this.sessions = new Map();
    this.rooms = new Map();
    this.places = new Map(); // fiches publiques des maisons et des terrains
    this.away = new Map(); // profils d'hôtes absents, lus pour une visite
    this.event = eventAt(clock());
    this.pickupUid = 0;
    this.tPickup = this.tDance = this.tSave = 0;
  }
  now() { return this.clock(); }

  // --- Rôles : ADMIN, puis YVIP, puis NORMAL. Toujours calculés ici, jamais lus dans une demande ni dans un profil. ---
  /** Un seul compte, désigné par son identifiant dans la configuration du serveur. Un pseudonyme ne compte jamais. */
  isAdmin(pid) { const id = this.adminId(); return typeof id === "string" && /^[0-9a-f]{16}$/.test(id) && pid === id; }
  roleOf(pid) { const s = this.sessions.get(pid); return this.isAdmin(pid) ? "admin" : s && vipOn(s.profile, this.now()) ? "yvip" : "normal"; }
  /** Tranche d'âge d'une personne présente, d'après la date gardée par le serveur. Aucune demande ne peut la donner. */
  ageOf(s) { return s.bot ? "" : tranche(s.naissance, this.now()); }
  /** Pourquoi cette personne ne peut pas écrire, ou "". */
  silence(s) { const a = this.ageOf(s); return ecrit(a) ? "" : a === "" ? "age_ask" : "age_chat"; }
  /** Événement du calendrier, ou celui que l'administrateur a lancé. */
  eventNow() {
    const f = this.forced, e = f && f.until > this.now() ? D.EVENTS.find((x) => x.id === f.id) : null;
    return e ? { ...e, ends_at: f.until } : eventAt(this.now());
  }

  // --- Connexion ---
  connect(pid, profile, bot = false, naissance = "") {
    if (this.sessions.has(pid)) this.disconnect(pid);
    const s = new Seance(pid, profile, bot);
    s.naissance = naissance;
    if (!bot && this.isAdmin(pid)) P.illimites.add(profile);
    this.sessions.set(pid, s);
    this.away.delete(pid);
    // Des visiteurs étaient déjà là pendant l'absence de l'hôte.
    for (const [id, room] of this.rooms) { const at = readPlace(id), h = at?.owner === pid ? lotOf(profile, at.n) : null; if (h) this.rebuild(room, h); }
    if (s.name !== "") this.allPlaced(s);
    return s;
  }
  disconnect(pid) {
    const s = this.sessions.get(pid);
    if (!s) return;
    this.leave(s);
    this.save(s, true);
    for (const id of [...this.rooms.keys()]) if (readPlace(id)?.owner === pid) this.dropRoom(id);
    this.sessions.delete(pid);
  }
  /** Profil d'un hôte, présent ou lu pour une visite. */
  host(pid) { return this.sessions.get(pid)?.profile ?? this.away.get(pid) ?? null; }
  saveAll() { for (const s of this.sessions.values()) this.save(s); }

  // --- Point d'entrée ---
  execute(pid, action, payload) {
    const s = this.sessions.get(pid);
    if (!s) return err("no_session");
    if (typeof action !== "string" || !has(SHAPES, action) || !shapeOk(payload, SHAPES[action])) return err("bad_request");
    if (!s.limiter.allow(action, this.now())) return err("too_fast");
    if (s.name === "" && action !== "hello" && action !== "create_profile") return err("no_profile");
    if (s.state === "drive" && NOT_DRIVING.has(action)) return err("driving");
    if (s.state === "bus" && (NOT_RIDING.has(action) || (action === "emote" && payload.id.startsWith("dance")))) return err("riding");
    if (!s.bot && !P.balanced(s.profile)) {
      this.proof(pid, "solde", { coins: s.profile.coins, iams: s.profile.iams, books_coins: P.expected(s.profile, "coins"), books_iams: P.expected(s.profile, "iams") });
      P.restore(s.profile);
      this.touch(s);
      if (action !== "hello") return err("bad_books");
    }
    P.rollDay(s.profile, this.now());
    this.vipCheck(s);
    return this[action](s, payload);
  }

  /** Place du monde de cette personne : là où elle arrive et où l'on revient. */
  square(s) { return local(s.profile.world, "plaza"); }
  set_world(s, { lang }) {
    if (!Worlds.includes(lang)) return err("bad_request");
    s.profile.world = lang;
    this.touch(s);
    return ok();
  }
  hello(s, p = {}) {
    // Première connexion : le monde de départ suit la langue du jeu. Ensuite, seul « set_world » le change.
    if (!s.profile.world && Worlds.includes(p.lang)) { s.profile.world = p.lang; this.touch(s); }
    if (s.name !== "" && s.room === "") this.enter(s, this.square(s));
    const d = { profile: this.privateView(s), room: s.room !== "" ? this.snapshot(s) : {}, event: { ...this.event }, now: this.now() };
    if (s.notice) { d.notice = s.notice; s.notice = ""; }
    return ok(d);
  }
  create_profile(s, p) {
    if (s.name !== "") return err("already_created");
    const bad = F.checkName(p.name);
    if (bad) return err(bad);
    const look = cleanLook(p.look, s.profile.wear);
    if (!look) return err("bad_look");
    s.profile.name = F.clean(p.name);
    s.profile.look = look;
    const gift = P.gift(s.profile, this.now());
    this.allPlaced(s);
    this.touch(s);
    this.save(s, true);
    const res = this.hello(s);
    if (gift) res.data.gift = { coins: D.START_COINS, iams: D.START_IAMS };
    return res;
  }
  set_look(s, p) {
    const look = cleanLook(p.look, s.profile.wear);
    if (!look) return err("bad_look");
    // Changer de fauteuil met fin à l'aide en cours.
    if (s.aide && (look.chair === "") === !s.aide.a) this.finAide(s);
    else if (s.aide && !s.aide.a && manuel(look.chair) !== s.aide.push) this.finAide(s);
    this.dressed(s, s.profile.look, look);
    s.profile.look = look;
    this.touch(s);
    if (s.room !== "") this.cast(s.room, "look", { id: s.pid, look }, s.pid);
    return ok();
  }

  // --- YAM Shop ---
  buy(s, p) {
    const k = kind(p.item);
    return k === "wear" || k === "furniture" ? this.purchase(s, p.item, "", price(p.item), hex(16)) : err("not_for_sale");
  }
  shop_buy(s, p) {
    if ((p.cur !== "" && p.cur !== "iams") || !/^[a-f0-9]{32}$/.test(p.order)) return err("bad_request");
    return this.purchase(s, p.item, p.cur, p.price, p.order);
  }
  /** Un achat vérifie tout avant de payer. Le même numéro de confirmation ne paie et ne donne jamais deux fois. */
  purchase(s, item, cur, asked, order) {
    const done = P.receipt(s.profile, order);
    if (done) return done.item === item && done.cur === cur ? ok({ again: true }) : err("bad_request");
    const k = kind(item), cost = price(item, cur);
    if (k === "" || cost <= 0) return err("not_for_sale");
    if (vipItem(item) && !vipOn(s.profile, this.now())) return err("vip_only");
    if (asked !== cost) return err("price_changed");
    const had = P.count(s.profile, item);
    if (k !== "furniture" && had > 0) return err("already_owned");
    if (had >= 999) return err("too_many");
    if (!P.pay(s.profile, -cost, "Achat : " + article(item).name, this.now(), cur)) return err(cur === "iams" ? "too_poor_iams" : "too_poor");
    if (k === "wear") s.profile.wear.push(item);
    else if (k === "move") s.profile.moves.push(item);
    else if (k === "car") s.garage.cars[item] = Cars.CARS[item].paint;
    else s.profile.furniture[item] = had + 1;
    P.sign(s.profile, order, item, cur, cost, this.now());
    this.receipt(s.pid, s.profile.orders.at(-1));
    this.touch(s);
    this.save(s, true);
    return ok();
  }
  shop_gift(s) {
    if (!P.dayGift(s.profile, this.now())) return err("gift_done");
    this.touch(s);
    this.save(s, true);
    return ok({ gain: D.SHOP.gift });
  }

  // --- Lieux et déplacements ---
  travel(s, p) {
    let id = p.room;
    if (id === "home") id = "home:" + s.pid;
    if (id === s.room) return err("already_there");
    if (id.startsWith("home:")) {
      const at = readPlace(id), h = at && this.host(at.owner), home = h && lotOf(h, at.n);
      // Un lieu fermé, inconnu ou bloqué donne la même réponse, pour ne pas révéler un blocage.
      if (!home || (at.owner !== s.pid && (!home.open || has(h.blocked, s.pid) || has(s.profile.blocked, at.owner)))) return err("home_closed");
    } else if (!has(Rooms, id)) return err("bad_request");
    if (this.room(id).members.length >= CAPACITY) return err("room_full");
    this.enter(s, id);
    this.visited(s, id);
    return ok({ room: this.snapshot(s) });
  }
  move(s, p) { return this.go(s, p, WALK); }
  run(s, p) { return this.go(s, p, RUN); }
  go(s, p, speed) {
    if (s.aide) return this.goAide(s, p);
    const grid = this.room(s.room).grid;
    let goal = [p.x, p.y];
    if (grid.solid(goal)) return err("no_path");
    goal = this.spareTile(s, goal);
    const start = this.tileOf(s), was = grid.solid(start), front = [start[0] + DIRS[s.dir][0], start[1] + DIRS[s.dir][1]];
    let path = [];
    // On quitte un siège par l'avant, jamais à travers le dossier.
    if (was && grid.free(front)) { path = grid.path(front, goal); if (path.length) path.unshift(start); }
    if (!path.length) {
      grid.block(start, false);
      path = grid.path(start, goal);
      grid.block(start, was);
    }
    if (!path.length) return err("no_path");
    this.walked(s);
    Object.assign(s, { path, counted: 0, t0: this.now(), speed, state: "", tile: goal });
    if (path.length > 1) s.dir = dirOf(minus(path.at(-1), path.at(-2)), s.dir);
    this.cast(s.room, "move", { id: s.pid, path, speed }, s.pid);
    return ok();
  }
  taken(s, ...ignored) { return new Set(this.room(s.room).members.filter((m) => m !== s.pid && !ignored.includes(this.sessions.get(m).state)).map((m) => key(this.sessions.get(m).tile))); }
  /** Case voulue, ou la plus proche où personne ne se tient ni ne se rend. */
  spareTile(s, want) {
    const taken = this.taken(s, "sit", "drive", "bus");
    if (!taken.has(key(want))) return want;
    const grid = this.room(s.room).grid;
    let best = want, least = Infinity;
    for (let x = want[0] - 3; x <= want[0] + 3; x++)
      for (let y = want[1] - 3; y <= want[1] + 3; y++) {
        const t = [x, y], d = gap(t, want);
        if (d < least && grid.free(t) && !taken.has(key(t)) && grid.path(want, t).length) { best = t; least = d; }
      }
    return best;
  }
  tileOf(s) { return s.path.length === 0 ? s.tile : along(s.path, this.now() - s.t0, s.speed); }

  interact(s, p) {
    const it = this.room(s.room).items.find((o) => o.uid === p.uid);
    if (!it) return err("gone");
    if (!this.near(s, areaOf(it))) return err("too_far");
    const def = Furniture[it.item];
    if (def.seat) return this.sit(s, it);
    switch (def.use ?? "") {
      case "daily": return this.daily(s);
      case "dance": return this.emote(s, { id: "dance" });
      case "": return err("nothing");
      default: return ok({ open: def.use });
    }
  }
  sit(s, it) {
    const from = this.tileOf(s), r = areaOf(it), room = this.room(s.room);
    let best = null;
    for (let y = r.y; y < r.y + r.h; y++)
      for (let x = r.x; x < r.x + r.w; x++) {
        const t = [x, y];
        if (!room.members.some((m) => m !== s.pid && this.sessions.get(m).state === "sit" && same(this.sessions.get(m).tile, t)) && (!best || gap(t, from) < gap(best, from))) best = t;
      }
    if (!best) return err("seat_taken");
    this.finAide(s);
    const chair = s.look.chair !== "";
    // En fauteuil roulant, on se gare à côté du siège, tourné du même côté.
    s.tile = chair ? this.spareTile(s, from) : best;
    this.walked(s);
    s.path = [];
    s.dir = (it.rot + 1) % 4;
    s.state = chair ? "" : "sit";
    this.cast(s.room, "state", this.pose(s), s.pid);
    return ok();
  }
  daily(s) {
    if (s.profile.daily_done) return err("daily_done");
    s.profile.daily_done = true;
    P.pay(s.profile, D.DAILY_BONUS, "Vœu du jour", this.now());
    this.touch(s);
    this.save(s, true);
    return ok({ gain: D.DAILY_BONUS });
  }
  collect(s, p) {
    const room = this.room(s.room), at = room.pickups.get(p.uid);
    if (!at) return err("gone");
    if (!this.near(s, { x: at[0], y: at[1], w: 1, h: 1 })) return err("too_far");
    const gain = Math.min(5, D.EVENT_DAILY_CAP - s.profile.event_today);
    if (gain <= 0) return err("event_cap");
    room.pickups.delete(p.uid);
    this.eventGain(s, gain, "Igname dorée");
    this.cast(s.room, "pickup_gone", { uid: p.uid });
    return ok({ gain });
  }
  emote(s, { id }) {
    if (!Emotes.has(id)) return err("bad_request");
    if (!s.bot && has(Moves, id) && !s.profile.moves.includes(id)) return err("move_locked");
    if (id.startsWith("dance")) {
      this.finAide(s);
      this.walked(s);
      if (s.path.length) s.tile = this.spareTile(s, this.tileOf(s));
      s.path = [];
      s.state = "dance";
      s.dance = id.length > 6 ? id.slice(6) : "";
      this.cast(s.room, "state", this.pose(s), s.pid);
    } else {
      if (s.state === "dance") s.state = "";
      this.cast(s.room, "emote", { id: s.pid, emote: id }, s.pid);
      if (["hello", "wave", "bigwave"].includes(id)) this.step(s, "greet", 1, s.room);
    }
    return ok();
  }
  offering(s) { return s.hand !== "" && this.now() - s.handAt < HAND_TIME; }
  shake(s, { id }) { return this.duo(s, { id, kind: "main" }); }
  /**
   * Interaction à deux, seulement si les deux la proposent, sur deux cases voisines.
   * Âge, réglage et refus récent donnent la même réponse : on ne devine ni l'âge ni la raison d'une autre personne.
   */
  duo(s, { id, kind: k }) {
    const o = this.sessions.get(id);
    if (!has(DUOS, k) || id === s.pid || !o || o.room !== s.room || this.blocked(s.pid, id)) return err("bad_request");
    const tendre = DUOS[k].tendre === true, veut = (q) => q.profile.duos > (tendre ? 1 : 0);
    if (!veut(s)) return err("duo_off");
    if (tendre && this.ageOf(s) !== "adulte") return err("duo_adult");
    if (!veut(o) || !duoPermis(k, this.ageOf(s), this.ageOf(o)) || this.now() < (o.refus.get(s.pid) ?? 0)) return err("duo_closed");
    const ready = (q) => q.state === "" || q.state === "dance";
    if (!ready(s) || !ready(o)) return err("busy");
    const again = s.hand === id && s.handKind === k && this.offering(s), both = o.hand === s.pid && o.handKind === k && this.offering(o);
    s.hand = id;
    s.handKind = k;
    s.refus.delete(id); // on propose ou on accepte : le refus d'avant ne compte plus
    s.handAt = this.now();
    if (!both) {
      if (!again) this.emit(id, k === "main" ? "shake_ask" : "duo_ask", { id: s.pid, name: s.name, ...(k !== "main" && { kind: k }) });
      return ok();
    }
    const a = this.tileOf(s), b = this.tileOf(o);
    if (!same(a, s.tile) || !same(b, o.tile) || (a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 !== 1) return ok();
    this.finAide(s);
    this.finAide(o);
    s.hand = o.hand = s.state = o.state = "";
    s.dir = dirOf(minus(b, a), s.dir);
    o.dir = dirOf(minus(a, b), o.dir);
    if (k === "main") this.cast(s.room, "shake", { a: o.pid, b: s.pid }, s.pid);
    else this.cast(s.room, "duo", { a: o.pid, b: s.pid, kind: k }, s.pid, false, tendre ? (q) => this.ageOf(q) === "adulte" : undefined);
    return ok();
  }
  /** Refus : l'invitation tombe, et cette personne ne peut plus en envoyer pendant cinq minutes. */
  duo_no(s, { id }) {
    const o = this.sessions.get(id);
    if (!o || o.hand !== s.pid || !this.offering(o)) return ok();
    o.hand = "";
    s.refus.set(id, this.now() + REFUS);
    if (!this.blocked(s.pid, id)) this.emit(id, "duo_no", { id: s.pid, name: s.name });
    return ok();
  }
  /** Étape « handicap » de l'avatar : 0 pas encore choisi, 1 sans, 2 avec, 3 préfère ne pas préciser. Jamais montré aux autres. */
  set_access(s, { mode }) {
    if (mode < 0 || mode > 3) return err("bad_request");
    s.profile.access = mode;
    this.touch(s);
    return ok();
  }
  /** 0 : aucune invitation ; 1 : amicales seulement ; 2 : toutes. */
  set_duos(s, { mode }) {
    if (mode < 0 || mode > 2) return err("bad_request");
    s.profile.duos = mode;
    this.touch(s);
    return ok();
  }

  // --- Chat et modération ---
  chat(s, p) {
    const non = this.silence(s);
    if (non) return err(non);
    if (s.profile.guided) return err("guided");
    const { error, text } = this.vet(s, p.text);
    if (error) return err(error);
    this.say(s, text, false);
    return ok();
  }
  /** Contrôle un texte libre, dans le chat comme dans YAMIN : { text } accepté, ou { error }. Trois refus en dix minutes suspendent l'écriture. */
  vet(s, raw, max = F.MAX) {
    const err = (error) => ({ error });
    if (this.now() < s.profile.muted_until) return err("muted");
    const [verdict, text] = F.check(raw, max);
    if (verdict === "empty") return err("bad_request");
    if (verdict === "pii") return err("chat_pii");
    if (verdict === "refuse") {
      const strikes = [...s.profile.strikes.filter((t) => this.now() - t < 600), this.now()], mute = strikes.length >= 3;
      s.profile.strikes = mute ? [] : strikes;
      if (mute) s.profile.muted_until = this.now() + 300;
      this.touch(s);
      return err(mute ? "muted" : "chat_refused");
    }
    return { text };
  }
  quick(s, { index }) {
    const non = this.silence(s);
    if (non) return err(non);
    if (index < 0 || index >= D.QUICK.length) return err("bad_request");
    this.say(s, D.QUICK[index], true);
    return ok();
  }
  say(s, text, safe) {
    const room = this.room(s.room), role = this.roleOf(s.pid);
    const n = (this.spoken = (this.spoken ?? 0) + 1); // numéro du message, pour le signaler lui et pas un autre
    room.log.push({ n, t: Math.trunc(this.now()), id: s.pid, name: s.name, text });
    if (room.log.length > 40) room.log.shift();
    // En chat guidé, on ne reçoit pas non plus de texte libre. Avant 16 ans, on ne reçoit rien.
    for (const pid of [...room.members]) if (!this.blocked(pid, s.pid) && !this.silence(this.sessions.get(pid)) && (safe || !this.sessions.get(pid).profile.guided)) this.emit(pid, "chat", { id: s.pid, name: s.name, text, role, n });
  }
  /** `name` est donné par YAMIN, pour une personne absente du jeu. */
  block(s, { id }, name = "") {
    const other = this.sessions.get(id);
    if (id === s.pid || (!other && !name)) return err("bad_request");
    if (Object.keys(s.profile.blocked).length >= 500) return err("too_many");
    s.profile.blocked[id] = other?.name ?? name;
    if (s.aide?.id === id) this.finAide(s);
    this.blocking(s.pid, id, true);
    this.touch(s);
    this.save(s, true);
    if (!other) return ok();
    if (other.room === s.room) for (const [to, who] of [[s.pid, id], [id, s.pid]]) { this.emit(to, "left", { id: who }); this.emit(to, "car_gone", { id: who }); }
    // Un joueur bloqué ne reste pas dans la maison de celui qui le bloque.
    if (readPlace(other.room)?.owner === s.pid) { this.enter(other, this.square(other)); this.emit(id, "room", { room: this.snapshot(other) }); }
    return ok();
  }
  unblock(s, { id }) {
    if (!has(s.profile.blocked, id)) return err("bad_request");
    delete s.profile.blocked[id];
    this.blocking(s.pid, id, false);
    this.touch(s);
    const o = this.sessions.get(id);
    if (o && o.room === s.room && !this.blocked(id, s.pid))
      for (const [to, who] of [[s, o], [o, s]]) { this.emit(to.pid, "joined", this.publicView(who)); if (who.car?.out) this.emit(to.pid, "car", this.carView(who)); }
    return ok();
  }
  /** msg : numéro du message visé. Son auteur peut déjà être parti : le message suffit. */
  report(s, { id, reason, msg = "" }) {
    const l = s.room === "" ? [] : this.room(s.room).log, seen = msg === "" ? null : l.find((m) => String(m.n) === msg && m.id === id);
    if (id === s.pid || !has(D.REPORT_REASONS, reason) || (msg === "" ? !this.sessions.has(id) : !seen)) return err("bad_request");
    const near = l.filter((m) => m.id === id || m.id === s.pid).slice(-15), context = (seen && !near.includes(seen) ? [seen, ...near] : near).map((m) => (m === seen ? { ...m, seen: true } : m));
    this.reporter({ t: Math.trunc(this.now()), by: s.pid, target: id, target_name: seen?.name ?? this.sessions.get(id).name, reason, room: s.room, context, status: "open" });
    return ok();
  }
  blocked(a, b) { return has(this.sessions.get(a).profile.blocked, b) || has(this.sessions.get(b).profile.blocked, a); }
  set_guided(s, { on }) { s.profile.guided = on; this.touch(s); return ok(); }

  // --- Maison ---
  home_place(s, p) {
    const home = lotOf(s.profile, this.mine(s)), stock = s.profile.furniture, had = has(stock, p.item) ? stock[p.item] : 0;
    if (had < 1) return err("not_owned");
    if (home.items.length >= HOME_CAP) return err("too_many");
    if (!P.canPlace(home, p.item, p.x, p.y, p.rot) || this.occupied(s, p.item, p)) return err("bad_place");
    if (had === 1) delete stock[p.item];
    else stock[p.item] = had - 1;
    home.items.push(P.homeItem(home.next_uid++, p.item, p.x, p.y, p.rot));
    return this.homeChanged(s);
  }
  home_move(s, p) {
    const home = lotOf(s.profile, this.mine(s)), items = home.items, it = items.find((o) => o.uid === p.uid);
    if (!it) return err("gone");
    if (!P.canPlace(home, it.item, p.x, p.y, p.rot, p.uid) || this.occupied(s, it.item, p)) return err("bad_place");
    Object.assign(it, { x: p.x, y: p.y, rot: p.rot });
    return this.homeChanged(s);
  }
  home_store(s, p) {
    const home = lotOf(s.profile, this.mine(s)), items = home.items, i = items.findIndex((o) => o.uid === p.uid);
    if (i < 0) return err("gone");
    const stock = s.profile.furniture, id = items[i].item;
    stock[id] = (has(stock, id) ? stock[id] : 0) + 1;
    items.splice(i, 1);
    return this.homeChanged(s);
  }
  home_style(s, { floor, wall }) {
    if (floor < 0 || floor >= D.FLOORS.length || wall < 0 || wall >= D.WALLS.length) return err("bad_request");
    if ((D.FLOORS[floor].vip || D.WALLS[wall].vip) && !vipOn(s.profile, this.now())) return err("vip_only");
    Object.assign(lotOf(s.profile, this.mine(s)), { floor, wall });
    return this.homeChanged(s);
  }
  home_open(s, { open }) { const n = this.mine(s); lotOf(s.profile, n).open = open; this.touch(s); this.placed(s, n); return ok(); }
  /** Vrai si quelqu'un se tient sous l'emplacement visé. */
  occupied(s, item, p) {
    const room = this.rooms.get(placeId(s.pid, this.mine(s)));
    if (flat(item) || !room) return false;
    const r = area(item, p.x, p.y, p.rot);
    return room.members.some((m) => { const o = this.sessions.get(m); return inside(r, ...this.tileOf(o)) || inside(r, ...o.tile); });
  }
  homeChanged(s) {
    this.touch(s);
    const n = this.mine(s), id = placeId(s.pid, n), room = this.rooms.get(id), home = lotOf(s.profile, n);
    this.placed(s, n);
    if (!room) return ok();
    this.rebuild(room, home);
    for (const pid of [...room.members]) {
      // Un siège a pu disparaître : on relève les personnes assises.
      const m = this.sessions.get(pid);
      if (m.state !== "sit") continue;
      m.state = "";
      if (room.grid.solid(m.tile)) m.tile = [...room.spawn];
      this.cast(id, "state", this.pose(m), pid);
    }
    this.cast(id, "home", { home });
    return ok();
  }
  /** Reprend les meubles et les dimensions d'une maison. */
  rebuild(room, home) {
    room.items = home.items;
    room.spawn = P.door(home);
    room.grid = Grille.build(home.w, home.h, home.items);
  }

  // --- Véhicules : la conduite est simulée par le client, vérifiée ici avant d'être diffusée ---
  carView(s) { return { ...copy(s.car), car: s.carId, id: s.pid, name: s.name, on: s.state === "drive", riders: this.riders(s).map((r) => [r.pid, r.place]) }; }
  garageCar(s) {
    this.dropCar(s);
    const a = s.garage.active;
    this.newCar(s, a, s.garage.cars[a], V.homeSpot(a), false);
  }
  newCar(s, id, paint, spot, test) {
    const st = V.styleOf(s.garage, id);
    s.car = { id, paint, x: spot[0], y: spot[1], a: spot[2], v: 0, test, out: test, beam: 0, blink: 0, door: false, light: st.light, glow: st.glow, cloth: st.cloth, hurt: test ? V.noHurt() : st.hurt, lost: test ? 0 : st.lost };
    Object.assign(s, { carAt: this.now(), carRoom: 2, carFast: 0, carTiles: [] });
  }
  dropCar(s) {
    if (!s.car) return;
    this.unpark(s);
    for (const r of this.riders(s)) this.alight(r);
    s.car = null;
    this.cast(s.room, "car_gone", { id: s.pid }, s.pid);
  }
  park(s) { const g = this.room(s.room).grid; for (const t of V.tiles(s.car)) if (g.free(t)) { g.block(t, true); s.carTiles.push(t); } }
  unpark(s) { for (const t of s.carTiles) this.room(s.room).grid.block(t, false); s.carTiles = []; }
  showCar(s, skipSelf = true) { this.cast(s.room, "car", this.carView(s), s.pid, skipSelf); }
  tellOwner(s) { this.emit(s.pid, "car", this.carView(s)); }
  tellCar(s) { if (s.car.out) this.showCar(s); this.tellOwner(s); }
  nearUse(s, use) { return baseOf(s.room) === "city" && this.room(s.room).items.some((it) => Furniture[it.item].use === use && this.near(s, areaOf(it))); }

  car_enter(s) {
    if (!s.car || s.state === "drive") return err("no_car");
    const t = this.tileOf(s);
    if (V.distance(s.car, [t[0] + 0.5, t[1] + 0.5]) > V.REACH) return err("too_far");
    this.sitIn(s);
    return ok({ car: this.carView(s) });
  }
  sitIn(s) {
    this.finAide(s);
    this.unpark(s);
    s.path = [];
    s.tile = [Math.floor(s.car.x), Math.floor(s.car.y)];
    s.state = "drive";
    s.car.out = true;
    s.carAt = this.now();
    this.cast(s.room, "state", this.pose(s), s.pid);
    this.showCar(s);
  }
  car_move(s, p) {
    if (s.state !== "drive") return err("no_car");
    const c = s.car, t = [Math.floor(p.x), Math.floor(p.y)], top = Cars.CARS[s.carId].top, now = this.now();
    // Réserve de distance, remplie par le temps qui passe : un à-coup est toléré, pas un bond de plus d'une seconde.
    s.carRoom = Math.min(s.carRoom + top * 1.25 * Math.max(now - s.carAt, 0), top * 1.25);
    s.carAt = now;
    const step = Math.hypot(p.x - c.x, p.y - c.y);
    if (this.room(s.room).grid.solid(t) || step > s.carRoom + 0.5 || (c.door && step > 0.3)) {
      if (step > top * 4) this.proof(s.pid, "vitesse", { car: s.carId, step: Math.round(step * 10) / 10, top });
      return { ...err("bad_move"), data: { car: this.carView(s) } };
    }
    const v = clamp(p.v, -top, top * 1.25);
    Object.assign(c, { x: p.x, y: p.y, a: p.a - 2 * Math.PI * Math.floor((p.a + Math.PI) / (2 * Math.PI)), v });
    s.carRoom = Math.max(s.carRoom - step, 0);
    if (Math.abs(v) >= s.carFast || now - s.carFastAt > 1) { s.carFast = Math.abs(v); s.carFastAt = now; }
    s.tile = t;
    for (const r of this.riders(s)) r.tile = t;
    this.showCar(s);
    return ok();
  }
  car_lights(s, { beam, blink }) {
    if (s.state !== "drive") return err("no_car");
    if (beam < 0 || beam > 2 || blink < 0 || blink > 3) return err("bad_request");
    Object.assign(s.car, { beam, blink });
    this.showCar(s);
    return ok();
  }
  car_exit(s) {
    if (s.state !== "drive") return err("no_car");
    this.park(s);
    const room = this.room(s.room), spot = V.beside(room.grid, s.car, room.spawn, this.taken(s, "sit", "drive"));
    if (!spot) { this.unpark(s); return err("no_exit"); }
    Object.assign(s.car, { v: 0, blink: 0, door: V.kind(s.carId) === "bus" });
    s.tile = spot;
    s.path = [];
    s.state = "";
    s.dir = dirOf([s.car.x - spot[0], s.car.y - spot[1]], s.dir);
    this.cast(s.room, "state", this.pose(s), s.pid);
    this.showCar(s, false);
    return ok();
  }
  car_home(s) {
    if (baseOf(s.room) !== "city") return err("no_car");
    if (s.state === "drive") {
      s.state = "";
      s.tile = this.spareTile(s, this.room(s.room).spawn);
      this.cast(s.room, "state", { ...this.pose(s), jump: true }, s.pid);
    }
    this.garageCar(s);
    this.tellOwner(s);
    return ok();
  }
  car_try(s, p) {
    const def = V.def(p.car);
    if (!def) return err("bad_request");
    if (!this.nearUse(s, "dealer")) return err("too_far");
    const spot = Cars.TRY_SPOT;
    for (const m of this.room(s.room).members) {
      const o = m === s.pid ? null : this.sessions.get(m).car;
      if (o?.out && Math.hypot(o.x - spot[0], o.y - spot[1]) < V.half(V.idOf(o))[1] + V.half(p.car)[1] + 0.4) return err("spot_taken");
    }
    this.dropCar(s);
    this.newCar(s, p.car, has(s.garage.cars, p.car) ? s.garage.cars[p.car] : def.paint, spot, true);
    this.tellOwner(s);
    this.sitIn(s);
    return ok({ car: this.carView(s) });
  }
  car_buy(s, p) {
    const def = V.def(p.car);
    if (!def) return err("bad_request");
    if (has(s.garage.cars, p.car)) return err("already_owned");
    if (!this.nearUse(s, "dealer")) return err("too_far");
    const paid = this.purchase(s, p.car, "", def.price, hex(16));
    if (!paid.ok) return paid;
    s.garage.active = p.car;
    this.touch(s);
    this.save(s, true);
    this.garageCar(s);
    this.tellOwner(s);
    return ok();
  }
  car_pick(s, p) {
    if (!has(s.garage.cars, p.car) || p.paint < 0 || p.paint >= Cars.PAINTS.length) return err("bad_request");
    const swap = s.garage.active !== p.car;
    s.garage.cars[p.car] = p.paint;
    s.garage.active = p.car;
    this.touch(s);
    if (baseOf(s.room) !== "city") return ok();
    if (swap || !s.car || s.car.test) this.garageCar(s);
    else { s.car.paint = p.paint; if (s.car.out) this.showCar(s); }
    this.tellOwner(s);
    return ok();
  }
  car_style(s, p) {
    const bad = (i, t) => i < 0 || i >= Cars[t].length;
    if (!has(s.garage.cars, p.car) || bad(p.light, "LIGHTS") || bad(p.glow, "GLOWS") || bad(p.cloth, "CLOTHS")) return err("bad_request");
    const st = V.styleOf(s.garage, p.car), here = s.carId === p.car, look = { light: p.light, glow: p.glow, cloth: p.cloth };
    s.garage.styles[p.car] = Object.assign(st, look);
    if (here) Object.assign(s.car, look);
    this.touch(s);
    if (here) this.tellCar(s);
    return ok();
  }
  /** Choc annoncé par le conducteur : sa force est bornée par la vitesse vue ici dans la dernière seconde. */
  car_hit(s, { zone, force: asked }) {
    if (s.state !== "drive") return err("no_car");
    const c = s.car, damage = () => ({ hurt: [...c.hurt], lost: c.lost });
    if (zone < 0 || zone > 3 || !V.dents(s.carId)) return err("bad_request");
    const force = clamp(asked, 0, Math.min(Math.max(s.carFast, Math.abs(c.v)) / 13, 1));
    if (force < 0.04) return ok(damage());
    c.hurt[zone] = Math.min(c.hurt[zone] + force * 0.6, 1);
    const was = c.lost;
    if (c.hurt[zone] >= Cars.BREAK[zone]) c.lost = was | (1 << zone);
    if (!c.test) { s.garage.styles[s.carId] = Object.assign(V.styleOf(s.garage, s.carId), damage()); this.touch(s); }
    this.cast(s.room, "crash", { ...damage(), id: s.pid, zone, force, fell: c.lost & ~was }, s.pid);
    return ok(damage());
  }
  car_repair(s, p) {
    const here = s.carId === p.car;
    if ((!has(s.garage.cars, p.car) && !here) || p.car === "") return err("bad_request");
    if (here && s.car.out) {
      const g = Cars.GARAGE_SPOT;
      if (Math.hypot(s.car.x - g[0], s.car.y - g[1]) > V.WORKSHOP + V.half(p.car)[1]) return err("repair_far");
    }
    if (has(s.garage.styles, p.car) && !(here && s.car.test)) { Object.assign(s.garage.styles[p.car], { hurt: V.noHurt(), lost: 0 }); this.touch(s); }
    if (here) { Object.assign(s.car, { hurt: V.noHurt(), lost: 0 }); this.tellCar(s); }
    return ok();
  }

  // --- Bus ---
  riders(s) { return V.kind(s.carId) !== "bus" ? [] : this.room(s.room).members.map((m) => this.sessions.get(m)).filter((m) => m.bus === s.pid); }
  bus_door(s, { open }) {
    if (s.state !== "drive" || V.kind(s.carId) !== "bus") return err("no_car");
    if (open && Math.abs(s.car.v) > 0.6) return err("bus_moving");
    s.car.door = open;
    this.showCar(s);
    return ok();
  }
  bus_board(s, { id }) {
    const owner = this.sessions.get(id);
    if (baseOf(s.room) !== "city" || !owner || owner.room !== s.room || (id !== s.pid && this.blocked(s.pid, id))) return err("no_car");
    const bus = owner.car;
    if (V.kind(owner.carId) !== "bus" || !bus.out) return err("no_car");
    if (!bus.door) return err("door_shut");
    const t = this.tileOf(s), d = V.door(bus);
    if (Math.hypot(d[0] - t[0] - 0.5, d[1] - t[1] - 0.5) > 2.6) return err("too_far");
    // Deux places fauteuil, puis dix sièges.
    const used = this.riders(owner).map((r) => r.place), first = s.look.chair !== "" ? 0 : 2, last = first === 0 ? 2 : BUS_PLACES;
    for (let i = first; i < last; i++) {
      if (used.includes(i)) continue;
      this.finAide(s);
      Object.assign(s, { bus: id, place: i, path: [], tile: [Math.floor(bus.x), Math.floor(bus.y)], state: "bus" });
      this.cast(s.room, "state", this.pose(s));
      this.showCar(owner, false);
      return ok();
    }
    return err("bus_full");
  }
  bus_leave(s) {
    if (s.state !== "bus") return err("no_car");
    if (Math.abs(this.sessions.get(s.bus).car.v) > 0.6) return err("bus_moving");
    this.alight(s);
    return ok();
  }
  alight(s) {
    const owner = this.sessions.get(s.bus), room = this.room(s.room), spot = V.beside(room.grid, owner.car, room.spawn, this.taken(s, "sit", "drive", "bus"));
    Object.assign(s, { bus: "", place: -1, state: "", path: [] });
    s.tile = spot ?? this.spareTile(s, room.spawn);
    this.cast(s.room, "state", { ...this.pose(s), jump: true });
    this.showCar(owner, false);
  }

  // --- Mini-jeux ---
  game_start(s, { game }) {
    if (!has(Games, game)) return err("bad_request");
    Object.assign(s, { game, gameT0: this.now(), token: this.newToken() });
    return ok({ token: s.token });
  }
  /** Les coups sont rejoués ici : atteindre 2048 rapporte des YAMS, une fois par partie. */
  fusion_finish(s, { token, moves }) {
    if (s.game !== "fusion" || s.token !== token) return err("bad_request");
    const def = Games.fusion, elapsed = this.now() - s.gameT0, f = Fusion.replay(token, moves);
    s.game = "";
    if (!f || moves.length > elapsed * def.rate + 5) {
      this.proof(s.pid, "partie", { game: "fusion", moves: moves.length, elapsed: Math.round(elapsed), possible: f !== null });
      return err("bad_score");
    }
    if (f.score > 0) this.step(s, "game", 1);
    const gain = f.won ? def.win : 0;
    if (gain > 0) { P.pay(s.profile, gain, def.name, this.now()); this.touch(s); this.save(s, true); }
    return ok({ gain, cur: "", score: f.score });
  }
  /** Le score vient du client : il est borné par le temps réellement écoulé, un plafond par partie et un plafond par jour. */
  game_finish(s, { token, score }) {
    if (s.game === "" || s.game === "fusion" || s.token !== token) return err("bad_request");
    const def = Games[s.game], elapsed = this.now() - s.gameT0, game = s.game;
    s.game = "";
    if (score < 0 || elapsed < def.min_time || score > def.max_score || score > elapsed * def.rate) {
      this.proof(s.pid, "partie", { game, score, elapsed: Math.round(elapsed * 10) / 10, most: Math.floor(Math.min(def.max_score, elapsed * def.rate)) });
      return err("bad_score");
    }
    if (score > 0) this.step(s, "game", 1);
    if (game === "harvest" && score > 0) this.step(s, "harvest", score);
    const gain = clamp(Math.trunc(score * def.coin) * (this.event.id === "double" ? 2 : 1), 0, Math.max(0, D.GAMES_DAILY_CAP - s.profile.iams_today));
    if (gain > 0) { s.profile.iams_today += gain; P.pay(s.profile, gain, def.name, this.now(), "iams"); this.touch(s); this.save(s, true); }
    return ok({ gain, cur: "iams", left: Math.max(0, D.GAMES_DAILY_CAP - s.profile.iams_today) });
  }
  eventGain(s, gain, why) { s.profile.event_today += gain; P.pay(s.profile, gain, why, this.now()); this.touch(s); }

  // --- Horloge ---
  tick(delta) {
    const e = this.eventNow();
    if (e.id !== this.event.id || e.ends_at !== this.event.ends_at) {
      this.event = e;
      for (const r of this.rooms.values()) r.pickups.clear();
      for (const pid of this.sessions.keys()) this.emit(pid, "event", { event: { ...e } });
    }
    if ((this.tPickup += delta) >= 6) { this.tPickup = 0; if (e.id === "gold") this.spawnPickups(); }
    if ((this.tDance += delta) >= 10) { this.tDance = 0; if (e.id === "dance") this.rewardDancers(); for (const s of this.sessions.values()) if (!s.bot && s.name) { this.vipCheck(s); this.walked(s); this.danced(s, 10); } }
    if ((this.tSave += delta) >= 30) { this.tSave = 0; this.saveAll(); }
  }
  spawnPickups() {
    for (const [id, r] of this.rooms) {
      if (!(has(Rooms, id) && Rooms[id].outdoor) || !r.members.length || r.pickups.size >= 5) continue;
      const [x, y] = this.randomFreeTile(id), uid = ++this.pickupUid;
      r.pickups.set(uid, [x, y]);
      this.cast(id, "pickup", { uid, x, y });
    }
  }
  rewardDancers() {
    const [x, y, w, h] = Rooms.cafe.dance; // la même piste dans tous les mondes
    for (const s of this.sessions.values()) {
      if (baseOf(s.room) !== "cafe" || s.bot || s.state !== "dance" || !inside({ x, y, w, h }, ...s.tile)) continue;
      P.rollDay(s.profile, this.now());
      const gain = Math.min(3, D.EVENT_DAILY_CAP - s.profile.event_today);
      if (gain <= 0) continue;
      this.eventGain(s, gain, "Soirée dansante");
      this.emit(s.pid, "gain", { gain });
    }
  }
  randomFreeTile(id) {
    const { grid, spawn } = this.room(id);
    for (let i = 0; i < 60; i++) {
      const t = [Math.floor(this.random() * grid.w), Math.floor(this.random() * grid.h)];
      if (baseOf(id) === "city" && "rl".includes(cityKind(...t))) continue;
      if (grid.free(t) && grid.path(spawn, t).length) return t;
    }
    return spawn;
  }

  // --- Vues envoyées aux clients ---
  privateView(s) { const { strikes, books, ...p } = s.profile; return { ...copy(p), role: this.roleOf(s.pid), age: this.ageOf(s) }; }
  /** Jamais de solde, de liste de blocage ni de réglage. */
  publicView(s) {
    const v = { ...this.pose(s), name: s.name, look: s.look, bot: s.bot, speed: s.speed, path: [], ...this.vipView(s), pet: this.pet(s), aide: this.aideView(s) };
    if (s.path.length) {
      const t = this.tileOf(s);
      [v.x, v.y] = t;
      if (!same(t, s.path.at(-1))) v.path = s.path.slice(Math.max(s.path.findIndex((q) => same(q, t)), 0));
    }
    return v;
  }
  snapshot(s) {
    const room = this.room(s.room), seen = room.members.filter((m) => m === s.pid || !this.blocked(m, s.pid)).map((m) => this.sessions.get(m));
    const o = {
      id: s.room, items: room.items, players: seen.map((m) => this.publicView(m)), cars: seen.filter((m) => m.car && (m === s || m.car.out)).map((m) => this.carView(m)),
      pickups: [...room.pickups].map(([uid, [x, y]]) => ({ uid, x, y })),
    };
    if (s.room.startsWith("home:")) {
      const at = readPlace(s.room), host = this.host(at.owner), home = lotOf(host, at.n);
      Object.assign(o, { owner: at.owner, name: home.name || "Chez " + host.name, home: P.homeView(home) });
    }
    return copy(o);
  }
  pose(s) { return { id: s.pid, x: s.tile[0], y: s.tile[1], dir: s.dir, state: s.state, dance: s.dance }; }

  // --- Outils internes ---
  room(id) {
    let room = this.rooms.get(id);
    if (room) return room;
    room = { members: [], pickups: new Map(), log: [], items: [], spawn: [0, 0], grid: null };
    let w, h;
    if (id.startsWith("home:")) { const at = readPlace(id); this.rebuild(room, lotOf(this.host(at.owner), at.n)); }
    else {
      const def = Rooms[id];
      [w, h] = def.size;
      room.spawn = [...def.spawn];
      room.items = def.objects.map(([item, x, y, rot], i) => P.homeItem(i + 1, item, x, y, rot));
      room.grid = Grille.build(w, h, room.items, baseOf(id) === "city");
    }
    this.rooms.set(id, room);
    return room;
  }
  enter(s, id) {
    this.leave(s);
    const room = this.room(id);
    s.room = id;
    s.path = [];
    s.petOn = this.pet(s);
    s.tile = this.spareTile(s, room.spawn);
    s.dir = 2;
    s.state = "";
    room.members.push(s.pid);
    if (baseOf(id) === "city" && !s.bot) this.garageCar(s);
    this.cast(id, "joined", this.publicView(s), s.pid, true);
  }
  leave(s) {
    if (s.room === "") return;
    this.finAide(s);
    this.walked(s);
    if (s.state === "bus") this.alight(s);
    this.dropCar(s);
    if (s.state === "drive") s.state = "";
    this.cast(s.room, "left", { id: s.pid }, s.pid, true);
    const m = this.rooms.get(s.room).members;
    m.splice(m.indexOf(s.pid), 1);
    // La maison d'un hôte absent se referme avec son dernier visiteur.
    const at = readPlace(s.room);
    if (at && !m.length && !this.sessions.has(at.owner)) { this.rooms.delete(s.room); if (![...this.rooms.keys()].some((k) => readPlace(k)?.owner === at.owner)) this.away.delete(at.owner); }
    s.room = "";
  }
  /** Ferme une maison dont l'hôte part et renvoie les visiteurs sur la place. */
  dropRoom(id) {
    const room = this.rooms.get(id);
    if (!room) return;
    for (const pid of [...room.members]) { const s = this.sessions.get(pid); this.enter(s, this.square(s)); this.emit(pid, "room", { room: this.snapshot(s) }); }
    this.rooms.delete(id);
  }
  near(s, r) { const t = this.tileOf(s); return gap(t, [clamp(t[0], r.x, r.x + r.w - 1), clamp(t[1], r.y, r.y + r.h - 1)]) <= REACH; }
  /** Diffuse à la salle, en sautant les paires bloquées. */
  cast(room, ev, data, source = "", skipSource = false, sees = undefined) {
    for (const pid of [...this.rooms.get(room).members])
      if (source === "" || pid === source ? !(skipSource && pid === source) : !this.blocked(pid, source)) if (!this.sessions.get(pid).bot && (!sees || sees(this.sessions.get(pid)))) this.emit(pid, ev, data);
  }
  touch(s) { s.dirty = true; if (!s.bot) this.emit(s.pid, "profile", this.privateView(s)); }
  save(s, important = false) { if (s.dirty && !s.bot) { s.dirty = false; this.store(s.pid, copy(s.profile), important); } }
}
Object.assign(Monde.prototype, Actions, Aide);
