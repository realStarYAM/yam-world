// VRoid Hub contre un faux serveur strict : connexion, jetons, licences, isolement des comptes. Aucun accès à pixiv.
import test, { before, after } from "node:test";
import assert from "node:assert/strict";
import { ADULTE } from "./outils.mjs";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { demarrer } from "../../../Outils/web/local.mjs";
import { fauxhub, CLIENT, SECRET } from "../../../Outils/web/fauxhub.mjs";
import { fiche, interdit } from "../src/vroid.js";

let l, h, ip = 0;
before(async () => { h = await fauxhub(); l = await demarrer({ vars: { VROID_HUB: h.adresse, VROID_CLIENT_ID: CLIENT, VROID_CLIENT_SECRET: SECRET, VROID_OUVERT: "oui" } }); });
after(() => { l.fermer(); h.fermer(); });
const api = async (chemin, corps = {}, jeton = "") => {
  const r = await fetch(`${l.adresse}/api/${chemin}`, { method: "POST", body: JSON.stringify(corps), headers: { "cf-connecting-ip": "10.9.0." + (++ip % 250), ...(jeton && { authorization: "Bearer " + jeton }) } });
  return { status: r.status, ...(await r.json()) };
};
const base = (sql, ...a) => l.env.DB.prepare(sql).bind(...a).all().then((r) => r.results);
/** Le navigateur de la personne : pixiv, puis la page de retour. */
async function navigateur(url) { const r = await fetch(url, { redirect: "manual" }), u = new URL(r.headers.get("location")); return { code: u.searchParams.get("code"), etat: u.searchParams.get("state") }; }
async function relie() { const c = await api("compte", ADULTE), d = await api("vroid/depart", {}, c.jeton); assert.ok(d.ok, d.erreur); const r = await api("vroid/retour", await navigateur(d.url), c.jeton); assert.ok(r.ok, r.erreur); return c; }

test("connexion : PKCE et état dans l'adresse, aucun secret donné à l'appareil", async () => {
  const c = await api("compte", ADULTE), d = await api("vroid/depart", {}, c.jeton), u = new URL(d.url);
  assert.equal(u.searchParams.get("code_challenge_method"), "S256");
  assert.equal(u.searchParams.get("redirect_uri"), l.adresse + "/api/vroid/callback");
  const r = await api("vroid/retour", await navigateur(d.url), c.jeton), etat = await api("vroid/etat", {}, c.jeton), liste = await api("vroid/liste", { liste: "miens", suite: "" }, c.jeton);
  assert.deepEqual([r.nom, etat.lie, etat.nom], ["Zouk", true, "Zouk"]);
  const [ligne] = await base("SELECT * FROM vroid WHERE compte = ?", c.id);
  for (const s of [SECRET, ...h.acces.keys(), ...h.renouv.keys()]) assert.ok(!JSON.stringify([d, r, etat, liste, ligne]).includes(s), "secret ou jeton visible");
});
test("une réponse ne vaut que pour le compte qui l'a demandée, une seule fois", async () => {
  const a = await api("compte", ADULTE), b = await api("compte", ADULTE), d = await api("vroid/depart", {}, a.jeton), rep = await navigateur(d.url);
  await api("vroid/depart", {}, b.jeton);
  assert.equal((await api("vroid/retour", rep, b.jeton)).ok, false);
  assert.equal((await api("vroid/retour", { ...rep, etat: "autre" }, a.jeton)).ok, false);
  assert.equal((await api("vroid/retour", rep)).status, 401);
  assert.ok((await api("vroid/retour", rep, a.jeton)).ok);
  assert.equal((await api("vroid/retour", rep, a.jeton)).ok, false);
  for (const mal of [{}, { code: 1, etat: 2 }, { code: "a b", etat: "x" }, { code: null, etat: null }]) assert.equal((await api("vroid/retour", mal, a.jeton)).status, 400);
});
test("connexion trop ancienne refusée", async () => {
  const a = await api("compte", ADULTE), d = await api("vroid/depart", {}, a.jeton), rep = await navigateur(d.url);
  await base("UPDATE vroid_attentes SET fin = 1 WHERE compte = ?", a.id);
  assert.equal((await api("vroid/retour", rep, a.jeton)).ok, false);
});
test("bibliothèque : pages, avatars personnels et aimés", async () => {
  const c = await relie(), un = await api("vroid/liste", { liste: "miens", suite: "" }, c.jeton), deux = await api("vroid/liste", { liste: "miens", suite: un.suite }, c.jeton);
  assert.deepEqual([un.modeles.length, deux.modeles.length, deux.suite], [20, 4, ""]);
  assert.ok(un.modeles.every((m) => m.mien && interdit(m) === ""));
  const aimes = (await api("vroid/liste", { liste: "aimes", suite: "" }, c.jeton)).modeles;
  assert.deepEqual(aimes.filter((m) => interdit(m) === "").map((m) => m.nom), ["Partagée", "Ancienne"]);
  for (const mal of [{}, { liste: "x", suite: "" }, { liste: "miens", suite: "1&a=b" }, { liste: "miens", suite: 5 }]) assert.equal((await api("vroid/liste", mal, c.jeton)).ok, false);
});
test("téléchargement : droits relus, le fichier ne passe jamais par notre serveur", async () => {
  const c = await relie(), t = await api("vroid/telecharger", { id: "100" }, c.jeton);
  assert.ok(t.ok && t.url.startsWith(h.adresse + "/stockage/"));
  assert.equal(h.hits.filter((x) => x.includes("/stockage/")).length, 0);
  const avant = h.licencesFaites;
  for (const id of ["202", "204", "206", "208"]) { assert.equal((await api("vroid/telecharger", { id }, c.jeton)).status, 403, id); assert.equal((await api("vroid/choisir", { id }, c.jeton)).status, 403, id); }
  for (const id of ["999", "../account", "", null, 5]) assert.equal((await api("vroid/telecharger", { id }, c.jeton)).status, 404);
  assert.equal(h.licencesFaites, avant);
  h.ailleurs = "https://ailleurs.example/x.vrm";
  try { assert.equal((await api("vroid/telecharger", { id: "100" }, c.jeton)).status, 502); } finally { delete h.ailleurs; }
});
test("téléchargement : en-têtes de l'exemple officiel, détour suivi, cause montrée au fondateur seulement", async () => {
  const c = await relie(), t = () => api("vroid/telecharger", { id: "100" }, c.jeton);
  h.exige = true;
  try { assert.ok((await t()).ok); } finally { h.exige = false; }
  h.licences.set("9999", "100");
  // Les deux stockages de pixiv, et rien qui leur ressemble.
  try {
    for (const [u, ok] of [["https://dzn1p4kfcvio2.cloudfront.net/a.vrm?Signature=x", true], ["https://a-b.s3.ap-northeast-1.amazonaws.com/a.vrm", true], ["https://autre.cloudfront.net/a.vrm", false], ["https://dzn1p4kfcvio2.cloudfront.net.example/a.vrm", false], ["http://dzn1p4kfcvio2.cloudfront.net/a.vrm", false], ["https://moi@dzn1p4kfcvio2.cloudfront.net/a.vrm", false]]) {
      h.ailleurs = u;
      const r = await t();
      assert.equal(r.status, ok ? 200 : 502, u);
      if (ok) assert.equal(r.url, u);
    }
  } finally { delete h.ailleurs; }
  h.ailleurs = "/api/download_licenses/9999/download"; // tourne en rond : arrêté
  try { assert.equal((await t()).status, 502); } finally { delete h.ailleurs; }
  h.ailleurs = "https://ailleurs.example/x.vrm?signature=privee";
  try {
    assert.ok(!(await t()).erreur.includes("ailleurs"));
    l.env.COMPTE_ADMIN = c.id;
    const e = (await t()).erreur;
    assert.ok(e.includes("ailleurs.example") && !e.includes("privee"), e);
  } finally { delete h.ailleurs; delete l.env.COMPTE_ADMIN; }
});
test("un auteur retire son accord : l'avatar est refusé tout de suite", async () => {
  const c = await relie(), m = h.aimes[0];
  assert.ok((await api("vroid/telecharger", { id: "200" }, c.jeton)).ok);
  m.is_downloadable = false;
  try { assert.equal((await api("vroid/telecharger", { id: "200" }, c.jeton)).status, 403); } finally { m.is_downloadable = true; }
});
test("jeton expiré : un seul renouvellement pour des demandes simultanées", async () => {
  const c = await relie();
  h.acces.clear();
  const n = h.hits.filter((x) => x === "POST /oauth/token").length;
  const r = await Promise.all(Array.from({ length: 5 }, () => api("vroid/liste", { liste: "miens", suite: "" }, c.jeton)));
  assert.ok(r.every((x) => x.ok), JSON.stringify(r.map((x) => x.erreur)));
  assert.equal(h.hits.filter((x) => x === "POST /oauth/token").length, n + 1);
  h.acces.clear(); h.renouv.clear();
  const fin = await api("vroid/liste", { liste: "miens", suite: "" }, c.jeton);
  assert.deepEqual([fin.status, fin.expire, (await api("vroid/etat", {}, c.jeton)).lie], [401, true, false]);
});
test("panne ou trop de demandes chez pixiv : la liaison est gardée", async () => {
  const c = await relie();
  for (const [p, s] of [[429, 429], [503, 502]]) { h.panne = p; try { assert.equal((await api("vroid/liste", { liste: "miens", suite: "" }, c.jeton)).status, s); } finally { h.panne = 0; } }
  assert.ok((await api("vroid/etat", {}, c.jeton)).lie);
});
test("avatar retrouvé sur un autre appareil du même compte", async () => {
  const c = await relie();
  assert.ok((await api("vroid/choisir", { id: "101" }, c.jeton)).ok);
  const { code } = await api("code", {}, c.jeton), b = await api("lier", { code }), e = await api("vroid/etat", {}, b.jeton);
  assert.deepEqual([e.lie, e.choix], [true, "101"]);
  assert.ok((await api("vroid/telecharger", { id: e.choix }, b.jeton)).ok);
  assert.ok((await api("vroid/choisir", { id: "" }, b.jeton)).ok);
  assert.equal((await api("vroid/etat", {}, c.jeton)).choix, "");
});
test("déconnexion et suppression : jeton révoqué, rien ne reste", async () => {
  for (const f of [(c) => api("vroid/quitter", {}, c.jeton), (c) => api("supprimer", { confirmer: "SUPPRIMER" }, c.jeton)]) {
    const c = await relie(), n = h.revoques.length;
    assert.ok((await f(c)).ok);
    assert.equal(h.revoques.length, n + 1);
    assert.equal((await base("SELECT * FROM vroid WHERE compte = ?", c.id)).length, 0);
  }
});
test("jetons illisibles hors de leur compte ou avec un autre secret", async () => {
  const a = await relie(), b = await relie(), [{ jetons }] = await base("SELECT jetons FROM vroid WHERE compte = ?", a.id);
  await base("UPDATE vroid SET jetons = ? WHERE compte = ?", jetons, b.id);
  assert.equal((await api("vroid/liste", { liste: "miens", suite: "" }, b.jeton)).status, 401);
  l.env.VROID_CLIENT_SECRET = "autre";
  try { assert.equal((await api("vroid/liste", { liste: "miens", suite: "" }, a.jeton)).status, 401); } finally { l.env.VROID_CLIENT_SECRET = SECRET; }
});
test("fermé par défaut : seul le compte fondateur essaie avant l'accord de pixiv", async () => {
  const a = await api("compte", ADULTE), b = await api("compte", ADULTE);
  l.env.VROID_OUVERT = ""; l.env.COMPTE_ADMIN = a.id;
  try {
    assert.deepEqual([(await api("vroid/etat", {}, a.jeton)).ouvert, (await api("vroid/etat", {}, b.jeton)).ouvert], [true, false]);
    assert.equal((await api("vroid/depart", {}, b.jeton)).status, 403);
    l.env.VROID_CLIENT_SECRET = "";
    assert.equal((await api("vroid/etat", {}, a.jeton)).ouvert, false);
  } finally { Object.assign(l.env, { VROID_OUVERT: "oui", VROID_CLIENT_SECRET: SECRET }); delete l.env.COMPTE_ADMIN; }
});
test("vignettes : seulement les images de pixiv, seulement pour un compte relié", async () => {
  const c = await relie(), seul = await api("compte", ADULTE);
  const im = async (u, j) => (await fetch(`${l.adresse}/api/vroid/image?u=${encodeURIComponent(u)}`, { headers: { authorization: "Bearer " + j } })).status;
  assert.equal(await im(h.adresse + "/image/naya.png", c.jeton), 200);
  assert.equal(await im(h.adresse + "/image/naya.png", seul.jeton), 404);
  assert.equal(await im(h.adresse + "/image/naya.png", "x"), 404);
  for (const u of ["https://example.com/a.png", "http://169.254.169.254/", "file:///etc/passwd", "https://vroid-hub.pximg.net@example.com/a.png", "x"]) assert.equal(await im(u, c.jeton), 404, u);
});
test("page de retour : jamais gardée, sans code recopié, scripts du site seulement", async () => {
  const site = fs.mkdtempSync(path.join(os.tmpdir(), "yam-")), page = ["../../page", "../../../Builds/Web/site"].map((d) => path.resolve(import.meta.dirname, d)).find((d) => fs.existsSync(d)); // GitHub n'a que le site assemblé
  for (const f of ["vroid.html", "vroid.js", "_headers"]) fs.copyFileSync(path.join(page, f), path.join(site, f));
  const s = await demarrer({ site });
  try {
    const r = await fetch(s.adresse + "/api/vroid/callback?code=codesecret1&state=wxyz"), t = await r.text();
    assert.deepEqual([r.status, r.headers.get("cache-control"), r.headers.get("referrer-policy"), r.redirected], [200, "no-store", "no-referrer", false]);
    assert.match(r.headers.get("content-type"), /text\/html/);
    assert.match(r.headers.get("content-security-policy"), /script-src 'self'/);
    assert.ok(t.includes('src="/vroid.js"') && !t.includes("codesecret1"));
    assert.notEqual((await fetch(s.adresse + "/api/vroid/callback", { method: "POST", body: "{}" })).status, 200);
  } finally { s.fermer(); fs.rmSync(site, { recursive: true }); }
});
test("fiches : libellés des conditions, VRM 0.x et 1.0, champs absents", () => {
  assert.equal(fiche(h.miens[0], "77").format, "VRM 1.0");
  assert.equal(fiche(h.miens[1], "77").format, "VRM 0.x");
  assert.equal(fiche(h.miens[0], "77").conditions.length, 11);
  assert.equal(fiche(h.miens[1], "77").conditions.length, 8);
  for (const x of [null, {}, { id: 5, license: null, character: null, age_limit: null }]) assert.notEqual(interdit(fiche(x, "")), "");
});
