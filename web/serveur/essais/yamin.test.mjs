// YAMIN : amis, fil, confidentialité, messages, photos et modération, sur un serveur local neuf.
import test, { before, after } from "node:test";
import assert from "node:assert/strict";
import { ADULTE } from "./outils.mjs";
import { demarrer } from "../../../Outils/web/local.mjs";
import { create } from "../src/profil.js";
import { lire } from "../src/jpeg.js";

const CLE = "cle-de-moderation-pour-essai-seulement";
let l, ip = 0;
before(async () => { l = await demarrer({ vars: { CLE_MODERATION: CLE } }); });
after(() => l.fermer());
const api = async (chemin, corps = {}, jeton = "") => (await fetch(`${l.adresse}/api/${chemin}`, { method: "POST", body: JSON.stringify(corps), headers: { "cf-connecting-ip": "10.1.0." + ++ip, ...(jeton && { authorization: "Bearer " + jeton }) } })).json();
const attendre = (ms) => new Promise((r) => setTimeout(r, ms));
async function jusqua(f, quoi) { for (let i = 0; i < 200; i++) { const v = await f(); if (v) return v; await attendre(10); } assert.fail("jamais vu : " + quoi); }

class J {
  evs = []; n = 0; rep = new Map();
  static async neuf(nom, libre = true) {
    const j = Object.assign(new J(), await api("compte", ADULTE));
    await j.entrer();
    j.nom = nom;
    assert.ok((await j.act("create_profile", { name: nom, look: create("x").look })).ok);
    if (libre) await j.act("set_guided", { on: false });
    await j.y("nombre");
    return j;
  }
  async entrer() {
    const w = (this.w = new WebSocket(l.adresse.replace("http", "ws") + "/api/lien", ["yam1", this.jeton]));
    w.onmessage = (m) => { const d = JSON.parse(m.data); if (d.i) { this.rep.get(d.i)(d.r); this.rep.delete(d.i); } else this.evs.push(d); };
    await new Promise((r, x) => { w.onopen = r; w.onerror = x; });
    if (this.nom) await this.act("hello");
  }
  act(a, p = {}) { return new Promise((r) => { this.rep.set(++this.n, r); this.w.send(JSON.stringify({ i: this.n, a, p })); }); }
  y(a, p = {}) { const s = l.objets.get("monde").regles.sessions.get(this.id); s?.limiter.b.clear(); return this.act("yamin_" + a, p); }
  async fait(a, p) { const r = await this.y(a, p); assert.ok(r.ok, `${a} : ${r.error}`); return r.data; }
  async non(a, p, e) { const r = await this.y(a, p); assert.equal(r.error, e, a); }
  async partir() { this.w.close(); await jusqua(() => !l.objets.get("monde").prises.has(this.id), "départ"); }
}
async function amis(a, b) { await a.fait("demander", { id: b.id }); await b.fait("repondre", { id: a.id, oui: true }); }
const base = (sql, ...a) => l.env.DB.prepare(sql).bind(...a).all().then((r) => r.results);

/** Image de la forme exacte d'une capture. `plus` ajoute un segment avant les tables. */
function capture(large = 1280, haut = 720, graine = 1, plus = []) {
  const seg = (m, d) => [0xff, m, (d.length + 2) >> 8, (d.length + 2) & 255, ...d];
  return new Uint8Array([0xff, 0xd8, ...seg(0xe0, [0x4a, 0x46, 0x49, 0x46, 0, 1, 1, 0, 0, 1, 0, 1, 0, 0]), ...plus, ...seg(0xdb, Array(65).fill(1)), ...seg(0xc0, [8, haut >> 8, haut & 255, large >> 8, large & 255, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1]), ...seg(0xc4, Array(29).fill(0)), ...seg(0xda, [3, 1, 0, 2, 0x11, 3, 0x11, 0, 63, 0]), ...Array.from({ length: 900 }, (_, i) => (i * 31 + graine) % 255), 0xff, 0xd9]);
}
async function deposer(j, octets, billet) {
  const r = await fetch(l.adresse + "/api/photo", { method: "POST", body: octets, headers: { authorization: "Bearer " + j.jeton, "x-yam-billet": billet ?? (await j.fait("billet")).billet, "cf-connecting-ip": "10.2.0." + ++ip } });
  return { status: r.status, ...(await r.json()) };
}
const voir = async (jeton, id) => (await fetch(`${l.adresse}/api/photo/${id}`, { headers: { authorization: "Bearer " + jeton, "cf-connecting-ip": "10.3.0.1" } })).status;

test("contrôle des images : seule la forme d'une capture passe", () => {
  assert.deepEqual(lire(capture()), { large: 1280, haut: 720 });
  assert.equal(lire(capture(1280, 720, 1, [0xff, 0xe1, 0, 10, 0x45, 0x78, 0x69, 0x66, 0, 0, 1, 2])), null); // EXIF d'un téléphone
  assert.equal(lire(capture(1280, 720, 1, [0xff, 0xfe, 0, 6, 1, 2, 3, 4])), null); // commentaire
  assert.equal(lire(capture(4000, 3000)), null);
  assert.equal(lire(new Uint8Array([...capture(), 1, 2, 3])), null); // données cachées à la fin
  const png = capture(); png[0] = 0x89; assert.equal(lire(png), null);
  for (let i = 0; i < 3000; i++) { const x = capture(); x[Math.floor(Math.random() * x.length)] = Math.floor(Math.random() * 256); lire(x.subarray(0, Math.floor(Math.random() * x.length))); }
});

test("amis : demande, accord, meilleur ami, statut et retrait", async () => {
  const a = await J.neuf("Amandine"), b = await J.neuf("Éloi");
  assert.equal((await a.fait("chercher", { nom: "eloi" })).gens[0].id, b.id);
  await a.non("chercher", { nom: "el" }, "yamin_court");
  await a.fait("demander", { id: b.id });
  assert.equal((await b.fait("nombre")).demandes, 1);
  await jusqua(() => b.evs.find((e) => e.e === "yamin" && e.d.genre === "demande"), "avis de demande");
  await b.non("repondre", { id: "inconnu", oui: true }, "gone");
  await b.fait("repondre", { id: a.id, oui: true });
  await a.fait("proche", { id: b.id, oui: true });
  let f = (await a.fait("amis")).amis[0];
  assert.deepEqual([f.nom, f.proche, f.presence], ["Éloi", true, "en_ligne"]);
  assert.equal((await b.fait("amis")).amis[0].proche, false); // reste privé
  await b.fait("regler", { bio: "", banniere: 0, statut: "invisible", trouvable: false, demandes: true, rejoindre: true, profil: "tous" });
  f = (await a.fait("amis")).amis[0];
  assert.deepEqual([f.presence, f.rejoindre], ["hors_ligne", false]);
  await a.non("rejoindre", { id: b.id }, "yamin_occupe");
  assert.equal((await a.fait("chercher", { nom: "eloi" })).gens.length, 0);
  await a.fait("retirer", { id: b.id });
  assert.equal((await b.fait("amis")).amis.length, 0);
});

test("rejoindre un ami, jamais un inconnu", async () => {
  const a = await J.neuf("Rejoint"), b = await J.neuf("Suiveur");
  await a.act("travel", { room: "garden" });
  await b.non("rejoindre", { id: a.id }, "yamin_occupe");
  await amis(a, b);
  assert.equal((await b.fait("rejoindre", { id: a.id })).lieu, "garden");
  assert.ok((await b.act("travel", { room: "garden" })).ok);
  await a.act("travel", { room: "home" });
  const { lieu } = await b.fait("rejoindre", { id: a.id });
  assert.ok((await b.act("travel", { room: lieu })).ok);
});

test("fil : texte contrôlé, réactions, commentaires, partage et effacement", async () => {
  const a = await J.neuf("Autrice"), b = await J.neuf("Lecteur");
  await a.non("publier", { texte: "", photo: "", partage: 0, visible: "tous" }, "bad_request");
  await a.non("publier", { texte: "mon numero 06 12 34 56 78", photo: "", partage: 0, visible: "tous" }, "chat_pii");
  await a.non("publier", { texte: "salope", photo: "", partage: 0, visible: "tous" }, "chat_refused");
  const { id } = await a.fait("publier", { texte: "Ma nouvelle terrasse est prête !", photo: "", partage: 0, visible: "tous" });
  await a.non("publier", { texte: "Ma nouvelle terrasse est prête !", photo: "", partage: 0, visible: "tous" }, "yamin_repete");
  await b.fait("reagir", { id, genre: "bravo" });
  await b.fait("reagir", { id, genre: "coeur" });
  await b.non("reagir", { id, genre: "autre" }, "bad_request");
  await b.fait("commenter", { id, texte: "Très jolie !" });
  let p = (await b.fait("fil", { genre: "tous", avant: 0 })).publications.find((x) => x.id === id);
  assert.deepEqual([p.auteur.nom, p.reactions, p.mienne, p.commentaires, p.moi], ["Autrice", { coeur: 1 }, "coeur", 1, false]);
  const part = await b.fait("publier", { texte: "", photo: "", partage: id, visible: "tous" });
  p = (await a.fait("fil", { genre: b.id, avant: 0 })).publications[0];
  assert.deepEqual([p.id, p.origine.id], [part.id, id]);
  assert.deepEqual((await a.fait("avis")).avis.map((x) => x.genre).sort(), ["commentaire", "partage", "reaction"]);
  await a.fait("publier", { texte: "", photo: "", partage: id, visible: "tous" });
  assert.equal((await a.fait("avis")).avis.length, 3, "personne ne se prévient soi-même");
  assert.equal((await a.fait("nombre")).avis, 0);
  await b.non("effacer", { genre: "publication", id }, "gone");
  await a.fait("effacer", { genre: "publication", id });
  assert.equal((await a.fait("fil", { genre: b.id, avant: 0 })).publications[0].origine.id, 0);
  assert.equal((await base("SELECT count(*) AS n FROM yamin_commentaires WHERE publication = ?", id))[0].n, 0);
});

test("confidentialité : une publication entre amis ne sort pas de leur cercle", async () => {
  const a = await J.neuf("Discrete"), b = await J.neuf("Amie"), c = await J.neuf("Inconnu");
  await amis(a, b);
  const { id } = await a.fait("publier", { texte: "Seulement pour vous", photo: "", partage: 0, visible: "amis" });
  assert.ok((await b.fait("fil", { genre: "amis", avant: 0 })).publications.some((x) => x.id === id));
  assert.ok(!(await c.fait("fil", { genre: a.id, avant: 0 })).publications.length);
  await c.non("commentaires", { id }, "gone");
  await c.non("commenter", { id, texte: "coucou" }, "gone");
  await c.non("reagir", { id, genre: "rire" }, "gone");
  await b.non("publier", { texte: "", photo: "", partage: id, visible: "tous" }, "yamin_prive");
  await a.fait("publier", { texte: "Pour tout le monde", photo: "", partage: 0, visible: "tous" });
  assert.equal((await c.fait("fil", { genre: a.id, avant: 0 })).publications.length, 1);
  await a.fait("regler", { bio: "Ma bio", banniere: 3, statut: "occupe", trouvable: true, demandes: false, rejoindre: true, profil: "amis" });
  assert.equal((await c.fait("fil", { genre: a.id, avant: 0 })).publications.length, 0);
  const f = await c.fait("profil", { id: a.id });
  assert.deepEqual([f.ouvert, f.bio, f.amis], [false, "", 0]);
  assert.equal((await b.fait("profil", { id: a.id })).bio, "Ma bio");
  await c.non("demander", { id: a.id }, "yamin_ferme");
});

test("messages privés : entre amis, chat guidé respecté", async () => {
  const a = await J.neuf("Plume"), b = await J.neuf("Encre"), g = await J.neuf("Guidee", false);
  await a.non("ecrire", { id: b.id, texte: "Salut" }, "yamin_amis_seuls");
  await amis(a, b); await amis(a, g);
  await a.fait("ecrire", { id: b.id, texte: "On se voit au café ?" });
  await jusqua(() => b.evs.find((e) => e.d?.genre === "message" && e.d.texte === "On se voit au café ?"), "message reçu");
  assert.equal((await b.fait("nombre")).messages, 1);
  assert.equal((await b.fait("conversations")).conversations[0].nouveaux, 1);
  assert.equal((await b.fait("messages", { id: a.id, avant: 0 })).messages.length, 1);
  assert.equal((await b.fait("nombre")).messages, 0);
  await a.non("ecrire", { id: g.id, texte: "texte libre" }, "yamin_guide");
  await a.fait("ecrire", { id: g.id, texte: "Bien joué !" });
  await g.non("ecrire", { id: a.id, texte: "texte libre" }, "guided");
  await g.fait("ecrire", { id: a.id, texte: "Merci beaucoup !" });
  await b.partir();
  await a.fait("ecrire", { id: b.id, texte: "Pour ton retour" }); // reçu plus tard
  await b.entrer();
  assert.equal((await b.fait("nombre")).messages, 1);
});

test("blocage : plus rien ne passe, dans aucun sens", async () => {
  const a = await J.neuf("Tranquille"), b = await J.neuf("Insistant");
  await amis(a, b);
  const { id } = await a.fait("publier", { texte: "Bonjour à toutes et tous", photo: "", partage: 0, visible: "tous" });
  await b.partir();
  await a.fait("bloquer", { id: b.id });
  await b.entrer();
  await jusqua(async () => (await base("SELECT 1 FROM yamin_amis WHERE compte = ?", a.id)).length === 0, "amitié rompue");
  await b.non("profil", { id: a.id }, "yamin_absent");
  await b.non("demander", { id: a.id }, "yamin_absent");
  await b.non("commentaires", { id }, "gone");
  await b.non("ecrire", { id: a.id, texte: "Réponds" }, "yamin_amis_seuls");
  assert.equal((await b.fait("chercher", { nom: "tranquille" })).gens.length, 0);
  assert.ok((await a.act("unblock", { id: b.id })).ok);
  await jusqua(async () => (await b.y("profil", { id: a.id })).ok, "déblocage");
});

test("photos : billet du jeu, image contrôlée, droits et albums", async () => {
  const a = await J.neuf("Photographe"), b = await J.neuf("Curieuse");
  assert.equal((await deposer(a, capture(), "faux")).status, 403);
  const { billet } = await b.fait("billet");
  assert.equal((await deposer(a, capture(), billet)).status, 403); // billet d'une autre personne
  assert.equal((await deposer(a, capture(1280, 720, 1, [0xff, 0xe1, 0, 10, 0x45, 0x78, 0x69, 0x66, 0, 0, 1, 2]))).status, 415);
  const meme = (await a.fait("billet")).billet, r = await deposer(a, capture(), meme);
  assert.equal(r.status, 200, r.erreur);
  assert.equal((await deposer(a, capture(1280, 720, 5), meme)).status, 403); // un billet sert une fois
  assert.equal((await deposer(a, capture())).status, 409);
  assert.deepEqual([await voir(a.jeton, r.photo), await voir(b.jeton, r.photo), await voir("", r.photo), await voir(CLE, r.photo)], [200, 404, 404, 200]);
  await b.non("publier", { texte: "", photo: r.photo, partage: 0, visible: "tous" }, "bad_request"); // photo d'une autre personne
  const { id } = await a.fait("publier", { texte: "", photo: r.photo, partage: 0, visible: "tous" });
  assert.equal(await voir(b.jeton, r.photo), 200);
  const p = (await b.fait("fil", { genre: a.id, avant: 0 })).publications[0];
  assert.deepEqual([p.large, p.haut, p.lieu], [1280, 720, "Place de l'Igname"]);
  await a.fait("ranger", { id: r.photo, album: "Vacances" });
  const al = (await a.fait("album")).photos[0];
  assert.equal(al.album, "Vacances");
  assert.ok(al.gens.includes("Photographe"));
  await a.fait("jeter", { id: r.photo });
  assert.equal(await voir(a.jeton, r.photo), 404);
  await b.non("commentaires", { id }, "gone");
  l.env.PHOTOS.sql.databaseSize = 900 * 1024 * 1024;
  assert.equal((await deposer(a, capture(800, 600, 9))).status, 507);
  l.env.PHOTOS.sql.databaseSize = 0;
});

test("signalement : preuve gardée, masquage à trois, décision humaine", async () => {
  const a = await J.neuf("Signalee"), t = [];
  for (const n of ["Temoin un", "Temoin deux", "Temoin trois"]) t.push(await J.neuf(n));
  const { id } = await a.fait("publier", { texte: "Contenu discutable", photo: "", partage: 0, visible: "tous" });
  const raison = "insultes" , raisons = Object.keys((await import("../src/catalogue.js")).D.REPORT_REASONS);
  const vraie = raisons.includes(raison) ? raison : raisons[0];
  await a.non("signaler", { genre: "publication", id: "" + id, raison: vraie }, "bad_request");
  await t[0].fait("signaler", { genre: "publication", id: "" + id, raison: vraie });
  await t[0].fait("signaler", { genre: "publication", id: "" + id, raison: vraie });
  assert.equal((await base("SELECT count(*) AS n FROM signalements WHERE compte = ?", a.id))[0].n, 1);
  await t[1].fait("signaler", { genre: "publication", id: "" + id, raison: vraie });
  assert.equal((await t[2].fait("fil", { genre: a.id, avant: 0 })).publications.length, 1);
  await t[2].fait("signaler", { genre: "publication", id: "" + id, raison: vraie });
  assert.equal((await t[2].fait("fil", { genre: a.id, avant: 0 })).publications.length, 0);
  assert.ok(JSON.parse((await base("SELECT detail FROM signalements WHERE compte = ?", a.id))[0].detail).texte === "Contenu discutable");
  assert.equal((await base("SELECT count(*) AS n FROM bannissements"))[0].n, 0); // jamais de sanction automatique
  assert.ok((await api("moderation/contenu", { genre: "publication", id, masquer: false }, CLE)).ok);
  assert.equal((await t[2].fait("fil", { genre: a.id, avant: 0 })).publications.length, 1);
  assert.equal((await api("moderation/annonce", { texte: "Bienvenue sur YAMIN" }, a.jeton)).ok, false);
  assert.ok((await api("moderation/annonce", { texte: "Bienvenue sur YAMIN" }, CLE)).ok);
  assert.deepEqual((await a.fait("fil", { genre: "officiel", avant: 0 })).publications.map((p) => [p.auteur.nom, p.officiel]), [["YAM World", true]]);
  const piece = (await base("SELECT id FROM signalements WHERE compte = ?", a.id))[0].id;
  assert.ok((await api("moderation/bannir", { compte: a.id, raison: "Essai", jours: 0, genre: "signalement", preuve: piece }, CLE)).ok);
  assert.equal((await t[2].fait("fil", { genre: a.id, avant: 0 })).publications.length, 0); // et ses publications disparaissent
  assert.ok((await api("appel", { texte: "Je conteste" }, a.jeton)).ok);
});

test("demandes déformées, copie de ses données et suppression complète", async () => {
  const a = await J.neuf("Partante"), b = await J.neuf("Restante");
  for (const [x, p] of [["fil", {}], ["fil", { genre: "tous", avant: -1 }], ["publier", { texte: 3, photo: "", partage: 0, visible: "tous" }], ["constructor", {}], ["execute", {}], ["profil", { id: "x".repeat(2000) }], ["__proto__", {}]]) await a.non(x, p, "bad_request");
  await amis(a, b);
  await a.fait("publier", { texte: "Au revoir", photo: "", partage: 0, visible: "tous" });
  await a.fait("ecrire", { id: b.id, texte: "À bientôt !" });
  const r = await deposer(a, capture(900, 600, 3));
  const copie = await api("donnees", {}, a.jeton);
  assert.deepEqual([copie.yamin.publications.length, copie.yamin.messages.length, copie.yamin.photos.length], [1, 1, 1]);
  assert.ok((await api("supprimer", { confirmer: "SUPPRIMER" }, a.jeton)).ok);
  for (const { name } of await base("SELECT name FROM sqlite_master WHERE type = 'table' AND name LIKE 'yamin%'")) assert.ok(!JSON.stringify(await base(`SELECT * FROM ${name}`)).includes(a.id), name);
  assert.equal(await voir(CLE, r.photo), 404);
});
