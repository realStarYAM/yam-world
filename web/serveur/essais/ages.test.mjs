// Âge déclaré, restrictions et interactions à deux : calcul, droits et tentatives de contournement, sur un serveur local neuf.
import test, { before, after } from "node:test";
import assert from "node:assert/strict";
import { demarrer } from "../../../Outils/web/local.mjs";
import { create } from "../src/profil.js";
import { age, tranche } from "../src/ages.js";

let l, ip = 0, fondateur = "";
before(async () => { l = await demarrer({ admin: () => fondateur }); });
after(() => l.fermer());

const an = (n, jours = 0) => { const d = new Date(); return new Date(Date.UTC(d.getUTCFullYear() - n, d.getUTCMonth(), d.getUTCDate() + jours)).toISOString().slice(0, 10); };
const api = async (chemin, corps = {}, jeton = "", adresse = "10.7.0." + ++ip) => {
  const r = await fetch(`${l.adresse}/api/${chemin}`, { method: "POST", body: JSON.stringify(corps), headers: { "cf-connecting-ip": adresse, ...(jeton && { authorization: "Bearer " + jeton }) } });
  return { status: r.status, ...(await r.json()) };
};
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
async function jusqua(f, quoi) { for (let i = 0; i < 200; i++) { const v = await f(); if (v) return v; await attendre(10); } assert.fail("jamais vu : " + quoi); }
const base = (sql, ...a) => l.env.DB.prepare(sql).bind(...a).all().then((r) => r.results);
const jeu = () => l.objets.get("monde"), seance = (j) => jeu().regles.sessions.get(j.id);
class Joueur {
  evs = []; n = 0; rep = new Map(); code = 0;
  static async neuf(nom, ans = 30) {
    const j = Object.assign(new Joueur(), await api("compte", { pseudo: nom, genre: "autre", naissance: an(ans) }), { nom });
    assert.ok(j.ok, j.erreur);
    await j.entrer();
    await j.oui("create_profile", { name: nom, look: create("x").look });
    await j.oui("set_guided", { on: false });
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
  act(a, p = {}) { seance(this)?.limiter.b.clear(); return new Promise((r) => { this.rep.set(++this.n, r); this.w.send(JSON.stringify({ i: this.n, a, p })); }); }
  async oui(a, p) { const r = await this.act(a, p); assert.ok(r.ok, `${a} : ${r.error}`); return r.data; }
  async non(a, p, e) { assert.equal((await this.act(a, p)).error, e, a); }
  recu(e) { return this.evs.filter((x) => x.e === e); }
}
async function amis(a, b) { await a.oui("yamin_nombre"); await b.oui("yamin_nombre"); await a.oui("yamin_demander", { id: b.id }); await b.oui("yamin_repondre", { id: a.id, oui: true }); }
/** Place deux personnes côte à côte, sans marcher. */
function voisins(a, b) { const s = seance(a), o = seance(b); s.path = []; o.path = []; o.tile = [s.tile[0] + 1, s.tile[1]]; s.state = o.state = ""; }

test("âge : anniversaires, 29 février, dates impossibles", () => {
  const t = (s) => Date.parse(s + "T12:00:00Z") / 1000;
  assert.equal(tranche("2010-12-29", t("2026-12-28")), "enfant");
  assert.equal(tranche("2010-12-29", t("2026-12-29")), "ado");
  assert.equal(tranche("2008-12-30", t("2026-12-29")), "ado");
  assert.equal(tranche("2008-12-29", t("2026-12-29")), "adulte");
  assert.equal(tranche("2016-12-30", t("2026-12-29")), "petit");
  assert.equal(tranche("2016-12-29", t("2026-12-29")), "enfant");
  assert.equal(age("2008-02-29", t("2026-02-28")), 17);
  assert.equal(age("2008-02-29", t("2026-03-01")), 18);
  for (const x of ["2009-02-29", "2027-01-01", "1899-12-31", "2000-13-01", "2000-00-10", "2000-1-1", "", null, 5, "2000-01-01 ", "abcd-ef-gh"]) assert.equal(tranche(x, t("2026-12-29")), "", String(x));
});

test("inscription : champs demandés, moins de 10 ans refusé, second essai refusé aussi", async () => {
  const bon = { pseudo: "Zoé Lune", genre: "fille", naissance: an(20) }, avant = (await base("SELECT count(*) AS n FROM comptes"))[0].n;
  for (const [k, v] of [["pseudo", "a"], ["pseudo", "admin"], ["pseudo", 5], ["genre", "x"], ["genre", undefined], ["naissance", "2010-02-31"], ["naissance", undefined], ["naissance", an(-1)]]) {
    const r = await api("compte", { ...bon, [k]: v });
    assert.ok(!r.ok && r.erreur && !r.jeton, k + " " + v);
  }
  const chez = "10.8.0.1", r = await api("compte", { ...bon, naissance: an(9) }, "", chez);
  assert.equal(r.status, 403);
  assert.ok(r.age);
  assert.equal((await api("compte", bon, "", chez)).status, 403, "changer la date juste après");
  assert.equal((await api("compte", { ...bon, naissance: an(10, 1) })).status, 403, "dix ans demain");
  assert.equal((await base("SELECT count(*) AS n FROM comptes"))[0].n, avant, "aucun compte créé");
  assert.equal((await base("SELECT count(*) AS n FROM ages"))[0].n, avant, "aucune date gardée");
  assert.ok((await api("compte", { ...bon, naissance: an(10) })).ok, "dix ans aujourd'hui");
});

test("10 à 15 ans : aucun texte, ni envoyé, ni reçu, par aucun chemin", async () => {
  const e = await Joueur.neuf("Lina", 12), a = await Joueur.neuf("Marc", 40);
  await e.non("chat", { text: "bonjour" }, "age_chat");
  await e.non("quick", { index: 0 }, "age_chat");
  await a.oui("chat", { text: "bonjour" });
  await a.oui("quick", { index: 0 });
  await amis(e, a);
  await e.non("yamin_ecrire", { id: a.id, texte: "salut" }, "age_chat");
  await a.non("yamin_ecrire", { id: e.id, texte: "salut" }, "yamin_age");
  await e.non("yamin_conversations", {}, "age_chat");
  await e.non("yamin_messages", { id: a.id, avant: 0 }, "age_chat");
  await e.non("yamin_publier", { texte: "coucou", photo: "", partage: 0, visible: "tous" }, "age_chat");
  await e.non("yamin_regler", { bio: "écris-moi", banniere: 0, statut: "en_ligne", trouvable: true, demandes: true, rejoindre: true, profil: "tous" }, "age_chat");
  await e.non("home_name", { name: "Viens parler", kind: "maison" }, "guided");
  const p = await a.oui("yamin_publier", { texte: "Une belle journée", photo: "", partage: 0, visible: "tous" });
  await e.non("yamin_commenter", { id: p.id, texte: "oui" }, "age_chat");
  await l.env.DB.prepare("INSERT INTO yamin_publications (compte, texte, visible, t) VALUES (?, '', 'tous', 1)").bind(e.id).run();
  const n = (await base("SELECT id FROM yamin_publications WHERE compte = ?", e.id))[0].id;
  await a.non("yamin_commenter", { id: n, texte: "bonjour" }, "yamin_age");
  assert.equal(e.recu("chat").length, 0, "tchat reçu");
  assert.equal(e.recu("yamin").filter((x) => x.d.genre === "message").length, 0, "message reçu");
});

test("l'âge ne se choisit pas : ni profil, ni action, ni importation, ni seconde déclaration", async () => {
  const e = await Joueur.neuf("Noé", 14);
  for (const x of [{ look: create("x").look, age: "adulte" }]) await e.non("set_look", x, "bad_request");
  await e.non("age", { naissance: an(30) }, "bad_request");
  await e.non("set_age", { naissance: an(30) }, "bad_request");
  await e.non("chat", { text: "bonjour", age: "adulte" }, "bad_request");
  assert.equal((await api("age", { genre: "autre", naissance: an(30) }, e.jeton)).status, 409);
  await e.non("admin_age", { id: e.id, naissance: an(30), raison: "x" }, "admin_only");
  assert.equal((await e.oui("hello")).profile.age, "enfant");
  const c = await api("compte", { pseudo: "Import", genre: "autre", naissance: an(13) });
  assert.ok((await api("importer", { profil: { ...create("x"), name: "Import", age: "adulte", naissance: an(40) } }, c.jeton)).ok);
  const j = await Object.assign(new Joueur(), c).entrer();
  assert.equal((await j.oui("hello")).profile.age, "enfant");
  await j.non("chat", { text: "bonjour" }, "age_chat");
});

test("l'âge exact et le genre ne sortent jamais vers les autres", async () => {
  const e = await Joueur.neuf("Discret", 13), a = await Joueur.neuf("Curieux", 33);
  await e.oui("yamin_nombre");
  await a.oui("travel", { room: "cafe" });
  const vus = JSON.stringify([(await a.oui("travel", { room: "plaza" })).room, await a.oui("yamin_profil", { id: e.id }), await a.oui("yamin_chercher", { nom: "Discret" }), a.evs.filter((x) => x.e !== "profile")]);
  assert.ok(vus.includes(e.id));
  assert.ok(!vus.includes(an(13)) && !/"(age|naissance)"/.test(vus) && !vus.includes("enfant"));
  assert.ok(!JSON.stringify(await base("SELECT * FROM profils")).includes(an(13)));
  assert.equal((await api("donnees", {}, e.jeton)).age.naissance, an(13), "mais la personne peut relire la sienne");
});

test("16 et 17 ans : tchat modéré, messages entre eux, jamais avec un adulte", async () => {
  const x = await Joueur.neuf("Ines", 16), y = await Joueur.neuf("Theo", 17), a = await Joueur.neuf("Paul", 45);
  await x.oui("chat", { text: "bonjour" });
  await x.non("chat", { text: "connard" }, "chat_refused");
  await amis(x, y); await amis(x, a);
  await x.oui("yamin_ecrire", { id: y.id, texte: "on joue ?" });
  await x.non("yamin_ecrire", { id: a.id, texte: "bonjour" }, "yamin_age");
  await a.non("yamin_ecrire", { id: x.id, texte: "bonjour" }, "yamin_age");
  await a.non("yamin_messages", { id: x.id, avant: 0 }, "yamin_age");
  assert.deepEqual((await x.oui("yamin_conversations")).conversations.map((c) => c.id), [y.id]);
  await x.non("yamin_lier", { id: a.id, genre: "couple" }, "link_adult");
  await a.non("yamin_lier", { id: x.id, genre: "couple" }, "duo_closed");
});

test("interactions tendres : deux adultes, deux accords, invisibles pour les mineurs", async () => {
  const a = await Joueur.neuf("Alba", 25), b = await Joueur.neuf("Bruno", 28), e = await Joueur.neuf("Petit", 11), x = await Joueur.neuf("Ado", 17), v = await Joueur.neuf("Voisin", 50);
  for (const kind of ["bisou", "embrasser", "amour"]) {
    for (const j of [e, x]) { await a.non("duo", { id: j.id, kind }, "duo_closed"); await j.non("duo", { id: a.id, kind }, "duo_adult"); }
    await a.oui("duo", { id: b.id, kind });
    await jusqua(() => b.recu("duo_ask").some((q) => q.d.kind === kind), "invitation");
    voisins(a, b);
    await a.oui("duo", { id: b.id, kind });
    assert.ok(!v.recu("duo").some((q) => q.d.kind === kind), "rien sans l'accord de l'autre");
    await b.oui("duo", { id: a.id, kind: "danse" });
    assert.ok(!v.recu("duo").some((q) => q.d.kind === kind), "accepter autre chose ne suffit pas");
    seance(b).hand = "";
    await b.oui("duo", { id: a.id, kind });
    await jusqua(() => v.recu("duo").some((q) => q.d.kind === kind), "geste diffusé");
  }
  for (const j of [e, x]) { await j.act("hello"); assert.equal(j.recu("duo").length + j.recu("duo_ask").length, 0, "rien n'est montré à " + j.nom); }
  await a.non("duo", { id: b.id, kind: "constructor" }, "bad_request");
});

test("câlin et danse : entre mineurs ou entre adultes ; danse et main pour tous", async () => {
  const a = await Joueur.neuf("Ana", 35), e = await Joueur.neuf("Eli", 12), x = await Joueur.neuf("Xim", 16);
  await a.non("duo", { id: e.id, kind: "calin" }, "duo_closed");
  await e.non("duo", { id: a.id, kind: "calin" }, "duo_closed");
  for (const kind of ["calin", "danse", "main"]) {
    voisins(e, x);
    await e.oui("duo", { id: x.id, kind });
    await x.oui("duo", { id: e.id, kind });
    await jusqua(() => a.recu(kind === "main" ? "shake" : "duo").some((q) => kind === "main" || q.d.kind === kind), kind);
  }
  await a.oui("duo", { id: e.id, kind: "danse" });
});

test("refuser, se fermer aux invitations, bloquer", async () => {
  const a = await Joueur.neuf("Aude", 30), b = await Joueur.neuf("Blaise", 30);
  await a.oui("duo", { id: b.id, kind: "bisou" });
  await b.oui("duo_no", { id: a.id });
  await jusqua(() => a.recu("duo_no").length, "refus reçu");
  for (const kind of ["bisou", "calin", "main"]) await a.non("duo", { id: b.id, kind }, "duo_closed");
  await a.non("shake", { id: b.id }, "duo_closed");
  seance(b).refus.clear();
  await b.oui("set_duos", { mode: 1 });
  await a.non("duo", { id: b.id, kind: "amour" }, "duo_closed");
  await b.non("duo", { id: a.id, kind: "amour" }, "duo_off");
  await a.oui("duo", { id: b.id, kind: "calin" });
  await b.oui("set_duos", { mode: 0 });
  await a.non("duo", { id: b.id, kind: "calin" }, "duo_closed");
  await a.non("shake", { id: b.id }, "duo_closed");
  for (const mode of [3, -1]) await b.non("set_duos", { mode }, "bad_request");
  await b.oui("set_duos", { mode: 2 });
  await b.oui("block", { id: a.id });
  await a.non("duo", { id: b.id, kind: "calin" }, "bad_request");
});

test("couple virtuel : ouvert à deux adultes, caché aux mineurs", async () => {
  const a = await Joueur.neuf("Romy", 30), b = await Joueur.neuf("Sami", 31), e = await Joueur.neuf("Tina", 13);
  await amis(a, b);
  await a.oui("yamin_lier", { id: b.id, genre: "couple" });
  await b.oui("yamin_lien_repondre", { id: a.id, oui: true });
  await e.oui("yamin_nombre");
  await l.env.DB.prepare("UPDATE yamin SET liens = 'tous', profil = 'tous' WHERE compte = ?").bind(a.id).run();
  assert.equal((await b.oui("yamin_profil", { id: a.id })).liens.length, 1);
  assert.equal((await e.oui("yamin_profil", { id: a.id })).liens.length, 0);
});

test("compte d'avant : tout est fermé jusqu'à la déclaration ; moins de 10 ans, le compte se ferme", async () => {
  const j = await Joueur.neuf("Ancien", 30), k = await Joueur.neuf("Junior", 30);
  for (const x of [j, k]) { await base("DELETE FROM ages WHERE compte = ?", x.id); x.w.close(); await jusqua(() => !jeu().prises.has(x.id), "départ"); await x.entrer(); }
  assert.equal((await j.oui("hello")).profile.age, "");
  await j.non("chat", { text: "bonjour" }, "age_ask");
  assert.ok(!(await api("age", { genre: "autre", naissance: "2010-02-31" }, j.jeton)).ok);
  assert.equal((await api("age", { genre: "autre", naissance: an(18) }, j.jeton)).age, "adulte");
  await j.oui("chat", { text: "bonjour" });
  assert.equal((await api("age", { genre: "autre", naissance: an(8) }, k.jeton)).status, 403);
  await jusqua(() => k.code === 4005, "liaison fermée");
  assert.deepEqual((await base("SELECT naissance, genre, refus FROM ages WHERE compte = ?", k.id)).map((x) => ({ ...x })), [{ naissance: "", genre: "", refus: 1 }]);
  await k.entrer();
  await jusqua(() => k.code === 4005, "retour refusé");
  assert.equal((await api("age", { genre: "autre", naissance: an(30) }, k.jeton)).status, 409);
  assert.equal((await api("code", {}, k.jeton)).status, 403);
  assert.ok((await api("supprimer", { confirmer: "SUPPRIMER" }, k.jeton)).ok);
  assert.equal((await base("SELECT * FROM ages WHERE compte = ?", k.id)).length, 0);
});

test("YAM Administration corrige un âge : effet immédiat, journal sans date", async () => {
  const chef = await Joueur.neuf("Chef", 40), j = await Joueur.neuf("Menteur", 30), b = await Joueur.neuf("Amie", 30);
  fondateur = chef.id;
  await amis(j, b);
  await j.oui("yamin_lier", { id: b.id, genre: "couple" });
  await b.oui("yamin_lien_repondre", { id: j.id, oui: true });
  await chef.non("admin_age", { id: j.id, naissance: an(12), raison: " " }, "admin_reason");
  assert.equal((await chef.oui("admin_age", { id: j.id, naissance: an(12), raison: "Âge faux" })).age, "enfant");
  await j.non("chat", { text: "bonjour" }, "age_chat");
  assert.equal((await b.oui("yamin_liens")).liens.length, 0, "lien de couple retiré");
  assert.equal((await chef.oui("admin_joueur", { id: j.id })).joueur.age, "enfant");
  assert.ok(!JSON.stringify(await base("SELECT * FROM journal_admin")).includes(an(12)));
  await chef.non("admin_age", { id: chef.id, naissance: an(5), raison: "x" }, "admin_self");
  await chef.oui("admin_age", { id: j.id, naissance: an(5), raison: "Trop jeune" });
  await jusqua(() => j.code === 4005, "fermé");
  await chef.oui("admin_age", { id: j.id, naissance: an(20), raison: "Erreur" });
  await j.entrer();
  await j.oui("hello");
  await j.oui("chat", { text: "bonjour" });
  fondateur = "";
});
