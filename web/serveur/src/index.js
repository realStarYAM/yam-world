// YAM World chez Cloudflare. Le programme sert les fichiers déjà compressés et confie le reste à un seul objet durable :
// il tient tous les lieux, le chat, les comptes et les monnaies, et tourne dans l'offre gratuite.
import { DurableObject } from "cloudflare:workers";
import { Monde as Regles } from "./monde.js";
import * as P from "./profil.js";
import { readPlace, sansExclusifs } from "./modules.js";
import { Yamin } from "./yamin.js";
import { Admin } from "./admin.js";
import { POIDS } from "./jpeg.js";
import { Vroid, Refus, RETOUR } from "./vroid.js";
import * as F from "./filtre.js";
import { age, tranche, GENRES, MINIMUM } from "./ages.js";
import textes from "../../../Assets/StreamingAssets/yam/textes.json" with { type: "json" };

const TYPES = { js: "text/javascript; charset=utf-8", wasm: "application/wasm", data: "application/octet-stream", lot: "application/octet-stream", vrm: "model/gltf-binary", glb: "model/gltf-binary" };
const SUR = { "x-content-type-options": "nosniff", "referrer-policy": "strict-origin-when-cross-origin" };
const json = (corps, status = 200) => new Response(JSON.stringify(corps), { status, headers: { "content-type": "application/json", "cache-control": "no-store", ...SUR } });
const non = (erreur, status = 400, plus = {}) => json({ ok: false, erreur, ...plus }, status);
const maintenant = () => Math.floor(Date.now() / 1000);
const hasard = (n) => [...crypto.getRandomValues(new Uint8Array(n))].map((b) => b.toString(16).padStart(2, "0")).join("");
const empreinte = async (t) => [...new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(t)))].map((b) => b.toString(16).padStart(2, "0")).join("");
const LETTRES = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"; // sans 0, O, 1 ni I
const lisible = (n) => [...crypto.getRandomValues(new Uint8Array(n))].map((b) => LETTRES[b & 31]).join("");
const net = (t) => (typeof t === "string" ? t.slice(0, 100).toUpperCase().replace(/[^0-9A-Z]/g, "") : "");

export default {
  async fetch(q, env) {
    const u = new URL(q.url);
    // Retour de VRoid Hub : une page du site, qui remet le code au jeu. Rien n'est lu ici.
    if (u.pathname === RETOUR && q.method === "GET") {
      const p = await env.ASSETS.fetch(new Request(new URL("/vroid", u), { headers: { accept: "text/html" } })), e = new Headers(p.headers);
      e.set("cache-control", "no-store");
      e.set("referrer-policy", "no-referrer");
      return new Response(p.body, { status: p.status, headers: e });
    }
    if (u.pathname.startsWith("/api/")) return env.MONDE.get(env.MONDE.idFromName("monde")).fetch(q);
    if (q.method !== "GET" && q.method !== "HEAD") return new Response("Méthode refusée", { status: 405 });
    // Fichiers du jeu : une seule forme publiée, déjà compressée.
    const r = await env.ASSETS.fetch(new Request(new URL(u.pathname + ".br", u), { headers: { accept: "*/*" } }));
    if (!r.ok) return new Response("Introuvable", { status: 404, headers: { "cache-control": "no-store" } });
    return new Response(q.method === "HEAD" ? null : r.body, {
      encodeBody: "manual",
      headers: { "content-type": TYPES[u.pathname.split(".").pop()] ?? "application/octet-stream", "content-encoding": "br", "cache-control": "public, max-age=31536000, immutable, no-transform", ...SUR },
    });
  },
  /** Chaque nuit : les traces anciennes et les codes périmés s'effacent. */
  async scheduled(_, env) {
    const t = maintenant(), vieux = t - 90 * 86400;
    await env.DB.batch([
      env.DB.prepare("DELETE FROM codes WHERE fin < ?").bind(t),
      env.DB.prepare("DELETE FROM vroid_attentes WHERE fin < ?").bind(t),
      env.DB.prepare("DELETE FROM signalements WHERE t < ? AND suite <> 'banni'").bind(vieux),
      env.DB.prepare("DELETE FROM yamin_avis WHERE t < ?").bind(t - 30 * 86400),
      env.DB.prepare("DELETE FROM yamin_messages WHERE t < ?").bind(t - 180 * 86400),
      env.DB.prepare("DELETE FROM preuves WHERE t < ? AND compte NOT IN (SELECT compte FROM bannissements)").bind(vieux),
    ]);
  },
};

const IMPORT = { coins: 1000, iams: 10000 }; // solde repris au plus depuis une partie hors ligne, que personne n'a pu vérifier
const TROP_JEUNE = "YAM World est réservé aux personnes de 10 ans et plus.", ATTENTE_AGE = 3600; // une heure avant un nouvel essai depuis la même connexion
const PAR_MINUTE = { compte: 3, lier: 6, retrouver: 6, importer: 4, code: 4, appel: 3, age: 5, photo: 240, depart: 8, retour: 8, image: 120, "": 60 };
const COMPTES_PAR_JOUR = 30; // comptes créés au plus chaque jour depuis une même adresse
const PLACE = 800 * 1024 * 1024; // images gardées au plus : l'offre gratuite s'arrête à 1 Go par objet

/** Images de YAM Camera, à part du jeu : pleines, elles n'empêchent jamais d'enregistrer une partie. */
export class Photos extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    this.sql = ctx.storage.sql;
    this.sql.exec("CREATE TABLE IF NOT EXISTS photos (id TEXT PRIMARY KEY, octets BLOB NOT NULL)");
  }
  poser(id, octets) {
    if (this.sql.databaseSize > PLACE) return false;
    this.sql.exec("INSERT INTO photos VALUES (?, ?)", id, octets);
    return true;
  }
  lire(id) { return this.sql.exec("SELECT octets FROM photos WHERE id = ?", id).toArray()[0]?.octets ?? null; }
  retirer(ids) { for (const id of ids) this.sql.exec("DELETE FROM photos WHERE id = ?", id); }
}

export class Monde extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    this.db = env.DB;
    this.prises = new Map(); // compte -> WebSocket
    this.gardes = new Map(); // compte -> profil pas encore écrit
    this.essais = new Map();
    this.jeunes = new Map(); // connexions refusées pour l'âge, en mémoire seulement -> fin
    this.lieux = new Map(); // fiches de lieux pas encore écrites
    this.traces = new Map();
    this.bannis = new Map(); // comptes bannis depuis le réveil : une connexion déjà commencée ne passe pas
    this.ecriture = Promise.resolve();
    this.pressant = false;
    this.repos = 0;
    this.regles = new Regles({
      placeKept: (e) => this.lieux.set(e.id, e),
      admin: () => (env.COMPTE_ADMIN ?? "").trim(), // identifiant du compte fondateur, saisi dans Cloudflare
      emit: (pid, e, d) => this.dire(pid, { e, d }),
      save: (pid, p, important) => { this.gardes.set(pid, p); this.pressant ||= important; },
      proof: (pid, genre, trouve) => this.trace(pid, genre, trouve),
      report: (r) => this.ctx.waitUntil(this.deposer(r.by, r.target, r)),
      receipt: (pid, o) => this.noter(this.db.prepare("INSERT OR IGNORE INTO commandes VALUES (?, ?, ?, ?, ?, ?)").bind(pid, o.id, o.item, o.cur, o.price, o.t)),
      blocking: (a, b, mis) => this.ctx.waitUntil(this.yamin.blocage(a, b, mis).catch((e) => console.error("blocage", e.message))),
    });
    this.yamin = new Yamin({
      db: this.db, regles: this.regles, present: (id) => this.prises.has(id), dire: (id, m) => this.dire(id, m), photos: () => env.PHOTOS.get(env.PHOTOS.idFromName("photos")),
      signaler: (par, compte, detail) => this.ctx.waitUntil(this.deposer(par, compte, detail)),
    });
    this.admin = new Admin(this);
    this.vroid = new Vroid({ db: this.db, env, fondateur: (id) => this.regles.isAdmin(id) });
  }

  /** Lieux déjà connus et événement en cours, relus une fois quand l'objet se réveille. */
  charger() {
    return (this.charge ??= Promise.all([this.db.prepare("SELECT valeur FROM etat WHERE cle = 'evenement'").first("valeur").then((v) => { this.regles.forced ??= v ? JSON.parse(v) : null; }), this.relire()]).catch((e) => { this.charge = undefined; console.error("lieux", e.message); }));
  }
  relire() {
    return (this.db.prepare("SELECT donnees FROM lieux ORDER BY maj DESC LIMIT 400").all().then(({ results }) => {
      for (const { donnees } of results) { const e = JSON.parse(donnees); if (!this.regles.places.has(e.id)) this.regles.places.set(e.id, e); }
    }));
  }
  /** Une visite ou un aperçu chez une personne absente : son profil est lu, jamais modifié. */
  async hote(id) {
    const o = readPlace(typeof id === "string" ? id : "")?.owner;
    if (!o || this.regles.host(o)) return;
    const p = this.regles.places.has(id) ? await this.profil(o) : null;
    if (p?.name && !this.regles.host(o) && !(await this.banni(o))) this.regles.away.set(o, p);
  }

  // --- Écritures ---
  noter(...l) { this.ctx.waitUntil(this.db.batch(l).catch((e) => console.error("écriture", e.message))); }
  /** Garde un signalement et prévient l'administrateur. Rien d'autre : seule une personne sanctionne. */
  async deposer(par, compte, detail) {
    try {
      const id = await this.db.prepare("INSERT INTO signalements (par, compte, detail, t) VALUES (?, ?, ?, ?) RETURNING id").bind(par, compte, JSON.stringify(detail), maintenant()).first("id");
      await this.prevenir({ e: "signalement", d: { id, compte, nom: detail.target_name ?? detail.nom ?? "" } });
    } catch (e) { console.error("signalement", e.message); }
  }
  async prevenir(m) {
    const chef = [...this.prises.keys()].find((id) => this.regles.isAdmin(id));
    if (chef) this.dire(chef, { ...m, d: { ...m.d, ...(await this.admin.compte()) } });
  }
  /** Une trace par genre, par compte et par minute. Elle sert à une personne : rien n'est puni automatiquement. */
  trace(pid, genre, detail) {
    const k = pid + genre, t = maintenant();
    if (t - (this.traces.get(k) ?? 0) < 60) return;
    this.traces.set(k, t);
    this.noter(this.db.prepare("INSERT INTO preuves (compte, genre, detail, t) VALUES (?, ?, ?, ?)").bind(pid, genre, JSON.stringify(detail), t));
  }
  /** Écrit les profils en attente. Un profil reste en attente tant que la base ne l'a pas confirmé. */
  ecrire() {
    this.pressant = false;
    return (this.ecriture = this.ecriture.then(async () => {
      const l = [...this.gardes];
      for (let i = 0; i < l.length; i += 40) {
        const part = l.slice(i, i + 40);
        try {
          await this.db.batch(part.map(([id, p]) => this.db.prepare("INSERT INTO profils VALUES (?1, ?2, ?3) ON CONFLICT (compte) DO UPDATE SET donnees = ?2, maj = ?3").bind(id, JSON.stringify(p), maintenant())));
          for (const [id, p] of part) if (this.gardes.get(id) === p) this.gardes.delete(id);
        } catch (e) { console.error("profils", e.message); return false; }
      }
      const lieux = [...this.lieux];
      this.lieux.clear();
      for (let i = 0; i < lieux.length; i += 40) {
        try { await this.db.batch(lieux.slice(i, i + 40).map(([id, e]) => this.db.prepare("INSERT INTO lieux VALUES (?1, ?2, ?3, ?4, ?5) ON CONFLICT (id) DO UPDATE SET donnees = ?3, visites = ?4, maj = ?5").bind(id, e.owner, JSON.stringify(e), e.visits, maintenant()))); }
        catch (e) { console.error("lieux", e.message); for (const [id, x] of lieux.slice(i)) if (!this.lieux.has(id)) this.lieux.set(id, x); break; }
      }
      return true;
    }));
  }
  async profil(id) {
    const attente = this.gardes.get(id);
    if (attente) return structuredClone(attente);
    const t = await this.db.prepare("SELECT donnees FROM profils WHERE compte = ?").bind(id).first("donnees");
    return t ? P.sanitize(JSON.parse(t), id) : P.create(id);
  }

  // --- Demandes ---
  /** Une connexion IPv6 dispose de milliards d'adresses : seul le début, propre à l'abonné, compte. */
  adresse(q) {
    const a = q.headers.get("cf-connecting-ip") ?? "";
    if (!a.includes(":") || a.includes(".")) return a;
    const [debut, suite] = a.split("::"), l = debut ? debut.split(":") : [], r = suite ? suite.split(":") : [];
    return (a.includes("::") ? [...l, ...Array(Math.max(0, 8 - l.length - r.length)).fill("0"), ...r] : l).slice(0, 4).map((x) => parseInt(x, 16).toString(16)).join(":");
  }
  tropDeComptes(q) {
    const jour = Math.floor(Date.now() / 86400000);
    if (this.jour !== jour) { this.jour = jour; this.nes = new Map(); }
    const a = this.adresse(q), n = (this.nes.get(a) ?? 0) + 1;
    this.nes.set(a, n);
    return n > COMPTES_PAR_JOUR;
  }
  /** L'adresse ne sert qu'à compter les demandes, en mémoire. Elle n'est jamais enregistrée. */
  tropVite(q, quoi) {
    const minute = Math.floor(Date.now() / 60000);
    if (this.minute !== minute) { this.minute = minute; this.essais.clear(); }
    const k = (PAR_MINUTE[quoi] ? quoi : "") + " " + this.adresse(q), n = (this.essais.get(k) ?? 0) + 1;
    this.essais.set(k, n);
    return n > (PAR_MINUTE[quoi] ?? PAR_MINUTE[""]);
  }
  async qui(jeton) {
    if (!/^[0-9a-f]{64}$/.test(jeton ?? "")) return "";
    return (await this.db.prepare("SELECT compte FROM appareils WHERE jeton = ?").bind(await empreinte(jeton)).first("compte")) ?? "";
  }
  async banni(id) {
    const b = await this.db.prepare("SELECT raison, debut, fin FROM bannissements WHERE compte = ?").bind(id).first();
    return b && (b.fin === 0 || b.fin > maintenant()) ? b : null;
  }
  /** Ce que lit la personne bannie : motif, fin, et où en est sa contestation. */
  async avis(id, b) {
    const a = await this.db.prepare("SELECT reponse FROM appels WHERE compte = ? AND t >= ? ORDER BY id DESC LIMIT 1").bind(id, b.debut).first();
    return { e: "banni", d: { ...b, appel: a ? (a.reponse === "" ? "attente" : "refus") : "", reponse: a?.reponse ?? "" } };
  }

  async fetch(q) {
    try { return await this.repondre(q); }
    catch (e) { console.error(e.stack ?? e.message); return non("Le serveur ne répond pas. Réessayez.", 500); }
  }
  async repondre(q) {
    const chemin = new URL(q.url).pathname.slice(5), genre = chemin.startsWith("photo") ? "photo" : chemin.split("/").pop();
    if (chemin === "sante") return json({ ok: true, presents: this.prises.size });
    if (this.tropVite(q, genre)) return non("Trop de demandes. Attendez une minute.", 429);
    if (chemin === "lien") return this.lier(q);
    if (genre === "photo") return this.photo(q, chemin.slice(6));
    if (chemin === "vroid/image") return this.vignette(q);
    if (q.method !== "POST") return non("Demande inconnue.", 404);
    const texte = await q.text();
    if (texte.length > 200000) return non("Demande trop longue.", 413);
    let p = {};
    try { p = texte ? JSON.parse(texte) : {}; } catch { return non("Demande illisible."); }
    if (p === null || typeof p !== "object") return non("Demande illisible.");
    if (chemin.startsWith("moderation/")) return this.moderer(q, genre, p);
    if (chemin === "compte") return this.inscrire(q, p);
    if (chemin === "lier") {
      const code = await empreinte("code " + net(p.code));
      const id = await this.db.prepare("DELETE FROM codes WHERE code = ? AND fin > ? RETURNING compte").bind(code, maintenant()).first("compte");
      return id ? json({ ok: true, id, jeton: await this.appareil(id) }) : non("Ce code est faux ou périmé.", 404);
    }
    if (chemin === "retrouver") {
      const id = await this.db.prepare("SELECT id FROM comptes WHERE cle = ?").bind(await empreinte("cle " + net(p.cle))).first("id");
      return id ? json({ ok: true, id, jeton: await this.appareil(id) }) : non("Cette clé ne correspond à aucun compte.", 404);
    }
    const id = await this.qui(/^Bearer (.+)$/.exec(q.headers.get("authorization") ?? "")?.[1]);
    if (!id) return non("Appareil inconnu.", 401);
    if (chemin === "age") return this.declarer(id, p);
    if (!["donnees", "supprimer", "deconnecter"].includes(chemin) && (await this.dates(id)).refus) return non(TROP_JEUNE, 403, { age: true });
    if (chemin.startsWith("vroid/")) return this.relier(q, id, genre, p);
    switch (chemin) {
      case "code": {
        const code = lisible(8);
        await this.db.batch([this.db.prepare("DELETE FROM codes WHERE compte = ?").bind(id), this.db.prepare("INSERT INTO codes VALUES (?, ?, ?)").bind(await empreinte("code " + code), id, maintenant() + 600)]);
        return json({ ok: true, code: code.slice(0, 4) + "-" + code.slice(4), minutes: 10 });
      }
      case "cle": { // l'ancienne clé ne sert plus
        const cle = lisible(24);
        await this.db.prepare("UPDATE comptes SET cle = ? WHERE id = ?").bind(await empreinte("cle " + cle), id).run();
        return json({ ok: true, cle: cle.match(/.{6}/g).join("-") });
      }
      case "importer": return this.importer(id, p.profil);
      case "deconnecter": // oublie les autres appareils, utile si l'un d'eux est perdu
        await this.db.prepare("DELETE FROM appareils WHERE compte = ? AND jeton <> ?").bind(id, await empreinte(q.headers.get("authorization").slice(7))).run();
        this.fermer(id, 4001);
        return json({ ok: true });
      case "donnees": return json({ ok: true, age: await this.dates(id), profil: this.regles.sessions.get(id)?.profile ?? (await this.profil(id)), yamin: await this.yamin.donnees(id), vroid: await this.vroid.donnees(id) });
      case "appel": {
        if (!(await this.banni(id))) return non("Ce compte n'est pas suspendu.");
        const t = typeof p.texte === "string" ? p.texte.trim().slice(0, 2000) : "";
        if (!t) return non("Expliquez votre situation en quelques mots.");
        const deja = await this.db.prepare("SELECT count(*) AS n FROM appels WHERE compte = ? AND reponse = ''").bind(id).first("n");
        if (deja >= 3) return non("Votre demande est déjà en attente.");
        await this.db.prepare("INSERT INTO appels (compte, texte, t) VALUES (?, ?, ?)").bind(id, t, maintenant()).run();
        await this.prevenir({ e: "recours", d: {} });
        return json({ ok: true });
      }
      case "supprimer": return this.supprimer(id, p);
      default: return non("Demande inconnue.", 404);
    }
  }

  // --- VRoid Hub ---
  async relier(q, id, quoi, p) {
    if (quoi !== "quitter" && (await this.banni(id))) return non("Ce compte est suspendu.", 403);
    try { return json({ ok: true, ...(await this.vroid.execute(id, quoi, p, new URL(q.url).origin)) }); }
    catch (e) { if (e instanceof Refus) return non(e.message, e.status, { expire: e.expire }); throw e; }
  }
  async vignette(q) {
    const id = q.method === "GET" ? await this.qui(/^Bearer (.+)$/.exec(q.headers.get("authorization") ?? "")?.[1]) : "";
    if (!id) return non("Image introuvable.", 404);
    try { const i = await this.vroid.image(id, new URL(q.url).searchParams.get("u") ?? ""); return new Response(i.corps, { headers: { "content-type": i.type, "cache-control": "private, max-age=86400", ...SUR } }); }
    catch (e) { if (e instanceof Refus) return non(e.message, e.status); throw e; }
  }

  /** POST /api/photo dépose une capture, GET /api/photo/<numéro> la montre à qui en a le droit. */
  async photo(q, numero) {
    const jeton = q.headers.get("authorization") ?? "";
    if (q.method === "GET") {
      const cle = await this.moderateur(q), id = cle ? "" : await this.qui(jeton.slice(7)), moderation = cle || this.regles.isAdmin(id);
      if (!/^[0-9a-f]{32}$/.test(numero) || (!moderation && (!id || (await this.banni(id)) || !(await this.yamin.voit(id, numero))))) return non("Photo introuvable.", 404);
      const o = await this.yamin.photos().lire(numero);
      return o ? new Response(o, { headers: { "content-type": "image/jpeg", "cache-control": "private, max-age=86400", ...SUR } }) : non("Photo introuvable.", 404);
    }
    if (q.method !== "POST" || numero) return non("Demande inconnue.", 404);
    if (+(q.headers.get("content-length") ?? 0) > POIDS) return non("Photo trop lourde.", 413);
    const id = await this.qui(jeton.slice(7));
    if (!id) return non("Appareil inconnu.", 401);
    const [r, code] = await this.yamin.recevoir(id, q.headers.get("x-yam-billet") ?? "", new Uint8Array(await q.arrayBuffer()));
    return typeof r === "string" ? non(r, code) : json(r, code);
  }

  // --- Inscription et âge ---
  /** Genre et date de naissance : une phrase d'erreur, ou "". */
  verifier(p) {
    if (!GENRES.includes(p.genre)) return "Choisissez garçon, fille ou autre.";
    return age(p.naissance, maintenant()) < 0 ? "Cette date de naissance n'existe pas." : "";
  }
  async inscrire(q, p) {
    if (p.naissance === undefined) return non("Mettez le jeu à jour pour créer un compte.", 426);
    const mal = F.checkName(typeof p.pseudo === "string" ? p.pseudo.slice(0, 100) : ""), faux = mal ? textes.errors[mal] : this.verifier(p);
    if (faux) return non(faux);
    const a = this.adresse(q), t = maintenant();
    for (const [k, fin] of this.jeunes) if (fin <= t) this.jeunes.delete(k);
    // Changer la date juste après un refus ne suffit pas. Rien n'est écrit dans la base.
    if (this.jeunes.has(a)) return non(TROP_JEUNE, 403, { age: true });
    if (age(p.naissance, t) < MINIMUM) { this.jeunes.set(a, t + ATTENTE_AGE); return non(TROP_JEUNE, 403, { age: true }); }
    return this.tropDeComptes(q) ? non("Trop de comptes créés depuis cette connexion. Réessayez demain.", 429) : this.creer(p);
  }
  async dates(id) { return (await this.db.prepare("SELECT naissance, genre, refus FROM ages WHERE compte = ?").bind(id).first()) ?? { naissance: "", genre: "", refus: 0 }; }
  /** Compte d'avant cette règle : une seule déclaration. Ensuite, seule YAM Administration peut corriger. */
  async declarer(id, p) {
    const faux = this.verifier(p);
    if (faux) return non(faux);
    if (await this.banni(id)) return non("Ce compte est suspendu.", 403);
    const petit = age(p.naissance, maintenant()) < MINIMUM;
    const r = await this.db.prepare("INSERT OR IGNORE INTO ages VALUES (?, ?, ?, ?, ?)").bind(id, petit ? "" : p.naissance, petit ? "" : p.genre, +petit, maintenant()).run();
    if (!r.meta.changes) return non("Votre date de naissance est déjà enregistrée. Seule YAM Administration peut la corriger.", 409);
    await this.vieillir(id);
    return petit ? non(TROP_JEUNE, 403, { age: true }) : json({ ok: true, age: tranche(p.naissance, maintenant()) });
  }
  /** Applique tout de suite la date gardée à la personne présente. */
  async vieillir(id) {
    const d = await this.dates(id), s = this.regles.sessions.get(id);
    if (s) { s.naissance = d.naissance; s.hand = ""; this.regles.touch(s); }
    await this.yamin.vieillir(id);
    if (d.refus) { this.dire(id, { e: "age", d: {} }); this.fermer(id, 4005); }
  }

  async creer({ naissance, genre }) {
    const id = hasard(8), cle = lisible(24), t = maintenant();
    await this.db.batch([
      this.db.prepare("INSERT INTO comptes (id, cle, cree, vu) VALUES (?, ?, ?, ?)").bind(id, await empreinte("cle " + cle), t, t),
      this.db.prepare("INSERT INTO ages VALUES (?, ?, ?, 0, ?)").bind(id, naissance, genre, t),
    ]);
    return json({ ok: true, id, jeton: await this.appareil(id), cle: cle.match(/.{6}/g).join("-") });
  }
  async appareil(id) {
    const jeton = hasard(32);
    await this.db.prepare("INSERT INTO appareils VALUES (?, ?, ?)").bind(await empreinte(jeton), id, maintenant()).run();
    return jeton;
  }

  /** Reprend une partie hors ligne, une seule fois et seulement dans un compte neuf. */
  async importer(id, brut) {
    if (brut === null || typeof brut !== "object" || Array.isArray(brut)) return non("Partie illisible.");
    if (this.regles.sessions.has(id)) return non("Quittez d'abord le monde en ligne.");
    if ((await this.profil(id)).name !== "") return non("Ce compte a déjà sa partie en ligne.");
    if (await this.banni(id)) return non("Compte suspendu.", 403);
    const p = P.sanitize(brut, id), vu = { coins: p.coins, iams: p.iams };
    const pris = await this.db.prepare("UPDATE comptes SET importe = 1 WHERE id = ? AND importe = 0").bind(id).run();
    if (!pris.meta.changes) return non("Une partie a déjà été reprise dans ce compte.");
    sansExclusifs(p); // YVIP, objets YVIP et objets de saison ne se gagnent qu'ici
    for (const k of ["coins", "iams"]) p[k] = Math.min(p[k], IMPORT[k]);
    P.openBooks(p);
    p.blocked = {}; // les habitants bloqués hors ligne n'existent pas ici
    if (vu.coins > p.coins || vu.iams > p.iams) this.trace(id, "import", vu);
    this.gardes.set(id, p);
    return (await this.ecrire()) ? json({ ok: true, coins: p.coins, iams: p.iams, plafond: vu.coins > p.coins || vu.iams > p.iams }) : non("Le serveur ne répond pas. Réessayez.", 500);
  }

  async supprimer(id, { confirmer }) {
    if (confirmer !== "SUPPRIMER") return non("Confirmation manquante.");
    if (await this.banni(id)) return non("Ce compte est suspendu : contestez d'abord la décision.", 403);
    this.fermer(id, 4004);
    await this.ecriture;
    this.gardes.delete(id);
    for (const [k, e] of this.regles.places) if (e.owner === id) { this.regles.places.delete(k); this.lieux.delete(k); }
    await this.yamin.oublier(id);
    await this.vroid.oublier(id);
    await this.db.batch([..."ages appareils codes profils commandes preuves appels lieux".split(" ").map((t) => this.db.prepare(`DELETE FROM ${t} WHERE compte = ?`).bind(id)), this.db.prepare("DELETE FROM comptes WHERE id = ?").bind(id)]);
    return json({ ok: true });
  }

  // --- Modération : une personne, avec une clé gardée dans Cloudflare ---
  async moderateur(q) {
    const cle = this.env.CLE_MODERATION ?? "";
    return cle.length >= 24 && (await empreinte(q.headers.get("authorization") ?? "")) === (await empreinte("Bearer " + cle));
  }
  /** secondes : zéro bannit à vie. Vaut pour tout le jeu : un compte, un seul serveur, toutes les villes et tous les appareils. */
  async suspendre(compte, raison, piece, secondes) {
    const debut = maintenant(), fin = secondes ? debut + secondes : 0;
    await this.db.prepare("INSERT OR REPLACE INTO bannissements VALUES (?, ?, ?, ?, ?)").bind(compte, raison, JSON.stringify(piece ?? {}), debut, fin).run();
    this.bannis.set(compte, { raison, debut, fin });
    this.dire(compte, { e: "banni", d: { raison, debut, fin, appel: "", reponse: "" } });
    this.fermer(compte, 4003);
  }
  async gracier(compte) {
    await this.db.batch([this.db.prepare("DELETE FROM bannissements WHERE compte = ?").bind(compte), this.db.prepare("UPDATE appels SET reponse = 'levé' WHERE compte = ? AND reponse = ''").bind(compte)]);
    this.bannis.delete(compte);
  }
  async moderer(q, quoi, p) {
    if (!(await this.moderateur(q))) return non("Accès refusé.", 403);
    if (!["liste", "dossier"].includes(quoi)) await this.admin.noter("clé de modération", quoi, String(p.compte ?? ""), p);
    const tout = async (sql, ...a) => (await this.db.prepare(sql).bind(...a).all()).results;
    const compte = typeof p.compte === "string" ? p.compte : "";
    switch (quoi) {
      case "liste": return json({ ok: true, signalements: await tout("SELECT * FROM signalements WHERE vu = 0 ORDER BY id DESC LIMIT 100"), preuves: await tout("SELECT * FROM preuves ORDER BY id DESC LIMIT 100"), appels: await tout("SELECT * FROM appels WHERE reponse = '' ORDER BY id LIMIT 100") });
      case "dossier": return json({ ok: true, signalements: await tout("SELECT * FROM signalements WHERE compte = ?", compte), preuves: await tout("SELECT * FROM preuves WHERE compte = ?", compte), commandes: await tout("SELECT * FROM commandes WHERE compte = ? ORDER BY t DESC LIMIT 200", compte), bannissement: (await tout("SELECT * FROM bannissements WHERE compte = ?", compte))[0] ?? null, appels: await tout("SELECT * FROM appels WHERE compte = ?", compte) });
      case "annonce": { // actualité officielle, visible par tout le monde dans YAMIN
        const texte = typeof p.texte === "string" ? p.texte.trim().slice(0, 1000) : "";
        if (!texte) return non("Il manque le texte.");
        await this.db.prepare("INSERT INTO yamin_publications (compte, texte, officiel, t) VALUES ('', ?, 1, ?)").bind(texte, maintenant()).run();
        return json({ ok: true });
      }
      case "contenu": { // masque ou remet une publication ou un commentaire signalé
        if (!["publication", "commentaire"].includes(p.genre) || typeof p.masquer !== "boolean") return non("Demande incomplète.");
        await this.db.batch([this.db.prepare(`UPDATE yamin_${p.genre}s SET cache = ? WHERE id = ?`).bind(+p.masquer, +p.id || 0), this.db.prepare("DELETE FROM yamin_alertes WHERE genre = ? AND cible = ?").bind(p.genre, String(p.id))]);
        return json({ ok: true });
      }
      case "vu": await this.db.prepare("UPDATE signalements SET vu = 1 WHERE id = ?").bind(+p.id || 0).run(); return json({ ok: true });
      case "bannir": {
        // Pas de sanction sans raison ni preuve enregistrée pour ce compte.
        const raison = typeof p.raison === "string" ? p.raison.trim().slice(0, 500) : "", jours = Number.isInteger(p.jours) && p.jours >= 0 ? p.jours : -1;
        const table = p.genre === "signalement" ? "signalements" : "preuves", piece = (await tout(`SELECT * FROM ${table} WHERE id = ? AND compte = ?`, +p.preuve || 0, compte))[0];
        if (!raison || jours < 0) return non("Une raison et une durée en jours sont demandées. Zéro jour : définitif.");
        if (!piece) return non("Aucune preuve de ce numéro pour ce compte.");
        if (this.regles.isAdmin(compte)) return non("Le compte fondateur ne peut pas être suspendu.");
        await this.suspendre(compte, raison, piece, jours * 86400);
        return json({ ok: true });
      }
      case "lever":
        await this.gracier(compte);
        return json({ ok: true });
      case "refuser": await this.db.prepare("UPDATE appels SET reponse = ? WHERE id = ?").bind(String(p.reponse || "refusé").slice(0, 500), +p.id || 0).run(); return json({ ok: true });
      default: return non("Demande inconnue.", 404);
    }
  }

  // --- Liaison en direct ---
  dire(id, m) { try { this.prises.get(id)?.send(JSON.stringify(m)); } catch { /* la fermeture suit */ } }
  fermer(id, code) {
    const w = this.prises.get(id);
    if (w) { this.partir(id, w); try { w.close(code); } catch { /* déjà fermée */ } }
  }
  async lier(q) {
    if (q.headers.get("upgrade")?.toLowerCase() !== "websocket") return non("Liaison attendue.", 426);
    const [nom, jeton] = (q.headers.get("sec-websocket-protocol") ?? "").split(",").map((t) => t.trim());
    const id = nom === "yam1" ? await this.qui(jeton) : "";
    const { 0: client, 1: w } = new WebSocketPair();
    w.accept();
    const reponse = new Response(null, { status: 101, webSocket: client, headers: { "sec-websocket-protocol": "yam1" } });
    if (!id) { w.close(4002); return reponse; }
    const ban = await this.banni(id);
    if (ban) { w.send(JSON.stringify(await this.avis(id, ban))); w.close(4003); return reponse; }
    this.fermer(id, 4001); // le compte s'ouvre ici : l'autre appareil se referme
    const profil = await this.profil(id);
    // Deux demandes à la fois : la dernière arrivée reste.
    this.fermer(id, 4001);
    await this.charger();
    if (this.prises.has(id)) this.fermer(id, 4001);
    const ne = await this.dates(id); // relu en dernier : une correction faite pendant cette connexion compte
    if (this.prises.has(id)) this.fermer(id, 4001);
    if (ne.refus) { w.send(JSON.stringify({ e: "age", d: {} })); w.close(4005); return reponse; }
    const depuis = this.bannis.get(id); // banni pendant cette connexion
    if (depuis && (depuis.fin === 0 || depuis.fin > maintenant())) { w.send(JSON.stringify({ e: "banni", d: { ...depuis, appel: "", reponse: "" } })); w.close(4003); return reponse; }
    this.regles.connect(id, this.gardes.has(id) ? structuredClone(this.gardes.get(id)) : profil, false, ne.naissance);
    this.prises.set(id, w);
    let jetons = 40, quand = Date.now();
    w.addEventListener("message", (m) => {
      if (this.prises.get(id) !== w) return;
      const t = Date.now();
      jetons = Math.min(40, jetons + (t - quand) * 0.03);
      quand = t;
      if (typeof m.data !== "string" || m.data.length > 32768 || --jetons < 0) { this.fermer(id, 4008); return; }
      if (m.data === "p") { w.send("p"); return; }
      this.ctx.waitUntil(this.agir(id, w, m.data));
    });
    const fin = () => this.partir(id, w);
    w.addEventListener("close", fin);
    w.addEventListener("error", fin);
    this.horloge ??= setInterval(() => this.battre(), 1000);
    this.noter(this.db.prepare("UPDATE comptes SET vu = ? WHERE id = ?").bind(maintenant(), id));
    return reponse;
  }
  async agir(id, w, texte) {
    let m;
    try { m = JSON.parse(texte); } catch { return; }
    if (m === null || typeof m !== "object" || !Number.isInteger(m.i)) return;
    let r;
    try {
      if (typeof m.a === "string" && m.a.startsWith("yamin_")) r = await this.yamin.execute(id, m.a, m.p);
      else if (typeof m.a === "string" && m.a.startsWith("admin_")) r = await this.admin.execute(id, m.a, m.p);
      else {
        if (m.a === "travel") await this.hote(m.p?.room);
        else if (m.a === "place_view") await this.hote(m.p?.id);
        r = this.regles.execute(id, m.a, m.p);
      }
    }
    catch (e) { console.error(e.stack); r = { ok: false, error: "bad_request", data: {} }; }
    const corps = JSON.stringify({ i: m.i, r });
    // Un achat ou un gain n'est annoncé qu'une fois écrit dans la base.
    if (this.pressant) await this.ecrire();
    if (this.prises.get(id) === w) try { w.send(corps); } catch { /* fermée entre-temps */ }
  }
  partir(id, w) {
    if (this.prises.get(id) !== w) return;
    this.prises.delete(id);
    this.regles.disconnect(id);
    this.ctx.waitUntil(this.ecrire());
    if (!this.prises.size) { clearInterval(this.horloge); this.horloge = undefined; } // sans joueur, l'objet s'endort
  }
  battre() {
    try { this.regles.tick(1); } catch (e) { console.error(e.stack); }
    if (this.gardes.size || (this.lieux.size && ++this.repos >= 30)) { this.repos = 0; this.ctx.waitUntil(this.ecrire()); }
  }
}
