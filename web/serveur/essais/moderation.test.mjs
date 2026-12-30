// Modération : signaler, prévenir l'administrateur, bannir partout, contester, débannir. Sur un serveur local neuf.
import test, { before, after } from "node:test";
import assert from "node:assert/strict";
import { ADULTE } from "./outils.mjs";
import { demarrer } from "../../../Outils/web/local.mjs";
import { create } from "../src/profil.js";

const CLE = "cle-de-moderation-pour-essai-seulement";
let l, ip = 0, fondateur = "", chef;
before(async () => { l = await demarrer({ vars: { CLE_MODERATION: CLE }, admin: () => fondateur }); });
after(() => l.fermer());

const api = async (chemin, corps = {}, jeton = "") => {
  const r = await fetch(`${l.adresse}/api/${chemin}`, { method: "POST", body: JSON.stringify(corps), headers: { "cf-connecting-ip": "10.4.0." + ++ip, ...(jeton && { authorization: "Bearer " + jeton }) } });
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


let a, b, c;
const ban = (p = {}) => ({ id: a.id, heures: 2, raison: "Insultes répétées", source: "", preuve: 0, ...p });

test("signaler un message du tchat : le bon message, même si son auteur est parti", async () => {
  chef = await Joueur.neuf("Chefferie"); fondateur = chef.id;
  a = await Joueur.neuf("Bavarde"); b = await Joueur.neuf("Témoin"); c = await Joueur.neuf("Voisine");
  await a.oui("chat", { text: "Première phrase" });
  await a.oui("chat", { text: "Deuxième phrase" });
  const m = (await b.vu("chat", (d) => d.text === "Première phrase")).d;
  assert.ok(Number.isInteger(m.n));
  await b.non("report", { id: a.id, reason: "insultes", msg: "999999" }, "bad_request");
  await b.non("report", { id: c.id, reason: "insultes", msg: String(m.n) }, "bad_request");
  await a.partir();
  await b.oui("report", { id: a.id, reason: "insultes", msg: String(m.n) });
  const n = (await chef.vu("signalement")).d;
  assert.equal(n.nom, "Bavarde"); assert.equal(n.signalements, 1);
  assert.ok(![...b.evs, ...c.evs].some((x) => x.e === "signalement"), "personne d'autre n'est prévenu");
  const f = await chef.oui("admin_signalement", { id: n.id });
  assert.equal(f.motif, "Insultes ou harcèlement"); assert.equal(f.auteur, "Témoin"); assert.equal(f.lieu, "plaza");
  assert.deepEqual(f.contexte.filter((x) => x.vise).map((x) => x.texte), ["Première phrase"]);
  await chef.non("admin_signalement", { id: 9999 }, "gone");
  await a.entrer();
});

test("signaler dans YAMIN : profil, publication, message privé", async () => {
  await a.oui("yamin_nombre"); await b.oui("yamin_nombre");
  await b.oui("yamin_signaler", { genre: "profil", id: a.id, raison: "pseudo" });
  const x = await chef.vu("signalement", (d) => d.signalements === 2);
  const f = await chef.oui("admin_signalement", { id: x.d.id });
  assert.equal(f.genre, "profil"); assert.equal(f.motif, "Pseudo inapproprié"); assert.equal(f.total, 2); assert.equal(f.personnes, 1);
});

test("aucun signalement ne bannit tout seul, même répété par plusieurs personnes", async () => {
  const l = [];
  for (let i = 0; i < 5; i++) { const j = await Joueur.neuf("Temoin" + "abcde"[i]); l.push(j); await j.oui("report", { id: a.id, reason: "contenu" }); await j.oui("yamin_nombre"); await j.oui("yamin_signaler", { genre: "profil", id: a.id, raison: "contenu" }); }
  await jusqua(async () => (await base("SELECT count(*) AS n FROM signalements"))[0].n === 12, "douze signalements");
  assert.equal((await base("SELECT count(*) AS n FROM bannissements"))[0].n, 0);
  assert.ok((await a.act("hello")).ok);
  assert.equal((await chef.oui("admin_nombre")).signalements, 12);
  for (const j of l) await j.partir();
});

test("seul l'administrateur bannit, et jamais sans motif", async () => {
  for (const k of ["bannir", "debannir", "bannis", "nombre", "signalement", "historique"]) await b.non("admin_" + k, k === "bannir" ? ban() : {}, "admin_only");
  assert.equal((await base("SELECT count(*) AS n FROM bannissements"))[0].n, 0);
  assert.ok((await base("SELECT 1 FROM preuves WHERE compte = ? AND genre = 'usurpation'", b.id)).length);
  souffler(chef);
  await chef.non("admin_bannir", ban({ raison: "   " }), "admin_reason");
  await chef.non("admin_bannir", ban({ id: chef.id }), "admin_self");
  await chef.non("admin_bannir", ban({ heures: -1 }), "bad_request");
  await chef.non("admin_bannir", ban({ heures: 87601 }), "bad_request");
  await chef.non("admin_bannir", { id: a.id, heures: 1 }, "bad_request");
  souffler(chef);
  await chef.non("admin_bannir", ban({ id: "ffffffffffffffff" }), "gone");
  assert.ok((await a.act("hello")).ok);
});

test("bannir : dehors tout de suite, partout, et impossible de revenir", async () => {
  await a.oui("travel", { room: "ja:city" });
  const autre = await api("code", {}, a.jeton);
  souffler(chef);
  const id = (await base("SELECT id FROM signalements WHERE compte = ? ORDER BY id LIMIT 1", a.id))[0].id, t = Date.now() / 1000;
  await chef.oui("admin_bannir", ban({ source: "signalement", preuve: id }));
  const avis = (await a.vu("banni")).d;
  assert.equal(avis.raison, "Insultes répétées"); assert.ok(Math.abs(avis.fin - t - 7200) < 5);
  await jusqua(() => a.code === 4003, "fermeture");
  assert.ok(!l.objets.get("monde").regles.sessions.has(a.id));
  // Même appareil, puis un autre appareil relié au même compte.
  const tel = Object.assign(new Joueur(), { id: a.id, jeton: (await api("lier", { code: autre.code })).jeton });
  for (const j of [a, tel]) { j.evs = []; await j.entrer(); await jusqua(() => j.code === 4003, "refus"); assert.equal(j.evs[0].d.raison, "Insultes répétées"); assert.equal(j.evs[0].d.appel, ""); }
  assert.equal((await api("supprimer", { confirmer: "SUPPRIMER" }, a.jeton)).ok, false);
  const s = (await base("SELECT vu, suite FROM signalements WHERE id = ?", id))[0];
  assert.equal(s.vu, 1); assert.equal(s.suite, "banni");
  souffler(chef);
  assert.deepEqual((await chef.oui("admin_bannis")).bannis.map((x) => [x.compte, x.raison]), [[a.id, "Insultes répétées"]]);
});

test("un bannissement décidé pendant une connexion la refuse aussi", async () => {
  const m = l.objets.get("monde"), vrai = m.banni;
  m.banni = async () => null; // la lecture a eu lieu juste avant la décision
  try { a.evs = []; await a.entrer(); await jusqua(() => a.code === 4003, "refus"); assert.equal(a.evs[0].e, "banni"); } finally { m.banni = vrai; }
  assert.ok(!m.prises.has(a.id));
});

test("contester, refuser, puis débannir", async () => {
  assert.equal((await api("appel", { texte: "   " }, a.jeton)).ok, false);
  assert.ok((await api("appel", { texte: "Ce n'était pas moi" }, a.jeton)).ok);
  assert.equal((await chef.vu("recours")).d.recours, 1);
  a.evs = []; await a.entrer(); await jusqua(() => a.code === 4003, "refus");
  assert.equal(a.evs[0].d.appel, "attente");
  souffler(chef);
  const d = (await chef.oui("admin_dossiers")).appels[0];
  await chef.oui("admin_appel", { id: d.id, accepter: false, reponse: "Les messages sont clairs." });
  a.evs = []; await a.entrer(); await jusqua(() => a.code === 4003, "refus");
  assert.equal(a.evs[0].d.appel, "refus"); assert.equal(a.evs[0].d.reponse, "Les messages sont clairs.");
  await b.non("admin_debannir", { id: a.id, raison: "" }, "admin_only");
  await chef.oui("admin_debannir", { id: a.id, raison: "" });
  await chef.non("admin_debannir", { id: a.id, raison: "" }, "gone");
  await a.entrer();
  assert.equal((await a.profil()).name, "Bavarde");
});

test("durées : la fin libère seule, zéro dure toujours, une personne absente est bannie aussi", async () => {
  await a.partir(); souffler(chef);
  await chef.oui("admin_bannir", ban({ heures: 0 }));
  a.evs = []; await a.entrer(); await jusqua(() => a.code === 4003, "refus"); assert.equal(a.evs[0].d.fin, 0);
  await chef.oui("admin_debannir", { id: a.id, raison: "Fin" });
  await chef.oui("admin_bannir", ban({ heures: 1 }));
  await base("UPDATE bannissements SET fin = 1 WHERE compte = ?", a.id);
  l.objets.get("monde").bannis.get(a.id).fin = 1;
  await a.entrer(); assert.ok((await a.act("hello")).ok);
});

test("historiques : tout y est, du plus récent au plus ancien", async () => {
  souffler(chef);
  const s = (await chef.oui("admin_historique", { genre: "sanctions", avant: 0 })).lignes, r = (await chef.oui("admin_historique", { genre: "signalements", avant: 0 })).lignes;
  for (const x of ["bannissement", "débannissement", "recours refusé"]) assert.ok(s.some((y) => y.action === x), x);
  assert.ok(s.every((x, i) => !i || x.id < s[i - 1].id));
  assert.equal(r.length, 12); assert.ok(r.some((x) => x.suite === "banni" && x.vu) && r.every((x) => x.nom === "Bavarde"));
  await chef.oui("admin_vu", { id: r[0].id });
  assert.equal((await chef.oui("admin_historique", { genre: "signalements", avant: r[1].id + 1 })).lignes[0].id, r[1].id);
  assert.equal((await chef.oui("admin_signalement", { id: r[0].id })).suite, "sans suite");
  await chef.non("admin_historique", { genre: "x", avant: 0 }, "bad_request");
});
