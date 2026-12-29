// YVIP, calendriers, roue, missions, terrains, YAM Explorer et YAM Links : règles, triche et horloge.
import test, { before, after } from "node:test";
import assert from "node:assert/strict";
import { demarrer } from "../../../Outils/web/local.mjs";
import { Monde } from "../src/monde.js";
import { create, sanitize, balanced, canPlace } from "../src/profil.js";
import { D } from "../src/catalogue.js";
import { M, calendars, boxGift, today, readPlace } from "../src/modules.js";

const J = 86400, ordre = () => [...crypto.getRandomValues(new Uint8Array(16))].map((b) => b.toString(16).padStart(2, "0")).join("");
/** Un monde seul, avec sa propre horloge et ses propres tirages. */
function monde(depart = Date.UTC(2026, 11, 28, 10) / 1000) {
  const o = { t: depart, sort: 0.5, evs: [], recus: [] };
  o.m = new Monde({ emit: (pid, e, d) => o.evs.push({ pid, e, d }), save: () => {}, proof: () => {}, report: () => {}, receipt: (p, r) => o.recus.push(r), clock: () => o.t, random: () => o.sort });
  o.entrer = (pid, nom, riche = 0) => {
    const p = create(pid);
    const s = o.m.connect(pid, p);
    assert.ok(o.m.execute(pid, "create_profile", { name: nom, look: p.look }).ok);
    if (riche) { p.coins += riche; p.books.coins.in += riche; }
    return s;
  };
  o.faire = (pid, a, p = {}) => { o.t += 2; return o.m.execute(pid, a, p); };
  o.oui = (pid, a, p) => { const r = o.faire(pid, a, p); assert.ok(r.ok, `${a} : ${r.error}`); return r.data; };
  o.non = (pid, a, p, e) => assert.equal(o.faire(pid, a, p).error, e, a);
  return o;
}

test("données : probabilités, objets et dates cohérents", () => {
  assert.equal(M.WHEEL.prizes.reduce((n, p) => n + p.weight, 0), 100);
  const objets = [...M.WHEEL.prizes, ...M.CALENDAR.vip, ...M.CALENDAR.paths.flatMap((p) => p.gifts), ...M.CALENDAR.seasons.flatMap((s) => [s.gift, s.vip])].filter((g) => g.item).map((g) => g.item);
  for (const id of objets) assert.ok(D.WEAR[id] || D.FURNITURE[id], id);
  for (const s of M.CALENDAR.seasons) for (const d of s.dates) assert.ok(calendars(Date.parse(d) / 1000 + 5).some((c) => c.id === s.id), d);
  for (const [id, x] of Object.entries({ ...D.WEAR, ...D.FURNITURE })) if (x.price < 0 && id.startsWith("fete_")) assert.ok(x.gift, id);
});

test("YVIP : prix vérifié, payé une fois, prolongé, puis expiré", () => {
  const o = monde(), s = o.entrer("a", "Aline", 1000);
  o.entrer("b", "Basile");
  o.non("a", "vip_buy", { days: 30, price: 1, order: ordre() }, "price_changed");
  o.non("a", "vip_buy", { days: 2, price: 1, order: ordre() }, "bad_request");
  o.non("b", "vip_buy", { days: 30, price: 600, order: ordre() }, "too_poor");
  o.non("b", "vip_style", { theme: "rgb_or", bubble: "", card: "" }, "vip_only");
  o.non("a", "shop_buy", { item: "vip_couronne", cur: "", price: 150, order: ordre() }, "vip_only");
  const n = ordre();
  o.oui("a", "vip_buy", { days: 7, price: 200, order: n });
  assert.ok(o.oui("a", "vip_buy", { days: 7, price: 200, order: n }).again);
  assert.equal(s.profile.coins, 950);
  assert.ok(Math.abs(s.profile.vip.until - o.t - 7 * J) < 20);
  o.oui("a", "vip_buy", { days: 1, price: 40, order: ordre() });
  assert.ok(Math.abs(s.profile.vip.until - o.t - 8 * J) < 20);
  assert.ok(o.evs.some((x) => x.pid === "b" && x.e === "vip" && x.d.vip));
  o.oui("a", "vip_style", { theme: "rgb_or", bubble: "or", card: "aurore" });
  o.non("a", "vip_style", { theme: "verre", bubble: "", card: "" }, "bad_request");
  o.oui("a", "shop_buy", { item: "vip_couronne", cur: "", price: 150, order: ordre() });
  const vue = o.m.publicView(s);
  assert.deepEqual([vue.vip, vue.bubble], [true, "or"]);
  o.t += 9 * J;
  o.m.tick(10);
  assert.deepEqual([s.profile.vip.theme, s.profile.vip.bubble, o.m.publicView(s).vip], ["", "", false]);
  assert.ok(o.evs.some((x) => x.pid === "b" && x.e === "vip" && !x.d.vip));
  assert.ok(s.profile.wear.includes("vip_couronne")); // ce qui est acheté reste acheté
  o.non("a", "vip_style", { theme: "or_verre", bubble: "", card: "" }, "vip_only");
  assert.ok(balanced(s.profile));
});

test("calendriers : dates, parcours, double ouverture et cases YVIP", () => {
  const o = monde(), s = o.entrer("a", "Aline", 500), mois = "mois-2026-12", hiver = "hiver-2026-12-21";
  assert.deepEqual(calendars(o.t).map((c) => c.key), [mois, hiver]);
  o.oui("a", "calendar_path", { cal: mois, path: "iams" });
  const avant = s.profile.iams, r = o.oui("a", "calendar_open", { cal: mois, box: 27, vip: false });
  assert.equal(r.got.iams, boxGift(calendars(o.t)[0], "iams", 27, false).iams);
  assert.equal(s.profile.iams, avant + r.got.iams);
  o.non("a", "calendar_open", { cal: mois, box: 27, vip: false }, "already_open");
  o.non("a", "calendar_open", { cal: mois, box: 28, vip: false }, "not_yet");
  o.non("a", "calendar_open", { cal: mois, box: 31, vip: false }, "bad_request");
  o.non("a", "calendar_open", { cal: "ete-2026-06-21", box: 0, vip: false }, "calendar_over");
  o.non("a", "calendar_path", { cal: mois, path: "yams" }, "path_locked");
  o.non("a", "calendar_open", { cal: hiver, box: 0, vip: true }, "vip_only");
  o.oui("a", "vip_buy", { days: 7, price: 200, order: ordre() });
  o.oui("a", "calendar_open", { cal: hiver, box: 0, vip: true });
  o.t = Date.UTC(2027, 0, 3, 12) / 1000;
  assert.equal(o.oui("a", "calendar_open", { cal: hiver, box: 13, vip: false }).got.item, "fete_lanterne");
  assert.equal(s.profile.furniture.fete_lanterne, 1);
  o.t += J;
  o.non("a", "calendar_open", { cal: hiver, box: 12, vip: false }, "calendar_over");
  assert.ok(balanced(s.profile));
});

test("roue : un tour par jour, même si l'horloge recule, et chances respectées", () => {
  const o = monde(), s = o.entrer("a", "Aline");
  o.sort = 0;
  assert.deepEqual(o.oui("a", "wheel_spin").got, { coins: 5, iams: 0, item: "", vip: 0 }); // lundi
  o.non("a", "wheel_spin", {}, "wheel_done");
  o.t += J; o.sort = 0.9999;
  assert.equal(o.oui("a", "wheel_spin").got.vip, 1);
  assert.ok(o.m.vipView(s).vip);
  o.t -= J;
  o.non("a", "wheel_spin", {}, "wheel_done");
  o.t = Date.UTC(2027, 0, 2, 9) / 1000; o.sort = 0; // samedi
  assert.equal(o.oui("a", "wheel_spin").got.coins, 10);
  // Un accessoire déjà possédé devient des YAMS.
  s.profile.wear.push("head_beret"); o.t += 3 * J; o.sort = 0.955;
  assert.deepEqual(o.oui("a", "wheel_spin").got, { coins: 30, iams: 0, item: "", vip: 0 });
  const vus = M.WHEEL.prizes.map(() => 0);
  for (let i = 0; i < 100; i++) { s.profile.spins = []; o.sort = (i + 0.5) / 100; o.t += 60; vus[o.oui("a", "wheel_spin").prize]++; }
  assert.deepEqual(vus, M.WHEEL.prizes.map((p) => p.weight));
  assert.ok(balanced(s.profile));
});

test("missions : durée et conditions, une récompense par jour", () => {
  const o = monde(), s = o.entrer("a", "Aline"), a = (id) => s.profile.missions.active.find((x) => x.id === id);
  o.oui("a", "mission_start", { id: "aide" });
  o.non("a", "mission_start", { id: "aide" }, "bad_request");
  o.non("a", "mission_start", { id: "gala" }, "vip_only");
  o.oui("a", "emote", { id: "hello" });
  o.oui("a", "emote", { id: "wave" });
  assert.equal(a("aide").n, 1); // deux saluts au même endroit ne comptent qu'une fois
  for (const room of ["cafe", "garden", "city"]) { o.oui("a", "travel", { room }); o.oui("a", "emote", { id: "hello" }); }
  assert.equal(a("aide").n, 4);
  o.non("a", "mission_claim", { id: "aide" }, "mission_wait");
  o.t += 600;
  const c = s.profile.coins;
  assert.equal(o.oui("a", "mission_claim", { id: "aide" }).got.coins, 10);
  assert.equal(s.profile.coins, c + 10);
  o.non("a", "mission_claim", { id: "aide" }, "bad_request");
  o.non("a", "mission_start", { id: "aide" }, "mission_done");
  // Promenade : seules les cases parcourues comptent.
  o.oui("a", "travel", { room: "plaza" });
  o.oui("a", "mission_start", { id: "promenade" });
  assert.equal(o.m.publicView(s).pet, true);
  for (let i = 0; i < 3; i++) o.oui("a", "move", { x: i % 2 ? 10 : 1, y: 6 });
  assert.ok(a("promenade").n <= 24, String(a("promenade").n));
  for (let i = 0; i < 12; i++) { o.t += 8; o.oui("a", "move", { x: i % 2 ? 10 : 1, y: 6 }); }
  assert.equal(a("promenade").n, 60);
  // Trois missions au plus, abandon possible.
  o.oui("a", "mission_start", { id: "tenue" });
  o.oui("a", "mission_start", { id: "photo" });
  o.non("a", "mission_start", { id: "jeux" }, "mission_busy");
  o.oui("a", "mission_drop", { id: "photo" });
  o.oui("a", "set_look", { look: { ...s.profile.look, top_color: 5, bottom_color: 6, hair_color: 3, skin: 4 } });
  assert.equal(a("tenue").n, 4);
  // Fête : chez soi, maison ouverte, avec de la musique.
  o.oui("a", "mission_start", { id: "fete" });
  o.oui("a", "travel", { room: "home" });
  o.oui("a", "emote", { id: "dance" });
  o.m.tick(10);
  assert.equal(a("fete").n, 0);
  s.profile.furniture.jukebox = 1;
  o.oui("a", "home_place", { item: "jukebox", x: 5, y: 7, rot: 0 });
  for (let i = 0; i < 18; i++) o.m.tick(10);
  assert.equal(a("fete").n, 180);
});

test("terrains : achat, dimensions, nom, meubles et porte", () => {
  const o = monde(), s = o.entrer("a", "Aline", 2000);
  o.entrer("b", "Basile");
  o.non("a", "land_buy", { land: "terrain_villa", cur: "", price: 5, order: ordre() }, "price_changed");
  const n = ordre(), { id } = o.oui("a", "land_buy", { land: "terrain_villa", cur: "", price: 600, order: n });
  assert.equal(id, "home:a:1");
  assert.ok(o.oui("a", "land_buy", { land: "terrain_villa", cur: "", price: 600, order: n }).again);
  assert.equal(s.profile.lots.length, 1);
  const salle = o.oui("a", "travel", { room: id }).room;
  assert.deepEqual([salle.home.w, salle.home.h, salle.owner, salle.name], [11, 11, "a", "Terrain Villa"]);
  o.oui("a", "home_place", { item: "chaise", x: 9, y: 9, rot: 0 });
  assert.equal(s.profile.home.items.length, 4); // la maison d'origine ne change pas
  o.oui("b", "travel", { room: id });
  o.non("a", "home_size", { w: 15, h: 8 }, "bad_request");
  o.non("a", "home_size", { w: 8, h: 8 }, "size_items");
  o.oui("a", "home_size", { w: 14, h: 10 });
  assert.ok(o.evs.some((x) => x.pid === "b" && x.e === "room" && x.d.room.home.w === 14));
  assert.deepEqual(o.m.rooms.get(id).spawn, [13, 5]);
  assert.equal(canPlace(s.profile.lots[0], "plante", 13, 5, 0), false);
  o.non("a", "home_name", { name: "Ma belle villa", kind: "fete" }, "guided");
  o.oui("a", "home_name", { name: "La grande salle", kind: "fete" });
  o.oui("a", "set_guided", { on: false });
  o.oui("a", "home_name", { name: "Ma belle villa", kind: "fete" });
  o.non("a", "home_style", { floor: 7, wall: 0 }, "vip_only");
  o.non("b", "home_style", { floor: 99, wall: 0 }, "bad_request");
  // La maison d'origine s'agrandit seulement après l'achat.
  o.oui("a", "travel", { room: "home" });
  o.non("a", "home_size", { w: 12, h: 9 }, "bad_request");
  o.oui("a", "land_buy", { land: "extension", cur: "", price: 300, order: ordre() });
  o.oui("a", "home_size", { w: 12, h: 12 });
  const relu = sanitize(JSON.parse(JSON.stringify(s.profile)), "a");
  assert.deepEqual([relu.home.w, relu.lots[0].w, relu.lots[0].items.length, relu.lots[0].name], [12, 14, 1, "Ma belle villa"]);
  assert.ok(balanced(relu));
});

test("ancien profil repris sans perte, profil abîmé réparé", () => {
  const v6 = create("a");
  for (const k of ["vip", "lots", "spins", "calendars", "missions", "favs", "recent", "contest", "bigger"]) delete v6[k];
  for (const k of ["w", "h", "name", "kind", "made"]) delete v6.home[k];
  const p = sanitize({ ...v6, version: 6, name: "Aline" }, "a");
  assert.deepEqual([p.home.w, p.home.h, p.home.items.length, p.vip.until, p.version], [9, 9, 4, 0, 7]);
  const q = sanitize({ vip: { until: "x", theme: "pirate" }, lots: [{ land: "extension", id: 1 }, { land: "terrain_villa", id: 1, w: 99, items: [{ item: "lit", x: 50, y: 1, rot: 0 }] }, 3], missions: { active: [{ id: "rien" }, { id: "jeux", n: 99 }] }, spins: ["a", 3, 3], calendars: { x: 4, "mois-2026-12": { path: "?", open: [1, 1] } }, favs: [1, "plaza"], recent: [{}] }, "a");
  assert.deepEqual([q.vip.until, q.vip.theme, q.lots.length, q.lots[0].w, q.lots[0].items.length, q.missions.active[0].n, q.spins, q.calendars["mois-2026-12"].open, q.favs], [0, "", 1, 14, 0, 3, [3], [1], ["plaza"]]);
  assert.equal(readPlace("home:../x"), null);
});

test("Explorer : listes, favoris, visites, blocage et concours", () => {
  const o = monde(), s = o.entrer("a", "Aline", 100), b = o.entrer("b", "Basile");
  const noms = (pid, tab, text = "", kind = "") => o.oui(pid, "explorer", { tab, text, kind }).places.map((e) => e.id);
  assert.deepEqual(noms("a", "miens"), ["home:a"]);
  assert.ok(noms("a", "populaires").includes("home:b"));
  assert.equal(noms("a", "officiels").length, 24);
  assert.deepEqual(noms("a", "recherche", "basile"), ["home:b"]);
  assert.deepEqual(noms("a", "recherche", "tubercule"), ["cafe"]);
  assert.ok(noms("a", "evenements").length > 0);
  o.non("a", "explorer", { tab: "tout", text: "", kind: "" }, "bad_request");
  const v = o.oui("a", "place_view", { id: "home:b" });
  assert.deepEqual([v.home.w, v.items.length, v.place.count], [9, 4, 0]);
  o.oui("a", "place_fav", { id: "home:b", on: true });
  assert.deepEqual(noms("a", "favoris"), ["home:b"]);
  o.oui("a", "travel", { room: "home:b" });
  o.oui("a", "travel", { room: "plaza" });
  o.oui("a", "travel", { room: "home:b" });
  assert.equal(o.m.places.get("home:b").visits, 1); // une visite par personne et par jour
  assert.deepEqual(noms("a", "historique"), ["home:b", "plaza"]);
  // Concours : chez soi, assez d'objets, un vote par lieu, jamais pour soi.
  o.non("a", "contest_enter", {}, "not_home");
  o.oui("b", "travel", { room: "home" });
  o.non("b", "contest_enter", {}, "contest_items");
  b.profile.furniture.plante = 9;
  for (let i = 0; i < 4; i++) o.oui("b", "home_place", { item: "plante", x: 0, y: 4 + i, rot: 0 });
  o.oui("b", "contest_enter");
  o.non("b", "contest_enter", {}, "contest_done");
  o.non("b", "contest_vote", { id: "home:b" }, "bad_request");
  o.oui("a", "contest_vote", { id: "home:b" });
  o.non("a", "contest_vote", { id: "home:b" }, "vote_twice");
  assert.equal(o.oui("a", "explorer", { tab: "concours", text: "", kind: "" }).places[0].votes, 1);
  o.oui("b", "home_open", { open: false });
  assert.deepEqual(noms("a", "favoris"), []);
  o.oui("b", "home_open", { open: true });
  o.oui("b", "block", { id: "a" });
  assert.equal(s.room, "plaza");
  assert.deepEqual([noms("a", "favoris"), o.faire("a", "place_view", { id: "home:b" }).error], [[], "home_closed"]);
});

// --- Avec le serveur complet ---
let l, ip = 0;
before(async () => { l = await demarrer(); });
after(() => l.fermer());
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
async function jusqua(f, quoi) { for (let i = 0; i < 200; i++) { const v = await f(); if (v) return v; await attendre(10); } assert.fail("jamais vu : " + quoi); }
class Joueur {
  evs = []; n = 0; rep = new Map();
  static async neuf(nom) {
    const j = Object.assign(new Joueur(), await (await fetch(l.adresse + "/api/compte", { method: "POST", body: "{}", headers: { "cf-connecting-ip": "10.5.0." + ++ip } })).json());
    await j.entrer();
    assert.ok((await j.act("create_profile", { name: nom, look: create("x").look })).ok);
    await j.act("yamin_nombre");
    return j;
  }
  async entrer() {
    const w = (this.w = new WebSocket(l.adresse.replace("http", "ws") + "/api/lien", ["yam1", this.jeton]));
    w.onmessage = (m) => { const d = JSON.parse(m.data); if (d.i) { this.rep.get(d.i)(d.r); this.rep.delete(d.i); } else this.evs.push(d); };
    await new Promise((r, x) => { w.onopen = r; w.onerror = x; });
  }
  act(a, p = {}) { l.objets.get("monde").regles.sessions.get(this.id)?.limiter.b.clear(); return new Promise((r) => { this.rep.set(++this.n, r); this.w.send(JSON.stringify({ i: this.n, a, p })); }); }
  async fait(a, p) { const r = await this.act(a, p); assert.ok(r.ok, `${a} : ${r.error}`); return r.data; }
  async non(a, p, e) { assert.equal((await this.act(a, p)).error, e, a); }
  async partir() { this.w.close(); await jusqua(() => !l.objets.get("monde").prises.has(this.id), "départ"); }
}

test("visiter la maison d'une personne absente, puis son retour", async () => {
  const a = await Joueur.neuf("Hote"), b = await Joueur.neuf("Visiteur"), lieu = "home:" + a.id, regles = l.objets.get("monde").regles;
  await a.partir();
  assert.equal((await b.fait("place_view", { id: lieu })).items.length, 4);
  assert.equal((await b.fait("travel", { room: lieu })).room.owner, a.id);
  await b.non("travel", { room: "home:0000000000000000" }, "home_closed");
  await a.entrer();
  await a.fait("hello");
  await a.fait("travel", { room: "home" });
  await a.fait("home_store", { uid: 1 });
  await jusqua(() => b.evs.some((e) => e.e === "home" && e.d.home.items.length === 3), "maison à jour");
  await a.partir();
  await b.fait("travel", { room: lieu });
  await b.fait("travel", { room: "plaza" });
  assert.equal(regles.away.size, 0);
  assert.ok(!regles.rooms.has(lieu));
  await l.objets.get("monde").ecrire();
  assert.equal((await l.env.DB.prepare("SELECT visites FROM lieux WHERE id = ?").bind(lieu).first("visites")), 1);
});

test("YAM Links : entre amis, accord des deux, limites, retrait et couple fermé", async () => {
  const [a, b, c] = await Promise.all(["Alba", "Bruno", "Celia"].map((n) => Joueur.neuf(n)));
  await a.non("yamin_lier", { id: b.id, genre: "vie" }, "link_friends");
  for (const x of [b, c]) { await a.fait("yamin_demander", { id: x.id }); await x.fait("yamin_repondre", { id: a.id, oui: true }); }
  await a.non("yamin_lier", { id: b.id, genre: "couple" }, "link_adult");
  await a.non("yamin_lier", { id: b.id, genre: "ennemi" }, "bad_request");
  await a.fait("yamin_lier", { id: b.id, genre: "jumeau" });
  await a.non("yamin_lier", { id: b.id, genre: "vie" }, "link_have");
  assert.equal((await a.fait("yamin_liens")).liens.length, 0); // rien sans accord
  assert.ok(b.evs.some((e) => e.e === "yamin" && e.d.genre === "lien"));
  await Promise.all([b.act("yamin_lien_repondre", { id: a.id, oui: true }), b.act("yamin_lien_repondre", { id: a.id, oui: true })]);
  assert.deepEqual((await a.fait("yamin_liens")).liens.map((x) => [x.id, x.genre]), [[b.id, "jumeau"]]);
  await a.non("yamin_lier", { id: c.id, genre: "jumeau" }, "link_full");
  await a.fait("yamin_lier", { id: c.id, genre: "famille" });
  await c.fait("yamin_lien_repondre", { id: a.id, oui: false });
  assert.equal((await c.fait("yamin_liens")).liens.length, 0);
  // Visibles par ses amis ; caché dès que l'autre personne ne veut pas apparaître.
  assert.equal((await c.fait("yamin_profil", { id: a.id })).liens.length, 1);
  await b.fait("yamin_liens_voir", { qui: "personne" });
  assert.equal((await c.fait("yamin_profil", { id: a.id })).liens.length, 0);
  await b.fait("yamin_delier", { id: a.id });
  assert.equal((await a.fait("yamin_liens")).liens.length, 0);
  await a.fait("yamin_lier", { id: b.id, genre: "vie" });
  await b.fait("yamin_lien_repondre", { id: a.id, oui: true });
  await b.fait("yamin_retirer", { id: a.id });
  assert.equal((await a.fait("yamin_liens")).liens.length, 0); // plus amis, plus de lien
  // Invitation : vers un ami présent, sans le déplacer.
  await a.fait("yamin_inviter", { id: c.id });
  assert.ok(c.evs.some((e) => e.d.genre === "invitation" && e.d.lieu === "plaza"));
  await a.non("yamin_inviter", { id: b.id }, "yamin_occupe");
});

test("badge YVIP dans YAMIN, bannières réservées", async () => {
  const a = await Joueur.neuf("Dorine"), b = await Joueur.neuf("Emile"), reglage = { bio: "", banniere: 13, statut: "en_ligne", trouvable: true, demandes: true, rejoindre: true, profil: "tous" };
  await a.non("yamin_regler", reglage, "vip_only");
  await a.fait("vip_buy", { days: 1, price: 40, order: ordre() });
  await a.fait("vip_style", { theme: "", bubble: "", card: "or" });
  await a.fait("yamin_regler", reglage);
  const p = await b.fait("yamin_profil", { id: a.id });
  assert.deepEqual([p.vip, p.carte, p.jours], [true, "or", 0]);
  assert.equal((await a.fait("yamin_profil", { id: "" })).jours, 1);
  const enBase = JSON.parse(await l.env.DB.prepare("SELECT donnees FROM profils WHERE compte = ?").bind(a.id).first("donnees"));
  assert.ok(enBase.vip.until > Date.now() / 1000);
});
