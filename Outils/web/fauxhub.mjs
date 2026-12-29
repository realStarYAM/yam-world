// Faux VRoid Hub, pour les essais seulement : mêmes chemins, mêmes contrôles et mêmes réponses que l'API décrite sur https://developer.vroid.com/en/api/
// Aucun compte pixiv, aucun réseau. Les modèles sont les avatars CC0 du jeu.
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import crypto from "node:crypto";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";

const avatars = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../Assets/StreamingAssets/yam/avatars");
export const CLIENT = "client-essai", SECRET = "secret-pour-essai-seulement";
// Image d'un pixel, quand les avatars du jeu ne sont pas là (essais chez GitHub).
const POINT = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "base64");
const al = () => crypto.randomBytes(18).toString("base64url");

export async function fauxhub({ port = 0, duree = 7200, auto = true } = {}) {
  const l1 = { avatarPermission: "everyone", allowExcessivelyViolentUsage: false, allowExcessivelySexualUsage: false, allowPoliticalOrReligiousUsage: false, allowAntisocialOrHateUsage: false, commercialUsage: "personalNonProfit", allowRedistribution: false, modification: "prohibited", creditNotation: "required" };
  const l0 = { characterization_allowed_user: "everyone", violent_expression: "disallow", sexual_expression: "disallow", corporate_commercial_use: "disallow", personal_commercial_use: "nonprofit", redistribution: "disallow", modification: "disallow", credit: "necessary" };
  const modele = (id, nom, auteur, plus = {}) => ({
    id: String(id), name: nom, is_private: false, is_downloadable: true, is_other_users_available: true, age_limit: { is_r18: false, is_r15: false, is_adult: false },
    portrait_image: { sq300: { url: `${h.adresse}/image/${id % 2 ? "sol" : "naya"}.png` } }, character: { id: "9" + id, name: nom, user: { id: auteur, name: auteur === "77" ? "Zouk" : "Autrice " + auteur } },
    license: l0, latest_character_model_version: { spec_version: id % 2 ? "0.0" : "1.0", vrm_meta: id % 2 ? {} : l1, triangle_count: 20000, original_file_size: 9000000 }, ...plus,
  });
  const h = { hits: [], codes: new Map(), acces: new Map(), renouv: new Map(), licences: new Map(), revoques: [], panne: 0, licencesFaites: 0 };
  h.jetons = () => { const a = al(), r = al(); h.acces.set(a, Date.now() + duree * 1000); h.renouv.set(r, a); return { access_token: a, token_type: "Bearer", expires_in: duree, refresh_token: r }; };
  const env = (data, next) => ({ data, error: { code: "", message: "", details: {} }, _links: next ? { next: { href: next } } : {}, rand: "x" });
  const serveur = http.createServer(async (q, s) => {
    const u = new URL(q.url, h.adresse), p = u.pathname, m = q.method;
    let corps = ""; for await (const c of q) corps += c;
    h.hits.push(m + " " + p);
    const dire = (st, o) => { s.writeHead(st, { "content-type": "application/json" }); s.end(JSON.stringify(o)); };
    const mal = (st, code) => dire(st, { data: {}, error: { code, message: code, details: {} }, _links: {}, rand: "x" });
    if (m === "GET" && p.startsWith("/image/")) { const f = path.join(avatars, path.basename(p)); s.writeHead(200, { "content-type": "image/png" }); return s.end(fs.existsSync(f) ? fs.readFileSync(f) : POINT); }
    if (m === "GET" && p.startsWith("/stockage/")) { // comme S3 : une adresse signée, sans jeton, lisible par une page
      if (q.headers.authorization) return mal(400, "InvalidArgument");
      const id = h.licences.get(u.searchParams.get("s")); if (!id) return mal(403, "AccessDenied");
      let b = fs.readFileSync(path.join(avatars, id % 2 ? "sol.vrm" : "naya.vrm"));
      if (id % 2) b = zlib.gzipSync(b, { level: 1 }); // un fichier sur deux est compressé, sans le dire
      s.writeHead(200, { "content-type": "application/octet-stream", "content-length": b.length, "access-control-allow-origin": "*" }); return s.end(b);
    }
    if (p === "/oauth/authorize") {
      const g = Object.fromEntries(u.searchParams);
      if (g.client_id !== CLIENT || g.response_type !== "code" || g.scope !== "default" || g.code_challenge_method !== "S256" || !/^[\w-]{43}$/.test(g.code_challenge ?? "") || !g.state || !/^http:\/\/localhost:\d+\/api\/vroid\/callback$/.test(g.redirect_uri)) return mal(400, "invalid_request");
      const code = al(); h.codes.set(code, g);
      const retour = `${g.redirect_uri}?${new URLSearchParams({ code, state: g.state })}`;
      if (auto) { s.writeHead(302, { location: retour }); return s.end(); }
      s.writeHead(200, { "content-type": "text/html" }); return s.end(`<a id="ok" href="${retour.replaceAll("&", "&amp;")}">Autoriser</a>`);
    }
    if (q.headers["x-api-version"] !== "11") return mal(400, "BAD_VERSION");
    if (h.panne) return mal(h.panne, h.panne === 429 ? "TOO_MANY_REQUESTS" : "PANNE");
    if (m === "POST" && p.startsWith("/oauth/")) {
      const g = Object.fromEntries(new URLSearchParams(corps));
      if (g.client_id !== CLIENT || g.client_secret !== SECRET) return dire(401, { error: "invalid_client" });
      if (p === "/oauth/revoke") { h.acces.delete(g.token); h.revoques.push(g.token); return dire(200, {}); }
      if (g.grant_type === "authorization_code") {
        const c = h.codes.get(g.code); h.codes.delete(g.code);
        if (!c || c.redirect_uri !== g.redirect_uri || crypto.createHash("sha256").update(g.code_verifier ?? "").digest("base64url") !== c.code_challenge) return dire(400, { error: "invalid_grant" });
        return dire(200, h.jetons());
      }
      if (g.grant_type === "refresh_token" && h.renouv.has(g.refresh_token)) { h.acces.delete(h.renouv.get(g.refresh_token)); h.renouv.delete(g.refresh_token); return dire(200, h.jetons()); }
      return dire(400, { error: "invalid_grant" });
    }
    if (!(h.acces.get((q.headers.authorization ?? "").slice(7)) > Date.now())) return mal(401, "OAUTH_UNAUTHORIZED");
    if (p === "/api/account") return dire(200, env({ user_detail: { user: { id: "77", name: "Zouk" } } }));
    if (p === "/api/account/character_models") { const at = h.miens.findIndex((x) => x.id === u.searchParams.get("max_id")) + 1, n = +u.searchParams.get("count"), l = h.miens.slice(at, at + n); return dire(200, env(l, at + n < h.miens.length ? `/api/account/character_models?max_id=${l.at(-1).id}&count=${n}` : null)); }
    if (p === "/api/hearts") return u.searchParams.get("application_id") === CLIENT ? dire(200, env(h.aimes)) : mal(400, "BAD_REQUEST");
    let x = /^\/api\/character_models\/(\d+)$/.exec(p);
    if (x) { const c = [...h.miens, ...h.aimes].find((c) => c.id === x[1]); return c ? dire(200, env({ character_model: c })) : mal(404, "COMMON_NOT_FOUND"); }
    if (m === "POST" && p === "/api/download_licenses") { const id = JSON.parse(corps).character_model_id, n = String(500 + ++h.licencesFaites); h.licences.set(n, id); return dire(200, env({ id: n, character_model_id: id })); }
    x = /^\/api\/download_licenses\/(\d+)\/download$/.exec(p);
    if (x && h.licences.has(x[1])) { const sign = al(); h.licences.set(sign, h.licences.get(x[1])); if (h.exige && q.headers.accept !== "*/*") return mal(406, "NOT_ACCEPTABLE"); s.writeHead(302, { location: h.ailleurs ?? `${h.adresse}/stockage/modele.vrm?s=${sign}` }); return s.end(); }
    mal(404, "COMMON_NOT_FOUND");
  });
  await new Promise((r) => serveur.listen(port, "127.0.0.1", r));
  h.adresse = `http://localhost:${serveur.address().port}`;
  h.miens = Array.from({ length: 24 }, (_, i) => modele(100 + i, i === 0 ? "Naya du Hub" : i === 1 ? "Sol du Hub" : "Avatar " + i, "77", { is_downloadable: false }));
  const v = (o) => ({ latest_character_model_version: { spec_version: "1.0", vrm_meta: { ...l1, ...o } } });
  h.aimes = [modele(200, "Partagée", "5"), modele(202, "Refusée", "5", v({ avatarPermission: "onlyAuthor" })), modele(204, "Privée", "5", { is_downloadable: false }), modele(206, "Adulte", "5", { age_limit: { is_r18: true } }), modele(208, "Non précisée", "5", v({ avatarPermission: undefined })), modele(209, "Ancienne", "6")];
  h.fermer = () => { serveur.closeAllConnections(); serveur.close(); };
  return h;
}
