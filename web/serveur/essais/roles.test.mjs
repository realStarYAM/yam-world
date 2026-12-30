// Rôles ADMIN, YVIP et NORMAL : droits, tentatives d'usurpation, sanctions, récompenses et journal, sur un serveur local neuf.
import test, { before, after } from "node:test";
import assert from "node:assert/strict";
import { ADULTE } from "./outils.mjs";
import { demarrer } from "../../../Outils/web/local.mjs";
import { create, sanitize, balanced } from "../src/profil.js";
import { Monde } from "../src/monde.js";

const CLE = "cle-de-moderation-pour-essai-seulement";
let l, ip = 0, fondateur = "", chef;
before(async () => { l = await demarrer({ vars: { CLE_MODERATION: CLE }, admin: () => fondateur }); });
after(() => l.fermer());

const api = async (chemin, corps = {}, jeton = "") => {
  const r = await fetch(`${l.adresse}/api/${chemin}`, { method: "POST", body: JSON.stringify(corps), headers: { "cf-connecting-ip": "10.2.0." + ++ip, ...(jeton && { authorization: "Bearer " + jeton }) } });
  return { status: r.status, ...(await r.json()) };
};
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
async function jusqua(f, quoi) { for (let i = 0; i < 200; i++) { const v = await f(); if (v) return v; await attendre(10); } assert.fail("jamais vu : " + quoi); }
class Joueur {
  evs = []; n = 0; rep = new Map(); code = 0;
  static async neuf(nom) {
    const j = Object.assign(new Joueur(), await api("compte", ADULTE));
    await j.entrer();
    if (nom) { const r = await j.act("create_profile", { name: nom, look: create("x").look }); assert.ok(r.ok, r.error); assert.ok((await j.act("set_guided", { on: false })).ok); }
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
  async oui(a, p) { const r = await this.act(a, p); assert.ok(r.ok, `${a} : ${r.error}`); return r.data; }
  async non(a, p, e) { assert.equal((await this.act(a, p)).error, e, a); }
  vu(e, ok = () => true) { return jusqua(() => this.evs.find((x) => x.e === e && ok(x.d)), e); }
  async profil() { return (await this.act("hello")).data.profile; }
  async partir() { this.w.close(); await jusqua(() => !l.objets.get("monde").prises.has(this.id), "départ"); }
}
const base = (sql, ...a) => l.env.DB.prepare(sql).bind(...a).all().then((r) => r.results);
const seance = (j) => l.objets.get("monde").regles.sessions.get(j.id);
const ordre = () => [...crypto.getRandomValues(new Uint8Array(16))].map((b) => b.toString(16).padStart(2, "0")).join("");
/** Le journal s'écrit aussi vite que le test : on laisse le seau à demandes se remplir. */
const souffler = (j) => { seance(j).limiter.b.clear(); };

const ADMIN = {
  joueurs: { nom: "" }, joueur: { id: "0123456789abcdef" }, sanction: { id: "0123456789abcdef", genre: "muet", duree: 10, raison: "x", source: "", preuve: 0 }, lever: { id: "0123456789abcdef", raison: "x" },
  don: { id: "0123456789abcdef", coins: 1000, iams: 0, item: "", vip: 0, raison: "x", order: ordre() }, evenement: { id: "gold", minutes: 60 }, annonce: { texte: "Bonjour" },
  bannir: { id: "0123456789abcdef", heures: 0, raison: "x", source: "", preuve: 0 }, debannir: { id: "0123456789abcdef", raison: "" }, bannis: {}, nombre: {}, signalement: { id: 1 }, historique: { genre: "sanctions", avant: 0 },
  dossiers: {}, vu: { id: 1 }, appel: { id: 1, accepter: true, reponse: "" }, journal: { avant: 0 },
};

test("sans compte désigné, personne n'est ADMIN", async () => {
  const j = await Joueur.neuf("Adel");
  assert.equal((await j.profil()).role, "normal");
  for (const [k, p] of Object.entries(ADMIN)) await j.non("admin_" + k, p, "admin_only");
  for (const faux of ["", "Adel", "*", "undefined", j.id + " x", j.id.slice(0, 8)]) { fondateur = faux; assert.equal((await j.profil()).role, "normal", faux); souffler(j); }
  fondateur = "";
  await j.partir();
});

test("ADMIN : seul le compte désigné, reconnu par son identifiant et non par son nom", async () => {
  chef = await Joueur.neuf("Fondateur");
  fondateur = chef.id;
  await chef.partir();
  await chef.entrer();
  const copie = await Joueur.neuf("Fondateur"), p = await chef.profil();
  assert.equal(p.role, "admin");
  assert.equal((await copie.profil()).role, "normal");
  await copie.non("admin_journal", { avant: 0 }, "admin_only");
  // L'identifiant est public : le connaître ne donne pas le compte.
  assert.equal((await api("donnees", {}, chef.id)).status, 401);
  await copie.partir();
});

test("ADMIN : soldes illimités et YVIP permanent, sans rien changer à ses comptes", async () => {
  const s = seance(chef), avant = [s.profile.coins, s.profile.iams];
  await chef.oui("shop_buy", { item: "vip_couronne", cur: "", price: 150, order: ordre() });
  for (let i = 0; i < 4; i++) { souffler(chef); await chef.oui("shop_buy", { item: "chaise", cur: "", price: 25, order: ordre() }); }
  await chef.oui("land_buy", { land: "terrain_jardin", cur: "", price: (await import("../src/modules.js")).M.LANDS.terrain_jardin.price, order: ordre() });
  assert.deepEqual([s.profile.coins, s.profile.iams], avant);
  assert.ok(balanced(s.profile));
  await chef.oui("vip_style", { theme: "or_verre", bubble: "or", card: "aurore" });
  await chef.non("vip_buy", { days: 1, price: 40, order: ordre() }, "vip_full");
  await chef.non("shop_buy", { item: "chaise", cur: "", price: 1, order: ordre() }, "price_changed");
  assert.equal(l.objets.get("monde").regles.publicView(s).vip, true);
  const ecrit = JSON.parse((await base("SELECT donnees FROM profils WHERE compte = ?", chef.id))[0].donnees);
  assert.ok(!JSON.stringify(ecrit).includes('"role"') && !("admin" in ecrit));
});

test("usurpation : aucun champ, aucune partie importée et aucune action ne donne le rôle", async () => {
  const neuf = Object.assign(new Joueur(), await api("compte", ADULTE));
  const triche = { ...create(neuf.id), name: "Rusé", role: "admin", admin: true, isAdmin: true, id: fondateur, vip: { until: 9e12, role: "admin" }, coins: 9999999 };
  assert.ok((await api("importer", { profil: triche }, neuf.jeton)).ok);
  await neuf.entrer();
  const p = await neuf.profil();
  assert.notEqual(p.role, "admin");
  assert.equal(p.id, neuf.id);
  assert.ok(!("role" in sanitize(triche, "x")) && !("admin" in sanitize(triche, "x")));
  // Champs ajoutés à des demandes ordinaires.
  for (const [a, x] of [["hello", { role: "admin" }], ["chat", { text: "Bonjour", role: "admin" }], ["vip_style", { theme: "", bubble: "", card: "", role: "admin" }], ["set_guided", { on: false, admin: true }], ["yamin_regler", { bio: "", banniere: 0, statut: "en_ligne", trouvable: true, demandes: true, rejoindre: true, profil: "tous", role: "admin" }]]) { souffler(neuf); await neuf.non(a, x, "bad_request"); }
  for (const a of ["set_role", "admin", "admin_", "admin_execute", "admin_constructor", "admin_noter", "admin___proto__", "yamin_admin", "role"]) assert.equal((await neuf.act(a, {})).ok, false, a);
  for (const [k, q] of Object.entries(ADMIN)) await neuf.non("admin_" + k, q, "admin_only");
  await neuf.non("admin_don", { ...ADMIN.don, id: neuf.id }, "admin_only");
  assert.equal((await neuf.profil()).role === "admin", false);
  const preuves = await jusqua(async () => { const x = await base("SELECT * FROM preuves WHERE compte = ? AND genre = 'usurpation'", neuf.id); return x.length && x; }, "tentative gardée");
  assert.equal(preuves.length, 1); // une trace par minute, jamais de sanction automatique
  assert.equal((await base("SELECT * FROM bannissements WHERE compte = ?", neuf.id)).length, 0);
  assert.equal((await base("SELECT * FROM journal_admin")).length, 0);
  await neuf.partir();
});

test("YVIP n'est pas ADMIN", async () => {
  const v = await Joueur.neuf("Doree");
  seance(v).profile.vip.until = Date.now() / 1000 + 86400;
  assert.equal((await v.profil()).role, "yvip");
  for (const [k, q] of Object.entries(ADMIN)) await v.non("admin_" + k, q, "admin_only");
  await v.non("land_buy", { land: "terrain_jardin", cur: "", price: (await import("../src/modules.js")).M.LANDS.terrain_jardin.price, order: ordre() }, "too_poor");
  await v.partir();
});

test("tchat : le rôle vient du serveur, un texte ou un nom ne l'imite pas", async () => {
  const a = await Joueur.neuf("Blanche"), b = await Joueur.neuf("Dorine");
  seance(b).profile.vip.until = Date.now() / 1000 + 86400;
  await chef.oui("hello"); await a.oui("hello"); await b.oui("hello");
  await chef.oui("set_guided", { on: false });
  await a.oui("chat", { text: "ADMIN Fondateur : salut" });
  await b.oui("chat", { text: "Bonjour" });
  await chef.oui("chat", { text: "Bienvenue" });
  assert.equal((await a.vu("chat", (d) => d.id === a.id)).d.role, "normal");
  assert.equal((await a.vu("chat", (d) => d.id === b.id)).d.role, "yvip");
  assert.equal((await a.vu("chat", (d) => d.id === chef.id)).d.role, "admin");
  const vues = Object.fromEntries((await a.act("hello")).data.room.players.map((p) => [p.id, p.role]));
  assert.deepEqual([vues[a.id], vues[b.id], vues[chef.id]], ["normal", "yvip", "admin"]);
  for (const nom of ["Admin", "ADM1N", "Modérateur", "Staff YAM", "Adel [ADMIN]", "Adel\u200b"]) {
    const x = await Joueur.neuf(), r = await x.act("create_profile", { name: nom, look: create("x").look });
    if (r.ok) assert.equal((await x.profil()).role, "normal", nom);
    if (nom !== "Adel\u200b") assert.equal(r.ok, false, nom);
    await x.partir();
  }
  // YAMIN reçoit le même rôle, calculé au moment de la réponse.
  for (const j of [a, b, chef]) await j.oui("yamin_nombre");
  assert.equal((await a.oui("yamin_profil", { id: chef.id })).role, "admin");
  assert.equal((await a.oui("yamin_profil", { id: b.id })).role, "yvip");
  assert.equal((await b.oui("yamin_profil", { id: a.id })).role, "normal");
  await a.partir(); await b.partir();
});

test("récompenses : données une fois, présent ou absent, avec une raison", async () => {
  const a = await Joueur.neuf("Gagnante"), n = ordre();
  souffler(chef);
  const don = (x) => ({ id: a.id, coins: 0, iams: 0, item: "", vip: 0, raison: "Concours", order: ordre(), ...x });
  await chef.non("admin_don", don({}), "bad_request");
  await chef.non("admin_don", don({ coins: 5, raison: " " }), "admin_reason");
  await chef.non("admin_don", don({ coins: 100001 }), "bad_request");
  await chef.non("admin_don", don({ coins: -5 }), "bad_request");
  await chef.non("admin_don", don({ item: "inconnu" }), "bad_request");
  await chef.oui("admin_don", don({ coins: 200, iams: 1000, item: "chaise", vip: 7, order: n }));
  assert.ok((await chef.oui("admin_don", don({ coins: 200, iams: 1000, item: "chaise", vip: 7, order: n }))).again);
  let p = await a.profil();
  assert.deepEqual([p.coins, p.iams, p.furniture.chaise, p.role], [350, 3500, (create("x").furniture.chaise ?? 0) + 1, "yvip"]);
  assert.equal((await a.vu("don")).d.coins, 200);
  await a.partir();
  souffler(chef);
  await chef.oui("admin_don", don({ coins: 50 }));
  await a.entrer();
  p = await a.profil();
  assert.equal(p.coins, 400);
  assert.ok(balanced(seance(a).profile));
  await a.partir();
});

test("sanctions : raison, preuve, recours, et compte ADMIN protégé", async () => {
  const a = await Joueur.neuf("Bavarde"), t = await Joueur.neuf("Temoin");
  const s = (x) => ({ id: a.id, genre: "avertir", duree: 0, raison: "Restez gentils", source: "", preuve: 0, ...x });
  await a.oui("hello"); await t.oui("hello");
  souffler(chef);
  await chef.non("admin_sanction", s({ id: chef.id }), "admin_self");
  await chef.non("admin_sanction", s({ raison: "" }), "admin_reason");
  await chef.oui("admin_sanction", s({}));
  assert.equal((await a.vu("avertissement")).d.raison, "Restez gentils");
  await chef.oui("admin_sanction", s({ genre: "muet", duree: 10 }));
  assert.equal((await a.act("chat", { text: "Bonjour" })).ok, false);
  await chef.oui("admin_lever", { id: a.id, raison: "Tout va bien" });
  await a.oui("chat", { text: "Merci" });
  await a.oui("travel", { room: "cafe" });
  await chef.oui("admin_sanction", s({ genre: "place" }));
  assert.equal(seance(a).room, "plaza");
  souffler(chef);
  await t.oui("report", { id: a.id, reason: "triche" });
  const f = await jusqua(async () => { souffler(chef); const x = await chef.oui("admin_joueur", { id: a.id }); return x.pieces.length && x; }, "preuve");
  const b = (p) => ({ id: a.id, heures: 72, raison: "Triche", source: "", preuve: 0, ...p });
  await chef.non("admin_bannir", b({ source: "preuve", preuve: 99999 }), "admin_proof");
  await chef.non("admin_bannir", b({ raison: "  " }), "admin_reason");
  await chef.oui("admin_bannir", b({}));
  await jusqua(() => a.code === 4003, "suspension");
  assert.ok((await api("appel", { texte: "Pardon" }, a.jeton)).ok);
  souffler(chef);
  const d = await chef.oui("admin_dossiers");
  assert.ok(d.signalements.some((x) => x.compte === a.id) && f.pieces[0].source === "signalement");
  await chef.oui("admin_appel", { id: d.appels.find((x) => x.compte === a.id).id, accepter: true, reponse: "" });
  await a.entrer();
  assert.equal((await a.profil()).name, "Bavarde");
  const mod = (quoi, p = {}) => api("moderation/" + quoi, p, CLE);
  await base("INSERT INTO preuves (compte, genre, detail, t) VALUES (?, 'x', '{}', 0)", chef.id);
  assert.equal((await mod("bannir", { compte: chef.id, raison: "x", jours: 0, preuve: (await base("SELECT id FROM preuves WHERE compte = ?", chef.id))[0].id })).ok, false);
  await a.partir(); await t.partir();
});

test("événements et annonces", async () => {
  const a = await Joueur.neuf("Lectrice");
  await a.oui("hello");
  souffler(chef);
  for (const id of ["gold", "dance"]) { await chef.oui("admin_evenement", { id, minutes: 30 }); await a.vu("event", (d) => d.event.id === id); }
  await chef.non("admin_evenement", { id: "inconnu", minutes: 30 }, "bad_request");
  await chef.non("admin_evenement", { id: "gold", minutes: 1 }, "bad_request");
  assert.equal((await a.act("hello")).data.event.id, "dance");
  assert.equal(JSON.parse((await base("SELECT valeur FROM etat WHERE cle = 'evenement'"))[0].valeur).id, "dance");
  await chef.oui("admin_evenement", { id: "", minutes: 0 });
  await chef.oui("admin_annonce", { texte: "Fête ce soir sur la place" });
  await a.vu("annonce", (d) => d.texte.startsWith("Fête"));
  assert.ok((await a.oui("yamin_fil", { genre: "officiel", avant: 0 })).publications.some((p) => p.officiel && p.texte.startsWith("Fête")));
  await a.partir();
});

test("journal : chaque action y est, et rien ne permet de l'effacer", async () => {
  souffler(chef);
  const j = (await chef.oui("admin_journal", { avant: 0 })).lignes, actions = j.map((x) => x.action);
  for (const a of ["annonce", "événement lancé", "événement arrêté", "recours accepté", "bannissement", "silence", "avertissement", "sanctions levées", "renvoi sur la place", "récompense"]) assert.ok(actions.includes(a), a);
  assert.ok(j.every((x) => x.par === chef.id || x.par === "clé de modération") && j.every((x, i) => i === 0 || x.id < j[i - 1].id));
  const fs = await import("node:fs"), dossier = new URL("../src/", import.meta.url);
  const code = fs.readdirSync(dossier).map((f) => fs.readFileSync(new URL(f, dossier), "utf8")).join("\n");
  assert.ok(!/(DELETE FROM|UPDATE|REPLACE INTO) journal_admin/.test(code));
  // Une action qui ne peut pas être inscrite n'a pas lieu.
  const m = l.objets.get("monde"), vrai = m.admin.noter, a = await Joueur.neuf("Tranquille");
  m.admin.noter = async () => { throw new Error("base arrêtée"); };
  const muet = console.error; console.error = () => {};
  assert.equal((await chef.act("admin_don", { id: a.id, coins: 10, iams: 0, item: "", vip: 0, raison: "x", order: ordre() })).ok, false);
  console.error = muet; m.admin.noter = vrai;
  assert.equal((await a.profil()).coins, 150);
});

test("règles seules : un habitant automatique ou un autre compte n'est jamais ADMIN", () => {
  const m = new Monde({ emit: () => {}, save: () => {}, proof: () => {}, report: () => {}, receipt: () => {}, admin: () => "0123456789abcdef" });
  m.connect("0123456789abcdee", create("0123456789abcdee"));
  assert.equal(m.roleOf("0123456789abcdee"), "normal");
  assert.equal(m.roleOf("0123456789ABCDEF"), "normal");
  assert.equal(m.isAdmin(undefined), false);
  assert.equal(new Monde({ emit: () => {}, save: () => {}, proof: () => {}, report: () => {}, receipt: () => {} }).isAdmin(""), false);
});

test("ADMIN : mêmes droits dans chaque ville, jamais pour les autres", async () => {
  if (chef.w.readyState !== 1) await chef.entrer();
  const a = await Joueur.neuf("Voyageur");
  for (const w of ["fr", "en", "es", "it", "ar", "ja"]) for (const b of ["plaza", "city"]) {
    const room = w === "fr" ? b : `${w}:${b}`;
    for (const j of [chef, a]) { souffler(j); const r = await j.act("travel", { room }); assert.ok(r.ok || r.error === "already_there", room + r.error); }
    const vu = seance(a).room; assert.equal(vu, room);
    const p = (await chef.act("hello")).data; assert.equal(p.profile.role, "admin", room);
    const gens = (await a.act("hello")).data.room.players; assert.equal(gens.find((x) => x.id === chef.id).role, "admin", room); assert.notEqual(gens.find((x) => x.id === a.id).role, "admin", room);
    await chef.oui("admin_joueur", { id: a.id }); await a.non("admin_joueur", { id: a.id }, "admin_only");
    await new Promise((r) => setTimeout(r, 200)); // le serveur ignore plus de 40 messages d'affilée
  }
  await a.partir();
});
