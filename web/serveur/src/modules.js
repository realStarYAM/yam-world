// Modules de YAM World : YVIP, calendriers, roue, missions, terrains et lieux. Mêmes règles que Modules.cs.
// Chaque récompense est calculée ici, une seule fois, et écrite tout de suite. Le client ne donne jamais un montant.
import M from "../../../Assets/StreamingAssets/yam/modules.json" with { type: "json" };
import { D, Rooms, baseOf, worldOf, Moves, Wear, has, int, num, str, bool, obj, arr, isNum, clamp, kind, article } from "./catalogue.js";
import * as P from "./profil.js";
import * as F from "./filtre.js";

export { M };
export const DAY = 86400, WEEK = 7 * DAY;
const KEEP = 400, FAVS = 40, RECENT = 20, LIST = 40, PLACES = 500;
const ok = (data = {}) => ({ ok: true, error: "", data });
const err = (error) => ({ ok: false, error, data: {} });
const last = (l, n) => l.slice(Math.max(0, l.length - n));
export const today = (now) => Math.trunc(now / DAY);
/** Semaine commençant le lundi. */
export const week = (now) => Math.trunc((today(now) + 3) / 7);
const ORDER = /^[a-f0-9]{32}$/;

// --- YVIP ---
/** Le compte ADMIN est YVIP en permanence. */
export const vipOn = (p, now) => p.vip.until > now || P.illimites.has(p);
const listed = (l, id) => l.some((x) => x.id === id);

// --- Calendriers ---
const dayOf = (date) => Date.parse(date + "T00:00:00Z") / 1000 / DAY;
/** Calendriers ouverts : le mois en cours et les saisons. */
export function calendars(now) {
  const t = today(now), d = new Date(t * DAY * 1000), y = d.getUTCFullYear(), m = d.getUTCMonth(), first = Date.UTC(y, m, 1) / 1000 / DAY;
  const l = [{ key: `mois-${y}-${String(m + 1).padStart(2, "0")}`, id: "mois", start: first, days: Date.UTC(y, m + 1, 1) / 1000 / DAY - first }];
  for (const s of M.CALENDAR.seasons) for (const date of s.dates) { const start = dayOf(date); if (t >= start && t < start + s.days) l.push({ key: `${s.id}-${date}`, id: s.id, start, days: s.days }); }
  return l;
}
/** Cadeau d'une case. La dernière case d'une saison porte son objet. */
export function boxGift(cal, path, box, vip) {
  const s = M.CALENDAR.seasons.find((x) => x.id === cal.id);
  if (s && box === cal.days - 1) return vip ? s.vip : s.gift;
  const l = vip ? M.CALENDAR.vip : M.CALENDAR.paths.find((x) => x.id === path).gifts;
  return l[box % l.length];
}

// --- Maisons et terrains ---
export const lotOf = (p, n) => (n === 0 ? p.home : (p.lots.find((x) => x.id === n) ?? null));
export const placeId = (pid, n) => "home:" + pid + (n ? ":" + n : "");
/** "home:compte" ou "home:compte:numéro". */
export function readPlace(id) {
  const m = /^home:([a-z0-9_]{1,40})(?::([1-9]\d{0,3}))?$/.exec(id);
  return m ? { owner: m[1], n: m[2] ? +m[2] : 0 } : null;
}
export const maxSize = (p, h) => (h === p.home ? (p.bigger ? M.LANDS.extension.max : D.HOME_SIZE) : M.LANDS[h.land].max);
export const outdoor = (h) => !!h.land && M.LANDS[h.land].outdoor === true;

/** Partie du profil propre aux modules, reconstruite à partir d'un fichier peut-être ancien ou abîmé. `lot` nettoie une maison. */
export function clean(p, raw, lot) {
  const v = obj(raw.vip) ?? {};
  p.vip = { until: Math.max(0, int(v.until)), days: Math.max(0, int(v.days)), theme: listed(M.YVIP.themes, v.theme) ? v.theme : "", bubble: listed(M.YVIP.bubbles, v.bubble) ? v.bubble : "", card: listed(M.YVIP.cards, v.card) ? v.card : "" };
  p.bigger = bool(raw.bigger);
  p.home = lot(obj(raw.home) ?? {}, p.bigger ? M.LANDS.extension.max : D.HOME_SIZE, D.HOME_SIZE, D.HOME_SIZE);
  p.lots = [];
  for (const l of arr(raw.lots)) {
    if (!obj(l) || l.land === "extension" || !has(M.LANDS, l.land) || int(l.id) < 1 || int(l.id) > 9999 || p.lots.some((x) => x.id === int(l.id)) || p.lots.length >= M.LOTS_MAX) continue;
    const land = M.LANDS[l.land];
    p.lots.push({ ...lot(l, land.max, ...land.start), id: int(l.id), land: l.land });
  }
  const days = (l) => last([...new Set(arr(l).filter(isNum).map((d) => int(d)))], KEEP);
  p.spins = days(raw.spins);
  p.calendars = {};
  for (const [k, c] of last(Object.entries(obj(raw.calendars) ?? {}).filter(([, c]) => obj(c)), 24)) p.calendars[k] = { path: listed(M.CALENDAR.paths, c.path) ? c.path : M.CALENDAR.paths[0].id, open: days(c.open), vip: days(c.vip) };
  const m = obj(raw.missions) ?? {}, l = [];
  for (const a of arr(m.active)) if (obj(a) && has(M.MISSIONS, a.id) && !l.some((x) => x.id === a.id) && l.length < M.MISSIONS_AT_ONCE) l.push({ id: a.id, t0: Math.max(0, num(a.t0)), n: clamp(int(a.n), 0, M.MISSIONS[a.id].need), seen: arr(a.seen).filter((x) => typeof x === "string").slice(0, 80) });
  p.missions = { active: l, done: {}, total: Math.max(0, int(m.total)) };
  for (const [k, d] of Object.entries(obj(m.done) ?? {})) if (has(M.MISSIONS, k) && isNum(d)) p.missions.done[k] = int(d);
  p.favs = [...new Set(arr(raw.favs).filter((x) => typeof x === "string" && x.length <= 60))].slice(0, FAVS);
  p.recent = arr(raw.recent).filter((r) => obj(r) && typeof r.id === "string").slice(0, RECENT).map((r) => ({ id: r.id, name: str(r.name), t: int(r.t) }));
  const c = obj(raw.contest) ?? {};
  p.contest = { week: int(c.week), votes: arr(c.votes).filter((x) => typeof x === "string").slice(0, M.CONTEST.votes), entry: int(c.entry) };
}

export const FORMES = {
  vip_buy: "days:i price:i order:s", vip_style: "theme:s bubble:s card:s",
  calendar_path: "cal:s path:s", calendar_open: "cal:s box:i vip:b", wheel_spin: "",
  mission_start: "id:s", mission_drop: "id:s", mission_claim: "id:s", mission_photo: "",
  land_buy: "land:s cur:s price:i order:s", home_size: "w:i h:i", home_name: "name:s kind:s",
  explorer: "tab:s text:s kind:s", place_view: "id:s", place_fav: "id:s on:b", contest_enter: "", contest_vote: "id:s",
};

/** Actions ajoutées à l'autorité. */
export const Actions = {
  /** Donne une récompense. Un vêtement déjà possédé devient des YAMS. Rend ce qui a vraiment été donné. */
  give(s, gift, why, times = 1) {
    const p = s.profile, now = this.now(), got = { coins: int(gift.coins) * times, iams: int(gift.iams) * times, item: "", vip: 0 };
    if (gift.item) {
      const k = kind(gift.item);
      if (k !== "furniture" && P.count(p, gift.item) > 0) got.coins += int(gift.else, 10);
      else {
        got.item = gift.item;
        if (k === "furniture") p.furniture[gift.item] = Math.min(999, P.count(p, gift.item) + 1);
        else (k === "wear" ? p.wear : p.moves).push(gift.item);
      }
    }
    if (gift.vip) { got.vip = gift.vip; this.vipAdd(s, gift.vip); }
    if (got.coins > 0) P.pay(p, got.coins, why, now);
    if (got.iams > 0) P.pay(p, got.iams, why, now, "iams");
    return got;
  },
  done(s, data = {}) { this.touch(s); this.save(s, true); return ok(data); },

  // --- YVIP ---
  vipAdd(s, days) {
    const v = s.profile.vip, now = this.now(), was = v.until > now;
    v.until = Math.min(Math.trunc(Math.max(v.until, now)) + days * DAY, Math.trunc(now) + (M.YVIP.max_days + 1) * DAY);
    v.days += days;
    s.vipShown = true;
    if (!was && s.room !== "") this.cast(s.room, "vip", this.vipView(s), s.pid);
  },
  vipView(s) { const on = vipOn(s.profile, this.now()); return { id: s.pid, vip: on, role: this.roleOf(s.pid), bubble: on ? s.profile.vip.bubble : "" }; },
  vip_buy(s, { days, price, order }) {
    if (!ORDER.test(order)) return err("bad_request");
    const id = "yvip_" + days, was = P.receipt(s.profile, order), plan = M.YVIP.plans.find((x) => x.days === days);
    if (was) return was.item === id ? ok({ again: true }) : err("bad_request");
    if (!plan) return err("bad_request");
    if (price !== plan.price) return err("price_changed");
    if (P.illimites.has(s.profile)) return err("vip_full");
    if (Math.max(s.profile.vip.until - this.now(), 0) + days * DAY > M.YVIP.max_days * DAY) return err("vip_full");
    if (!P.pay(s.profile, -plan.price, `YVIP, ${days} jour${days > 1 ? "s" : ""}`, this.now())) return err("too_poor");
    this.vipAdd(s, days);
    P.sign(s.profile, order, id, "", plan.price, this.now());
    this.receipt(s.pid, s.profile.orders.at(-1));
    return this.done(s);
  },
  /** Thème d'interface, bulle et carte de profil : réservés aux membres actifs. Les retirer est toujours permis. */
  vip_style(s, { theme, bubble, card }) {
    if ((theme && !listed(M.YVIP.themes, theme)) || (bubble && !listed(M.YVIP.bubbles, bubble)) || (card && !listed(M.YVIP.cards, card))) return err("bad_request");
    if ((theme || bubble || card) && !vipOn(s.profile, this.now())) return err("vip_only");
    Object.assign(s.profile.vip, { theme, bubble, card });
    this.touch(s);
    if (s.room !== "") this.cast(s.room, "vip", this.vipView(s), s.pid);
    return ok();
  },
  /** À l'expiration : retour au thème standard, et le badge disparaît. */
  vipCheck(s) {
    const on = vipOn(s.profile, this.now()), v = s.profile.vip;
    if (!on && (v.theme || v.bubble || v.card)) { Object.assign(v, { theme: "", bubble: "", card: "" }); this.touch(s); }
    if (s.vipShown === on) return;
    const first = s.vipShown === undefined;
    s.vipShown = on;
    if (!first && s.room !== "") this.cast(s.room, "vip", this.vipView(s), s.pid);
  },

  // --- Calendriers ---
  book(s, key) {
    const cal = calendars(this.now()).find((c) => c.key === key), all = s.profile.calendars;
    return cal ? [cal, has(all, key) ? all[key] : { path: M.CALENDAR.paths[0].id, open: [], vip: [] }] : [];
  },
  keepBook(s, key, b) {
    const all = s.profile.calendars;
    delete all[key];
    all[key] = b;
    for (const k of Object.keys(all).slice(0, -24)) delete all[k];
  },
  calendar_path(s, { cal: key, path }) {
    const [cal, b] = this.book(s, key);
    if (!cal) return err("calendar_over");
    if (!listed(M.CALENDAR.paths, path)) return err("bad_request");
    if (b.open.length) return err("path_locked");
    b.path = path;
    this.keepBook(s, key, b);
    this.touch(s);
    return ok();
  },
  calendar_open(s, { cal: key, box, vip }) {
    const [cal, b] = this.book(s, key);
    if (!cal) return err("calendar_over");
    if (box < 0 || box >= cal.days) return err("bad_request");
    if (cal.start + box > today(this.now())) return err("not_yet");
    if (vip && !vipOn(s.profile, this.now())) return err("vip_only");
    const l = vip ? b.vip : b.open;
    if (l.includes(box)) return err("already_open");
    l.push(box);
    this.keepBook(s, key, b);
    return this.done(s, { got: this.give(s, boxGift(cal, b.path, box, vip), "YAM Calendar") });
  },

  // --- Roue : un tour par jour, gratuit, sans mise. Rien ne permet d'en acheter un autre. ---
  wheel_spin(s) {
    const t = today(this.now()), p = s.profile, W = M.WHEEL;
    if (p.spins.includes(t)) return err("wheel_done");
    p.spins = last([...p.spins, t], KEEP);
    let r = this.random() * W.prizes.reduce((n, x) => n + x.weight, 0), i = 0;
    while (i < W.prizes.length - 1 && (r -= W.prizes[i].weight) >= 0) i++;
    const bonus = W.bonus.days.includes((t + 4) % 7);
    return this.done(s, { prize: i, bonus, got: this.give(s, W.prizes[i], W.name, bonus ? W.bonus.times : 1) });
  },

  // --- Missions ---
  mission_start(s, { id }) {
    const m = s.profile.missions;
    if (!has(M.MISSIONS, id)) return err("bad_request");
    if (M.MISSIONS[id].vip && !vipOn(s.profile, this.now())) return err("vip_only");
    if (m.active.some((a) => a.id === id)) return err("bad_request");
    if (m.done[id] === today(this.now())) return err("mission_done");
    if (m.active.length >= M.MISSIONS_AT_ONCE) return err("mission_busy");
    this.walked(s);
    m.active.push({ id, t0: Math.trunc(this.now()), n: 0, seen: [] });
    this.step(s, "visit", 1, s.room);
    this.petShown(s);
    return this.done(s);
  },
  mission_drop(s, { id }) {
    const m = s.profile.missions, i = m.active.findIndex((a) => a.id === id);
    if (i < 0) return err("bad_request");
    m.active.splice(i, 1);
    this.petShown(s);
    return this.done(s);
  },
  mission_claim(s, { id }) {
    this.walked(s);
    const m = s.profile.missions, i = m.active.findIndex((a) => a.id === id), a = m.active[i], def = M.MISSIONS[id];
    if (!a) return err("bad_request");
    if (a.n < def.need || this.now() < a.t0 + def.time) return err("mission_wait");
    if (m.done[id] === today(this.now())) return err("mission_done"); // une récompense par jour, même commencée la veille
    m.active.splice(i, 1);
    m.done[id] = today(this.now());
    m.total++;
    this.petShown(s);
    return this.done(s, { got: this.give(s, def, "Mission : " + def.name) });
  },
  /** L'image reste chez le joueur : ce qui compte est d'être au bon endroit pendant l'événement. */
  mission_photo(s) {
    if (M.EVENT_ROOMS[this.event.id]?.includes(baseOf(s.room))) this.step(s, "photo", 1);
    return ok();
  },
  /** Avance les missions en cours de ce genre. `once` ne compte qu'une fois la même chose. */
  step(s, what, n, once = "") {
    if (s.bot) return;
    let moved = false;
    for (const a of s.profile.missions.active) {
      const def = M.MISSIONS[a.id];
      const key = def.rooms ? baseOf(once) : once; // « au café » vaut pour le café de n'importe quel monde
      if (def.kind !== what || a.n >= def.need || (def.rooms && !def.rooms.includes(key))) continue;
      if (key) { if (a.seen.includes(key)) continue; a.seen.push(key); }
      a.n = Math.min(def.need, a.n + n);
      moved = true;
    }
    if (!moved) return;
    s.dirty = true;
    this.emit(s.pid, "missions", { active: structuredClone(s.profile.missions.active) });
  },
  /** Compte les cases vraiment parcourues depuis le dernier passage. */
  walked(s) {
    if (s.bot || !s.path.length) return;
    const t = this.tileOf(s), i = Math.max(0, s.path.findIndex((q) => q[0] === t[0] && q[1] === t[1])), n = i - s.counted;
    if (n <= 0) return;
    s.counted = i;
    this.step(s, "walk", n);
  },
  danced(s, seconds) {
    if (s.bot || s.state !== "dance") return;
    this.step(s, "dance", seconds);
    const at = readPlace(s.room);
    if (at?.owner === s.pid && lotOf(s.profile, at.n).open && lotOf(s.profile, at.n).items.some((i) => i.item === "jukebox" || i.item === "piano")) this.step(s, "party", seconds);
  },
  dressed(s, was, now) {
    const a = s.profile.missions.active.find((x) => M.MISSIONS[x.id].kind === "look");
    if (!a) return;
    for (const k of D.SLOTS) if (was[k] !== now[k]) this.step(s, "look", 1, k);
    for (const k of Object.keys(D.COLOR_KEYS)) if (was[k] !== now[k]) this.step(s, "look", 1, k);
  },
  pet(s) { return !s.bot && s.profile.missions.active.some((a) => M.MISSIONS[a.id].pet); },
  petShown(s) { if (s.room !== "" && s.petOn !== this.pet(s)) { s.petOn = this.pet(s); this.cast(s.room, "pet", { id: s.pid, pet: s.petOn }, s.pid); } },

  // --- Terrains ---
  land_buy(s, { land, cur, price, order }) {
    if ((cur !== "" && cur !== "iams") || !ORDER.test(order) || !has(M.LANDS, land)) return err("bad_request");
    const was = P.receipt(s.profile, order), def = M.LANDS[land], cost = cur === "iams" ? def.price * D.SHOP.iams_rate : def.price, p = s.profile;
    if (was) return was.item === land && was.cur === cur ? ok({ again: true }) : err("bad_request");
    if (price !== cost) return err("price_changed");
    if (land === "extension" ? p.bigger : p.lots.length >= M.LOTS_MAX) return err(land === "extension" ? "already_owned" : "lots_full");
    if (!P.pay(p, -cost, "Achat : " + def.name, this.now(), cur)) return err(cur === "iams" ? "too_poor_iams" : "too_poor");
    let id = 0;
    if (land === "extension") p.bigger = true;
    else {
      id = Math.max(0, ...p.lots.map((l) => l.id)) + 1;
      const [w, h] = def.start;
      p.lots.push({ id, land, name: def.name, kind: def.outdoor ? "jardin" : "maison", w, h, floor: def.outdoor ? 6 : 0, wall: 0, open: true, next_uid: 1, items: [], made: Math.trunc(this.now()) });
    }
    P.sign(p, order, land, cur, cost, this.now());
    this.receipt(s.pid, p.orders.at(-1));
    this.placed(s, id);
    return this.done(s, { id: placeId(s.pid, id) });
  },
  /** Le lieu que l'on aménage : celui où l'on se trouve s'il est à soi, sinon la maison. */
  mine(s) { const at = readPlace(s.room); return at?.owner === s.pid ? at.n : 0; },
  home_size(s, { w, h }) {
    const n = this.mine(s), home = lotOf(s.profile, n), most = maxSize(s.profile, home);
    if (w < M.HOME_MIN || h < M.HOME_MIN || w > most || h > most) return err("bad_request");
    if (!P.fits({ ...home, w, h })) return err("size_items");
    Object.assign(home, { w, h });
    this.touch(s);
    this.placed(s, n);
    const id = placeId(s.pid, n), room = this.rooms.get(id);
    if (!room) return ok();
    this.rebuild(room, home);
    // Les murs bougent : chacun se retrouve près de la porte.
    for (const pid of [...room.members]) { const m = this.sessions.get(pid); Object.assign(m, { path: [], state: "", counted: 0, tile: this.spareTile(m, room.spawn) }); }
    for (const pid of [...room.members]) if (!this.sessions.get(pid).bot) this.emit(pid, "room", { room: this.snapshot(this.sessions.get(pid)) });
    return ok();
  },
  home_name(s, { name, kind: k }) {
    const n = this.mine(s), home = lotOf(s.profile, n), t = F.clean(name);
    if (!has(M.PLACE_KINDS, k)) return err("bad_request");
    if (t !== home.name && t !== "" && !M.PLACE_NAMES.includes(t)) {
      if (s.profile.guided || this.silence(s)) return err("guided");
      if (t.length < 3 || t.length > 24) return err("place_name");
      const r = this.vet(s, t, 24);
      if (r.error) return err(r.error);
    }
    Object.assign(home, { name: t, kind: k });
    this.touch(s);
    this.placed(s, n);
    return ok();
  },

  // --- YAM Explorer ---
  /** Met à jour la fiche publique d'un lieu. Rien de privé n'y figure. */
  placed(s, n) {
    const h = lotOf(s.profile, n), id = placeId(s.pid, n), was = this.places.get(id);
    if (s.name === "") return;
    const e = { id, owner: s.pid, by: s.name, name: h.name || "Chez " + s.name, kind: h.kind, w: h.w, h: h.h, floor: h.floor, wall: h.wall, out: outdoor(h), items: h.items.length, open: h.open, made: h.made || (was?.made ?? Math.trunc(this.now())), visits: was?.visits ?? 0, week: was?.week ?? 0, votes: was?.votes ?? 0 };
    if (was && JSON.stringify(was) === JSON.stringify(e)) return;
    this.places.set(id, e);
    this.placeKept(e);
    if (this.places.size > PLACES) this.places.delete([...this.places.values()].sort((a, b) => a.visits - b.visits || a.made - b.made).find((x) => x.owner !== s.pid).id);
  },
  allPlaced(s) { if (!s.bot || s.name) for (const n of [0, ...s.profile.lots.map((l) => l.id)]) this.placed(s, n); },
  crowd(id, s) { return this.rooms.get(id)?.members.filter((m) => m === s.pid || !this.blocked(m, s.pid)).length ?? 0; },
  official(id, s) {
    const r = Rooms[id];
    return { id, name: r.name, by: "YAM World", about: r.about, kind: "officiel", official: true, w: r.size[0], h: r.size[1], out: !!r.outdoor, count: this.crowd(id, s), event: !!M.EVENT_ROOMS[this.event.id]?.includes(baseOf(id)), world: worldOf(id), fav: s.profile.favs.includes(id) };
  },
  /** Fiche d'un lieu, ou null si ce joueur ne peut pas la voir. */
  placeView(id, s) {
    if (has(Rooms, id)) return this.official(id, s);
    const e = this.places.get(id);
    if (!e || (e.owner !== s.pid && (!e.open || has(s.profile.blocked, e.owner) || has(this.host(e.owner)?.blocked ?? {}, s.pid)))) return null;
    const w = week(this.now());
    return { ...e, official: false, mine: e.owner === s.pid, count: this.crowd(id, s), fav: s.profile.favs.includes(id), contest: e.week === w, votes: e.week === w ? e.votes : 0, voted: s.profile.contest.week === w && s.profile.contest.votes.includes(id) };
  },
  explorer(s, { tab, text, kind: k }) {
    const all = () => [...this.places.keys()].map((id) => this.placeView(id, s)).filter(Boolean), pick = (ids) => ids.map((id) => this.placeView(id, s)).filter(Boolean);
    const here = worldOf(s.room) || s.profile.world || "fr"; // le monde où l'on se trouve d'abord
    const officials = Object.keys(Rooms).sort((a, b) => (worldOf(b) === here) - (worldOf(a) === here)).map((id) => this.official(id, s)), w = week(this.now()), by = (...f) => (a, b) => { for (const g of f) { const d = g(b) - g(a); if (d) return d; } return a.id < b.id ? -1 : 1; };
    let l;
    if (k !== "" && k !== "officiel" && !has(M.PLACE_KINDS, k)) return err("bad_request");
    const seek = (t) => t.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();
    switch (tab) {
      case "miens": l = pick([0, ...s.profile.lots.map((x) => x.id)].map((n) => placeId(s.pid, n))); break;
      case "populaires": l = all().sort(by((e) => e.count, (e) => e.visits, (e) => e.made)); break;
      case "nouveaux": l = all().sort(by((e) => e.made)); break;
      case "officiels": l = officials; break;
      case "evenements": l = officials.filter((e) => e.event); break;
      case "concours": l = all().filter((e) => e.contest).sort(by((e) => e.votes, (e) => e.visits)); break;
      case "favoris": l = pick(s.profile.favs); break;
      case "historique": l = pick(s.profile.recent.map((r) => r.id)); break;
      case "recherche": { const q = seek(text.trim()); l = [...officials, ...all().sort(by((e) => e.count, (e) => e.visits))].filter((e) => seek(e.name + " " + e.by).includes(q)); break; }
      default: return err("bad_request");
    }
    if (k !== "") l = l.filter((e) => e.kind === k);
    return ok({ places: l.slice(0, LIST), more: l.length > LIST, week: w, theme: w % M.CONTEST.themes.length, left: M.CONTEST.votes - (s.profile.contest.week === w ? s.profile.contest.votes.length : 0) });
  },
  /** Aperçu avant de rejoindre : la fiche et les meubles. */
  place_view(s, { id }) {
    const e = this.placeView(id, s);
    if (!e) return err("home_closed");
    if (e.official) return ok({ place: e });
    const at = readPlace(id), h = lotOf(this.host(at.owner) ?? { home: null, lots: [] }, at.n);
    return h ? ok({ place: e, home: P.homeView(h), items: structuredClone(h.items) }) : err("home_closed");
  },
  place_fav(s, { id, on }) {
    const l = s.profile.favs;
    if (on && (l.includes(id) || !this.placeView(id, s))) return err("bad_request");
    if (on && l.length >= FAVS) return err("too_many");
    s.profile.favs = on ? [id, ...l] : l.filter((x) => x !== id);
    this.touch(s);
    return ok();
  },
  /** Une visite compte une fois par personne tant qu'elle reste dans l'historique du jour. */
  visited(s, id) {
    if (s.bot) return;
    const p = s.profile, was = p.recent.find((r) => r.id === id), t = Math.trunc(this.now()), e = this.places.get(id);
    const name = has(Rooms, id) ? Rooms[id].name : (e?.name ?? "Une maison");
    p.recent = [{ id, name, t }, ...p.recent.filter((r) => r.id !== id)].slice(0, RECENT);
    s.dirty = true;
    this.step(s, "visit", 1, id);
    if (e && e.owner !== s.pid && (!was || today(was.t) !== today(t))) { e.visits++; this.placeKept(e); }
  },

  // --- Concours de la semaine ---
  contest_enter(s) {
    const at = readPlace(s.room), w = week(this.now()), c = s.profile.contest;
    if (at?.owner !== s.pid) return err("not_home");
    const h = lotOf(s.profile, at.n), e = this.places.get(s.room);
    if (c.entry === w) return err("contest_done");
    if (!e || !h.open || h.items.length < M.CONTEST.min_items) return err("contest_items");
    c.entry = w;
    Object.assign(e, { week: w, votes: 0 });
    this.placeKept(e);
    P.pay(s.profile, M.CONTEST.reward, M.CONTEST.name, this.now());
    return this.done(s, { got: { coins: M.CONTEST.reward, iams: 0, item: "", vip: 0 } });
  },
  contest_vote(s, { id }) {
    const w = week(this.now()), c = s.profile.contest, e = this.places.get(id), v = e && this.placeView(id, s);
    if (!v || !v.contest || v.mine) return err("bad_request");
    if (c.week !== w) Object.assign(c, { week: w, votes: [] });
    if (c.votes.includes(id)) return err("vote_twice");
    if (c.votes.length >= M.CONTEST.votes) return err("vote_done");
    c.votes.push(id);
    e.votes++;
    this.placeKept(e);
    this.touch(s);
    return ok();
  },
};
/** Article réservé aux membres YVIP. */
export const vipItem = (id) => article(id)?.vip === true;
/** Une partie hors ligne n'est qu'un fichier, que chacun peut modifier : elle n'apporte ni YVIP, ni article YVIP ou de saison, ni récompense en cours. */
export function sansExclusifs(p) {
  const rare = (id) => vipItem(id) || (article(id)?.price ?? 0) < 0, vide = P.create(p.id);
  p.vip = vide.vip;
  for (const k of ["missions", "contest", "calendars", "spins", "gift_days", "orders"]) p[k] = vide[k];
  p.wear = p.wear.filter((id) => !rare(id));
  p.moves = p.moves.filter((id) => !rare(id));
  for (const [k, v] of Object.entries(p.look)) if (typeof v === "string" && has(Wear, v) && rare(v)) p.look[k] = vide.look[k];
  for (const k of Object.keys(p.furniture)) if (rare(k)) delete p.furniture[k];
  for (const h of [p.home, ...p.lots]) {
    h.items = h.items.filter((o) => !rare(o.item));
    if (D.FLOORS[h.floor].vip) h.floor = 0;
    if (D.WALLS[h.wall].vip) h.wall = 0;
  }
}
