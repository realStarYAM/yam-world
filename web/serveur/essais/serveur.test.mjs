// node --test web/serveur/essais/ : comptes, monnaies, triche, présence et modération, sur un serveur local neuf.
import test, { before, after } from "node:test";
import assert from "node:assert/strict";
import { ADULTE } from "./outils.mjs";
import { demarrer } from "../../../Outils/web/local.mjs";
import { create } from "../src/profil.js";
import { Fusion } from "../src/fusion.js";

const CLE = "cle-de-moderation-pour-essai-seulement";
let l, ip = 0;
before(async () => { l = await demarrer({ vars: { CLE_MODERATION: CLE } }); });
after(() => l.fermer());

const api = async (chemin, corps = {}, jeton = "", adresse = "10.0.0." + ++ip) => {
  const r = await fetch(`${l.adresse}/api/${chemin}`, { method: "POST", body: JSON.stringify(corps), headers: { "cf-connecting-ip": adresse, ...(jeton && { authorization: "Bearer " + jeton }) } });
  return { status: r.status, ...(await r.json()) };
};
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
async function jusqua(f, quoi) { for (let i = 0; i < 200; i++) { const v = await f(); if (v) return v; await attendre(10); } assert.fail("jamais vu : " + quoi); }

class Joueur {
  evs = []; n = 0; rep = new Map(); code = 0;
  static async neuf(nom) {
    const j = new Joueur();
    Object.assign(j, await api("compte", ADULTE));
    await j.entrer();
    if (nom) { const r = await j.act("create_profile", { name: nom, look: create("x").look }); assert.ok(r.ok, r.error); }
    return j;
  }
  async entrer() {
    this.code = 0;
    const w = (this.w = new WebSocket(l.adresse.replace("http", "ws") + "/api/lien", ["yam1", this.jeton]));
    w.onmessage = (m) => { const d = JSON.parse(m.data); if (d.i) { this.rep.get(d.i)(d.r); this.rep.delete(d.i); } else this.evs.push(d); };
    w.onclose = (e) => { if (this.w === w) this.code = e.code; };
    await new Promise((r, x) => { w.onopen = r; w.onerror = x; });
    return this;
  }
  act(a, p = {}) { return new Promise((r) => { this.rep.set(++this.n, r); this.w.send(JSON.stringify({ i: this.n, a, p })); }); }
  vu(e, ok = () => true) { return jusqua(() => this.evs.find((x) => x.e === e && ok(x.d)), e); }
  async profil() { return (await this.act("hello")).data.profile; }
  async partir() { this.w.close(); await jusqua(() => !l.objets.get("monde").prises.has(this.id), "départ"); }
}
const base = (sql, ...a) => l.env.DB.prepare(sql).bind(...a).all().then((r) => r.results);
const seance = (j) => l.objets.get("monde").regles.sessions.get(j.id);
const ordre = () => [...crypto.getRandomValues(new Uint8Array(16))].map((b) => b.toString(16).padStart(2, "0")).join("");

test("compte neuf : cadeau une seule fois, gardé après la déconnexion", async () => {
  const j = await Joueur.neuf("Igname");
  let p = await j.profil();
  assert.deepEqual([p.coins, p.iams, p.books, p.strikes], [150, 2500, undefined, undefined]);
  assert.equal((await j.act("create_profile", { name: "Autre", look: p.look })).error, "already_created");
  await j.partir();
  await j.entrer();
  p = await j.profil();
  assert.deepEqual([p.name, p.coins, p.iams], ["Igname", 150, 2500]);
});

test("aucun secret en clair dans la base", async () => {
  const j = await Joueur.neuf();
  const { code } = await api("code", {}, j.jeton);
  const tout = JSON.stringify([await base("SELECT * FROM comptes"), await base("SELECT * FROM appareils"), await base("SELECT * FROM codes")]);
  for (const s of [j.jeton, j.cle, j.cle.replaceAll("-", ""), code, code.replace("-", "")]) assert.ok(!tout.includes(s));
});

test("même compte sur un autre appareil : code valable une fois, clé de secours", async () => {
  const j = await Joueur.neuf("Deux Ecrans");
  const { code } = await api("code", {}, j.jeton);
  const b = Object.assign(new Joueur(), await api("lier", { code: code.toLowerCase() }));
  assert.equal(b.id, j.id);
  assert.notEqual(b.jeton, j.jeton);
  assert.equal((await api("lier", { code })).status, 404);
  assert.ok((await j.act("shop_gift")).ok);
  await b.entrer();
  await jusqua(() => j.code === 4001, "premier appareil refermé");
  assert.equal((await b.profil()).coins, 200);
  assert.equal((await api("retrouver", { cle: j.cle })).id, j.id);
  const neuve = await api("cle", {}, b.jeton);
  assert.equal((await api("retrouver", { cle: j.cle })).status, 404);
  assert.equal((await api("retrouver", { cle: neuve.cle })).id, j.id);
  assert.ok((await api("deconnecter", {}, b.jeton)).ok);
  assert.equal((await api("code", {}, j.jeton)).status, 401);
});

test("jeton inconnu refusé, essais de codes limités", async () => {
  const w = new WebSocket(l.adresse.replace("http", "ws") + "/api/lien", ["yam1", "0".repeat(64)]);
  assert.equal(await new Promise((r) => { w.onclose = (e) => r(e.code); }), 4002);
  let dernier;
  for (let i = 0; i < 8; i++) dernier = await api("lier", { code: "AAAA-AAA" + i }, "", "9.9.9.9");
  assert.equal(dernier.status, 429);
});

test("achats : prix, solde, doublons et renvois vérifiés ici", async () => {
  const j = await Joueur.neuf("Acheteur");
  const o = ordre(), achat = (p) => j.act("shop_buy", { item: "chaise", cur: "", price: 25, order: o, ...p });
  assert.equal((await achat({ price: 1 })).error, "price_changed");
  assert.ok((await achat()).ok);
  assert.ok((await achat()).data.again);
  assert.equal((await achat({ item: "fauteuil", price: 60 })).error, "bad_request");
  let p = await j.profil();
  assert.deepEqual([p.coins, p.furniture.chaise], [125, 3]);
  assert.ok((await achat({ cur: "iams", price: 250, order: ordre() })).ok);
  p = await j.profil();
  assert.deepEqual([p.coins, p.iams, p.furniture.chaise], [125, 2250, 4]);
  assert.equal((await achat({ item: "inconnu", order: ordre() })).error, "not_for_sale");
  const r = await Promise.all(Array.from({ length: 6 }, () => j.act("shop_gift")));
  assert.equal(r.filter((x) => x.ok).length, 1);
  await jusqua(async () => (await base("SELECT * FROM commandes WHERE compte = ?", j.id)).length === 2, "reçus");
  const enBase = JSON.parse((await base("SELECT donnees FROM profils WHERE compte = ?", j.id))[0].donnees);
  assert.equal(enBase.coins, 175);
});

test("messages déformés sans effet", async () => {
  const j = await Joueur.neuf("Curieux");
  for (const [a, p] of [["constructor", {}], ["purchase", {}], ["__proto__", {}], ["move", { x: 1 }], ["move", { x: 1.5, y: 2 }], ["move", { x: 1, y: 2, z: 3 }], ["shop_gift", { gain: 9999 }], ["chat", { text: 5 }], ["set_look", { look: [] }], ["move", null]]) assert.equal((await j.act(a, p)).error, "bad_request", a);
  j.w.send("pas du json");
  j.w.send("[]");
  assert.ok((await j.act("hello")).ok);
  assert.equal((await j.act("set_look", { look: { ...create("x").look, top: "__proto__" } })).error, "bad_look");
});

test("mini-jeux : score impossible refusé et noté, sans sanction", async () => {
  const j = await Joueur.neuf("Presse");
  const { token } = (await j.act("game_start", { game: "harvest" })).data;
  assert.equal((await j.act("game_finish", { token, score: 60 })).error, "bad_score");
  assert.equal((await j.act("game_finish", { token, score: 1 })).error, "bad_request");
  const t2 = (await j.act("game_start", { game: "harvest" })).data.token;
  seance(j).gameT0 -= 30;
  const r = await j.act("game_finish", { token: t2, score: 30 });
  assert.ok(r.data.gain > 0 && r.data.cur === "iams");
  await jusqua(async () => (await base("SELECT * FROM preuves WHERE compte = ? AND genre = 'partie'", j.id)).length === 1, "preuve");
  assert.equal((await base("SELECT * FROM bannissements WHERE compte = ?", j.id)).length, 0);
  assert.equal(j.code, 0);
});

test("fusion : la victoire est rejouée ici", async () => {
  const j = await Joueur.neuf("Fusionneur");
  const { token } = (await j.act("game_start", { game: "fusion" })).data;
  // Joueur simple : garde les grosses tuiles dans un coin.
  const f = new Fusion(token);
  let moves = "", gagne = false;
  const essai = (w) => { const g = Object.assign(Object.create(Fusion.prototype), f, { cells: [...f.cells] }); return g.push(w) ? g : null; };
  const note = (g, d) => { if (d === 0) return g.cells.filter((c) => !c).length * 3 + g.cells.reduce((s, c, i) => s + c * c * [16, 12, 8, 4, 6, 5, 4, 3, 2, 2, 1, 1, 0, 0, 0, 0][i], 0) / 40; let m = -1; for (const w of "hbgd") { const h = Object.assign(Object.create(Fusion.prototype), g, { cells: [...g.cells] }); if (h.push(w)) m = Math.max(m, note(h, d - 1)); } return m; };
  while (!gagne && moves.length < 3000) {
    let best = "", m = -2;
    for (const w of "hbgd") { const g = essai(w); if (g) { const n = note(g, 3); if (n > m) { m = n; best = w; } } }
    if (!best) break;
    f.push(best); moves += best; gagne = f.won;
  }
  seance(j).gameT0 -= 10000;
  const r = await j.act("fusion_finish", { token, moves });
  assert.ok(r.ok, r.error);
  assert.deepEqual([r.data.gain, r.data.score], [gagne ? 5 : 0, f.score]);
  assert.equal((await j.act("fusion_finish", { token, moves })).error, "bad_request");
});

test("présence, marche, chat et blocage entre deux joueurs", async () => {
  const a = await Joueur.neuf("Alpha"), b = await Joueur.neuf("Beta");
  await a.act("hello");
  await b.act("hello");
  await a.vu("joined", (d) => d.id === b.id);
  assert.ok((await b.act("hello")).data.room.players.some((p) => p.id === a.id && p.coins === undefined));
  const s = seance(b).tile;
  let ok = false;
  for (const [x, y] of [[-1, 0], [0, 1], [0, -1], [-2, 0], [1, 0]]) if (!ok) ok = (await b.act("move", { x: s[0] + x, y: s[1] + y })).ok;
  assert.ok(ok);
  await a.vu("move", (d) => d.id === b.id);
  assert.equal((await b.act("chat", { text: "bonjour" })).error, "guided");
  await a.act("set_guided", { on: false });
  await b.act("set_guided", { on: false });
  assert.ok((await b.act("chat", { text: "bonjour merde" })).ok);
  assert.equal((await a.vu("chat")).d.text, "bonjour ♥♥♥♥♥");
  assert.equal((await b.act("chat", { text: "écris à moi@exemple.fr" })).error, "chat_pii");
  assert.ok((await a.act("block", { id: b.id })).ok);
  await a.vu("left", (d) => d.id === b.id);
  const n = a.evs.length;
  await b.act("quick", { index: 0 });
  await a.act("hello");
  assert.equal(a.evs.slice(n).filter((x) => x.e === "chat").length, 0);
});

test("lieux, maison et véhicule", async () => {
  const j = await Joueur.neuf("Voyageur");
  for (const room of ["cafe", "home", "city"]) { const r = await j.act("travel", { room }); assert.ok(r.ok, room + r.error); j.lieu = r.data.room; }
  assert.equal(j.lieu.cars.length, 1);
  assert.equal((await j.act("car_enter")).error, "too_far");
  const s = seance(j);
  s.tile = [Math.floor(s.car.x) + 2, Math.floor(s.car.y)];
  const e = await j.act("car_enter");
  assert.ok(e.ok, e.error);
  const bond = await j.act("car_move", { x: 5, y: 5, a: 0, v: 10 });
  assert.equal(bond.error, "bad_move");
  assert.ok((await j.act("car_move", { x: s.car.x, y: s.car.y + 0.5, a: 0, v: 3 })).ok);
  assert.ok((await j.act("car_exit")).ok);
  assert.ok((await j.act("travel", { room: "home" })).ok);
  assert.ok((await j.act("home_place", { item: "chaise", x: 2, y: 5, rot: 0 })).ok);
  assert.equal((await j.act("home_place", { item: "chaise", x: 2, y: 5, rot: 0 })).error, "bad_place");
});

test("partie hors ligne reprise une fois, avec un plafond", async () => {
  const j = Object.assign(new Joueur(), await api("compte", ADULTE));
  const p = { ...create("local"), name: "Ancien", coins: 900000, iams: 40, books: { coins: { in: 900000, out: 0 }, iams: { in: 40, out: 0 } }, gifts: { bienvenue: 1 }, wear: ["triche"], blocked: { bot_1: "Bot" } };
  const r = await api("importer", { profil: p }, j.jeton);
  assert.deepEqual([r.coins, r.iams, r.plafond], [1000, 40, true]);
  assert.equal((await api("importer", { profil: p }, j.jeton)).ok, false);
  await j.entrer();
  const q = await j.profil();
  assert.deepEqual([q.name, q.coins, q.iams, q.wear, q.blocked, q.id], ["Ancien", 1000, 40, [], {}, j.id]);
  assert.equal((await base("SELECT * FROM preuves WHERE compte = ? AND genre = 'import'", j.id)).length, 1);
});

test("une partie hors ligne truquée n'apporte ni YVIP ni objet exclusif", async () => {
  const j = Object.assign(new Joueur(), await api("compte", ADULTE));
  const p = { ...create("local"), name: "Truqueur", gifts: { bienvenue: 1 }, wear: ["vip_couronne", "fete_givre", "head_fleurs"], moves: ["vip_salut", "dance_robot"], furniture: { vip_trone: 5, fete_lanterne: 2, chaise: 3 }, vip: { until: 9e12, days: 9999, theme: "rgb_or", bubble: "or", card: "or" }, spins: [], missions: { active: [{ id: "potager", t0: 1, n: 999 }], done: {}, total: 99 } };
  p.home.floor = p.home.wall = 7;
  p.home.items = [{ uid: 1, item: "vip_trone", x: 2, y: 2, rot: 0 }, { uid: 2, item: "chaise", x: 6, y: 6, rot: 0 }];
  assert.ok((await api("importer", { profil: p }, j.jeton)).ok);
  const e = JSON.parse((await base("SELECT donnees FROM profils WHERE compte = ?", j.id))[0].donnees);
  assert.deepEqual(e.vip, { until: 0, days: 0, theme: "", bubble: "", card: "" });
  assert.deepEqual([e.wear, e.moves, e.furniture, e.missions.active, e.home.floor, e.home.wall, e.home.items.map((o) => o.item)], [["head_fleurs"], ["dance_robot"], { chaise: 3 }, [], 0, 0, ["chaise"]]);
  await j.entrer();
  assert.equal((await j.act("vip_style", { theme: "rgb_or", bubble: "", card: "" })).error, "vip_only");
  j.partir?.();
});

test("création de comptes et adresses IPv6 : les limites tiennent", async () => {
  const creer = async (a) => (await fetch(l.adresse + "/api/compte", { method: "POST", body: JSON.stringify(ADULTE), headers: { "cf-connecting-ip": a } })).status;
  const s = [];
  for (let i = 1; i <= 4; i++) s.push(await creer("2001:db8:1:2::" + i)); // même abonné, adresses différentes
  assert.deepEqual(s, [200, 200, 200, 429]);
  assert.equal(await creer("2001:db8:1:3::1"), 200);
});

test("bannissement : par une personne, avec preuve, et contestable", async () => {
  const a = await Joueur.neuf("Temoin"), b = await Joueur.neuf("Visee");
  await a.act("hello"); await b.act("hello");
  assert.ok((await a.act("report", { id: b.id, reason: "triche" })).ok);
  const mod = (quoi, p = {}) => api("moderation/" + quoi, p, CLE);
  assert.equal((await api("moderation/liste", {}, "mauvaise-cle")).status, 403);
  const piece = await jusqua(async () => (await mod("liste")).signalements.find((s) => s.compte === b.id), "signalement");
  assert.equal((await mod("bannir", { compte: b.id, raison: "x", jours: 0, preuve: 9999 })).ok, false);
  assert.equal((await mod("bannir", { compte: b.id, raison: "", jours: 0, genre: "signalement", preuve: piece.id })).ok, false);
  assert.ok((await mod("bannir", { compte: b.id, raison: "Triche prouvée", jours: 0, genre: "signalement", preuve: piece.id })).ok);
  await jusqua(() => b.code === 4003, "fermeture");
  assert.equal((await b.vu("banni")).d.raison, "Triche prouvée");
  await b.entrer();
  await jusqua(() => b.code === 4003, "retour refusé");
  assert.equal((await api("appel", {}, a.jeton)).ok, false);
  assert.ok((await api("appel", { texte: "C'est une erreur." }, b.jeton)).ok);
  assert.equal((await mod("dossier", { compte: b.id })).appels.length, 1);
  assert.ok((await mod("lever", { compte: b.id })).ok);
  await b.entrer();
  assert.equal((await b.profil()).name, "Visee");
});

test("suppression complète d'un compte", async () => {
  const j = await Joueur.neuf("Parti");
  await j.act("shop_buy", { item: "chaise", cur: "", price: 25, order: ordre() });
  assert.equal((await api("supprimer", {}, j.jeton)).ok, false);
  assert.ok((await api("supprimer", { confirmer: "SUPPRIMER" }, j.jeton)).ok);
  await attendre(50);
  for (const t of ["appareils", "profils", "commandes"]) assert.equal((await base(`SELECT * FROM ${t} WHERE compte = ?`, j.id)).length, 0, t);
});

test("fichiers du jeu servis compressés, bien nommés et gardés", async () => {
  const { tous, directs } = await (await fetch(l.adresse + "/donnees/liste.json")).json();
  for (const f of [tous.find((x) => x.endsWith(".wasm")), tous.find((x) => x.endsWith(".js"))]) {
    const r = await fetch(`${l.adresse}/${f}`);
    assert.equal(r.status, 200);
    assert.match(r.headers.get("content-type"), f.endsWith(".wasm") ? /^application\/wasm$/ : /javascript/);
    assert.match(r.headers.get("cache-control"), /immutable/);
    const b = new Uint8Array(await r.arrayBuffer());
    if (f.endsWith(".wasm")) assert.deepEqual([...b.slice(0, 4)], [0, 0x61, 0x73, 0x6d]);
  }
  assert.equal((await fetch(l.adresse + "/jeu/absent.js")).status, 404);
  const m = await fetch(`${l.adresse}/donnees/${Object.values(directs)[0]}`, { headers: { range: "bytes=10-19" } });
  assert.deepEqual([m.status, (await m.arrayBuffer()).byteLength], [206, 10]);
});
