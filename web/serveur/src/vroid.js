// VRoid Hub, par son API officielle (version 11). Ce programme garde le secret de l'application et les jetons ; il ne voit jamais un modèle 3D :
// l'appareil reçoit une adresse temporaire et télécharge directement chez pixiv.
// Règles suivies : https://developer.vroid.com/en/api/ et https://vroid.pixiv.help/hc/en-us/articles/900000213643
const HUB = "https://hub.vroid.com", IMAGES = "vroid-hub.pximg.net", FICHIERS = "dzn1p4kfcvio2.cloudfront.net", VERSION = "11", PAGE = 20;
/** Adresse de retour enregistrée chez VRoid Hub, à la suite de celle du site. */
export const RETOUR = "/api/vroid/callback";
const ATTENTE = 600; // secondes pour terminer la connexion chez pixiv
const utf = new TextEncoder(), clair = new TextDecoder();
const b64 = (b) => btoa(String.fromCharCode(...new Uint8Array(b))), url64 = (b) => b64(b).replaceAll("+", "-").replaceAll("/", "_").replaceAll("=", "");
const octets = (t) => Uint8Array.from(atob(t), (c) => c.charCodeAt(0));
const hasard = (n) => url64(crypto.getRandomValues(new Uint8Array(n)));
const maintenant = () => Math.floor(Date.now() / 1000);
const texte = (v, n = 200) => (typeof v === "string" ? v.slice(0, n) : "");
export const numero = (v) => typeof v === "string" && /^[0-9]{1,24}$/.test(v);

/** Erreur à montrer. `expire` : il faut se reconnecter à VRoid Hub. */
export class Refus extends Error {
  constructor(message, status = 400, expire = false, detail = "") { super(message); Object.assign(this, { status, expire, detail }); }
}

const panne = (detail) => new Refus("VRoid Hub ne répond pas. Réessayez plus tard.", 502, false, detail);
/** Chemin sans numéro ni paramètre, pour le journal. */
const quoi = (chemin) => chemin.split("?")[0].replace(/\d+/g, "…");

// --- Conditions de l'auteur ---
const OUI = "Autorisé", NON = "Interdit", RIEN = "Non précisé";
const booleen = (v) => (v === true ? OUI : v === false ? NON : RIEN);
const parmi = (v, oui, non) => (oui.includes(v) ? OUI : non.includes(v) ? NON : RIEN);
const ancien = (v) => parmi(v, ["allow", "everyone", "profit"], ["disallow", "author"]);

/** Fiche courte d'un modèle : ce que le jeu affiche, et rien d'autre. Libellés : « Guidelines for Displaying Model Data Conditions of Use ». */
export function fiche(m, moi) {
  const auteur = m?.character?.user ?? {}, v = m?.latest_character_model_version ?? {}, un = v.vrm_meta ?? {}, l = m?.license ?? {}, a = m?.age_limit ?? {};
  const v1 = /^1/.test(v.spec_version ?? "") || (v.spec_version == null && un.avatarPermission !== undefined);
  let avatar, credit, conditions;
  if (v1) {
    avatar = parmi(un.avatarPermission, ["everyone"], ["onlySeparatelyLicensedPerson", "onlyAuthor"]);
    credit = un.creditNotation;
    const c = un.commercialUsage;
    conditions = [
      ["Utilisation comme avatar", avatar],
      ["Expressions violentes", booleen(un.allowExcessivelyViolentUsage)],
      ["Expressions sexuelles", booleen(un.allowExcessivelySexualUsage)],
      ["Usage religieux ou politique", booleen(un.allowPoliticalOrReligiousUsage)],
      ["Usage antisocial ou haineux", booleen(un.allowAntisocialOrHateUsage)],
      ["Usage commercial par une entreprise", parmi(c, ["corporation"], ["personalProfit", "personalNonProfit"])],
      ["Usage commercial par un particulier", parmi(c, ["corporation", "personalProfit"], ["personalNonProfit"])],
      ["Redistribution", booleen(un.allowRedistribution)],
      ["Modification", parmi(un.modification, ["allowModification", "allowModificationRedistribution"], ["prohibited"])],
      ["Redistribution après modification", parmi(un.modification, ["allowModificationRedistribution"], ["allowModification", "prohibited"])],
    ];
  } else {
    avatar = ancien(l.characterization_allowed_user);
    credit = l.credit;
    conditions = [
      ["Utilisation comme avatar", avatar],
      ["Expressions violentes", ancien(l.violent_expression)],
      ["Expressions sexuelles", ancien(l.sexual_expression)],
      ["Usage commercial par une entreprise", ancien(l.corporate_commercial_use)],
      ["Usage commercial par un particulier", l.personal_commercial_use === "nonprofit" ? "Autorisé sans but lucratif seulement" : ancien(l.personal_commercial_use)],
      ["Redistribution", ancien(l.redistribution)],
      ["Modification", ancien(l.modification)],
    ];
  }
  const facultatif = credit === "unnecessary";
  conditions.push(["Mention de l'auteur", facultatif ? "Facultatif" : ["required", "necessary"].includes(credit) ? "Obligatoire" : "Non précisé (affichée par YAM World)"]);
  const p = m?.portrait_image ?? {}, id = String(m?.id ?? ""), perso = String(m?.character?.id ?? "");
  return {
    id, nom: texte(m?.name, 80) || texte(m?.character?.name, 80), auteur: texte(auteur.name, 80), format: v1 ? "VRM 1.0" : "VRM 0.x",
    image: texte(p.sq300?.url ?? p.original?.url, 400), page: numero(id) && numero(perso) ? `${HUB}/en/characters/${perso}/models/${id}` : HUB + "/en",
    mien: moi !== "" && String(auteur.id ?? "") === moi, adulte: !!(a.is_r18 || a.is_r15 || a.is_adult),
    // Une application pas encore approuvée par pixiv ne reçoit que les modèles dont le téléchargement est permis.
    partage: m?.is_downloadable === true && v.is_vendor_forbidden_use_by_others !== true,
    avatar: avatar === OUI ? "ok" : avatar === NON ? "ng" : "", credit: !facultatif, conditions,
    triangles: Math.max(0, Math.trunc(+v.triangle_count) || 0), poids: Math.max(0, Math.trunc(+v.original_file_size) || 0),
  };
}

/** "" si la personne peut porter ce modèle, sinon la raison. */
export const interdit = (f) =>
  f.adulte ? "Cet avatar est réservé à un public plus âgé. YAM World ne l'utilise pas." : f.mien ? "" : !f.partage ? "Son auteur ne le partage pas avec les applications." : f.avatar !== "ok" ? "Son auteur n'autorise pas les autres personnes à le porter comme avatar." : "";

export class Vroid {
  /** fondateur(compte) : est-ce le compte ADMIN ? */
  constructor({ db, env, fondateur }) {
    Object.assign(this, { db, env, fondateur });
    this.tours = new Map(); // compte -> renouvellement en cours
  }
  get hub() { return this.env.VROID_HUB || HUB; } // VROID_HUB : faux VRoid Hub des essais
  get identifiant() { return (this.env.VROID_CLIENT_ID ?? "").trim(); }
  get secret() { return (this.env.VROID_CLIENT_SECRET ?? "").trim(); }
  /** Fermé tant que les secrets manquent. Sans VROID_OUVERT = "oui" (à mettre après l'accord de pixiv), seul le compte fondateur peut l'essayer. */
  ouvert(id) { return this.identifiant !== "" && this.secret !== "" && ((this.env.VROID_OUVERT ?? "").trim() === "oui" || this.fondateur(id)); }

  // --- Chiffrement des jetons : AES-GCM, clé tirée du secret, liée au compte ---
  cle() {
    if (this.secretDeCle !== this.secret) {
      this.secretDeCle = this.secret;
      this.cleFaite = crypto.subtle.importKey("raw", utf.encode(this.secret), "HKDF", false, ["deriveKey"]).then((k) =>
        crypto.subtle.deriveKey({ name: "HKDF", hash: "SHA-256", salt: utf.encode("yam-world"), info: utf.encode("vroid-jetons-1") }, k, { name: "AES-GCM", length: 256 }, false, ["encrypt", "decrypt"]));
    }
    return this.cleFaite;
  }
  async fermer(id, objet) {
    const iv = crypto.getRandomValues(new Uint8Array(12));
    return b64(iv) + "." + b64(await crypto.subtle.encrypt({ name: "AES-GCM", iv, additionalData: utf.encode(id) }, await this.cle(), utf.encode(JSON.stringify(objet))));
  }
  async ouvrir(id, t) {
    try {
      const [iv, c] = t.split(".").map(octets);
      return JSON.parse(clair.decode(await crypto.subtle.decrypt({ name: "AES-GCM", iv, additionalData: utf.encode(id) }, await this.cle(), c)));
    } catch { return null; } // secret changé : la personne se reconnecte
  }

  // --- Demandes à pixiv ---
  async appel(chemin, o = {}) {
    let r;
    try { r = await fetch(this.hub + chemin, { redirect: "manual", signal: AbortSignal.timeout(12000), ...o, headers: { "X-Api-Version": VERSION, accept: "application/json", ...o.headers } }); }
    catch (e) { throw panne(`${quoi(chemin)} : ${e?.name === "TimeoutError" ? "trop long" : "injoignable"}`); }
    return r;
  }
  async oauth(chemin, champs) {
    return this.appel(chemin, { method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" }, body: new URLSearchParams({ client_id: this.identifiant, client_secret: this.secret, ...champs }).toString() });
  }
  async jetons(champs) {
    const r = await this.oauth("/oauth/token", champs);
    const j = r.ok ? await r.json().catch(() => null) : null;
    if (r.status === 429 || r.status >= 500) throw new Refus("VRoid Hub ne répond pas. Réessayez plus tard.", 502);
    if (typeof j?.access_token !== "string") throw new Refus("La connexion à VRoid Hub n'a pas abouti. Recommencez.", 401, true);
    return { a: j.access_token, r: typeof j.refresh_token === "string" ? j.refresh_token : champs.refresh_token ?? "", fin: maintenant() + (Number.isFinite(j.expires_in) ? j.expires_in : 3600) };
  }

  ligne(id) { return this.db.prepare("SELECT * FROM vroid WHERE compte = ?").bind(id).first(); }
  /** Jeton valable. Deux demandes en même temps partagent le même renouvellement : l'ancien jeton ne sert qu'une fois. */
  async acces(id, refuse = "") {
    const bon = (j) => j.a !== refuse && j.fin - 60 > maintenant(), j = await this.garde(id);
    if (bon(j)) return j.a;
    if (!this.tours.has(id)) this.tours.set(id, this.renouveler(id, bon).finally(() => this.tours.delete(id)));
    return this.tours.get(id);
  }
  async garde(id) {
    const l = await this.ligne(id), j = l && (await this.ouvrir(id, l.jetons));
    if (!j) throw new Refus("Connectez-vous à VRoid Hub.", 401, true);
    return j;
  }
  async renouveler(id, bon) {
    const j = await this.garde(id); // relu ici : un autre appel a pu le renouveler juste avant
    if (bon(j)) return j.a;
    try {
      if (!j.r) throw new Refus("La connexion à VRoid Hub a expiré. Reconnectez-vous.", 401, true);
      const n = await this.jetons({ grant_type: "refresh_token", refresh_token: j.r });
      await this.db.prepare("UPDATE vroid SET jetons = ?, maj = ? WHERE compte = ?").bind(await this.fermer(id, n), maintenant(), id).run();
      return n.a;
    } catch (e) {
      if (!(e instanceof Refus) || !e.expire) throw e;
      await this.db.prepare("DELETE FROM vroid WHERE compte = ?").bind(id).run();
      throw new Refus("La connexion à VRoid Hub a expiré. Reconnectez-vous.", 401, true);
    }
  }
  /** Appelle l'API au nom de la personne. Un jeton refusé est renouvelé une fois. */
  async api(id, chemin, o = {}) {
    for (let k = 0, a = ""; ; k++) {
      a = await this.acces(id, a);
      const r = await this.appel(chemin, { ...o, headers: { ...o.headers, authorization: "Bearer " + a } });
      if (r.status === 401 && k === 0) continue;
      if (r.status === 401) { await this.db.prepare("DELETE FROM vroid WHERE compte = ?").bind(id).run(); throw new Refus("La connexion à VRoid Hub a expiré. Reconnectez-vous.", 401, true); }
      if (r.status === 403) throw new Refus("VRoid Hub n'autorise pas cet avatar dans YAM World.", 403);
      if (r.status === 404) throw new Refus("Cet avatar n'est plus disponible sur VRoid Hub.", 404);
      if (r.status === 429) throw new Refus("VRoid Hub reçoit trop de demandes. Réessayez dans quelques minutes.", 429);
      if (r.status >= 400) throw panne(`${quoi(chemin)} : réponse ${r.status} ${/^[A-Z_]{3,60}$/.exec((await r.json().catch(() => null))?.error?.code ?? "")?.[0] ?? ""}`);
      return r;
    }
  }
  async lire(id, chemin, o) {
    const j = await (await this.api(id, chemin, o)).json().catch(() => null);
    if (!j || typeof j !== "object") throw panne(`${quoi(chemin)} : réponse illisible`);
    return j;
  }

  // --- Ce que le jeu demande ---
  async execute(id, quoi, p, origine) {
    try { return await this.faire(id, quoi, p, origine); }
    catch (e) {
      // La cause technique, sans adresse ni jeton : au journal, et au compte fondateur seulement.
      if (e instanceof Refus && e.detail) { console.error("VRoid Hub :", e.detail); if (this.fondateur(id)) e.message += ` (${e.detail.trim()})`; }
      throw e;
    }
  }
  async faire(id, quoi, p, origine) {
    if (quoi === "etat") {
      const l = this.ouvert(id) ? await this.ligne(id) : null;
      return { ouvert: this.ouvert(id), lie: !!l, nom: l?.nom ?? "", choix: l?.choix ?? "" };
    }
    if (quoi === "quitter") { await this.oublier(id); return {}; } // toujours possible, même fermé
    if (!this.ouvert(id)) throw new Refus("La connexion à VRoid Hub n'est pas encore ouverte.", 403);
    switch (quoi) {
      case "depart": return this.depart(id, origine, p.app === true);
      case "retour": return this.retour(id, p, origine);
      case "liste": return this.liste(id, p);
      case "modele": return { modele: await this.modele(id, p.id) };
      case "telecharger": return this.telecharger(id, p.id);
      case "choisir": return this.choisir(id, p.id);
      default: throw new Refus("Demande inconnue.", 404);
    }
  }

  /** Le vérificateur PKCE reste ici : l'adresse donnée au navigateur ne contient aucun secret. */
  async depart(id, origine, app) {
    const etat = (app ? "m" : "w") + hasard(24), verif = hasard(48);
    await this.db.prepare("INSERT INTO vroid_attentes VALUES (?1, ?2, ?3, ?4) ON CONFLICT (compte) DO UPDATE SET etat = ?2, verif = ?3, fin = ?4").bind(id, etat, await this.fermer(id, verif), maintenant() + ATTENTE).run();
    const q = new URLSearchParams({ response_type: "code", client_id: this.identifiant, redirect_uri: origine + RETOUR, scope: "default", state: etat, code_challenge: url64(await crypto.subtle.digest("SHA-256", utf.encode(verif))), code_challenge_method: "S256" });
    return { url: `${this.hub}/oauth/authorize?${q}` };
  }
  /** La réponse ne vaut que pour le compte YAM World qui a commencé : personne ne peut relier son VRoid Hub au compte d'un autre. */
  async retour(id, { code, etat }, origine) {
    if (typeof code !== "string" || !/^[\w.~-]{4,512}$/.test(code) || typeof etat !== "string") throw new Refus("Ce code n'est pas valable.");
    const verif = await this.db.prepare("DELETE FROM vroid_attentes WHERE compte = ? AND etat = ? AND fin > ? RETURNING verif").bind(id, etat, maintenant()).first("verif");
    const v = verif && (await this.ouvrir(id, verif));
    if (!v) throw new Refus("Cette connexion a expiré. Recommencez.", 400);
    const j = await this.jetons({ grant_type: "authorization_code", code, redirect_uri: origine + RETOUR, code_verifier: v });
    const r = await this.appel("/api/account", { headers: { authorization: "Bearer " + j.a } });
    const u = r.ok ? (await r.json().catch(() => null))?.data?.user_detail?.user : null;
    if (u?.id === undefined) { await this.revoquer(j.a); throw new Refus("La connexion à VRoid Hub n'a pas abouti. Recommencez.", 502); }
    const avant = await this.ligne(id), hub = String(u.id), nom = texte(u.name, 80) || "Compte pixiv";
    const ancien = avant && (await this.ouvrir(id, avant.jetons));
    await this.db.prepare("INSERT INTO vroid VALUES (?1, ?2, ?3, ?4, ?5, ?6) ON CONFLICT (compte) DO UPDATE SET hub = ?2, nom = ?3, jetons = ?4, choix = ?5, maj = ?6").bind(id, hub, nom, await this.fermer(id, j), avant?.hub === hub ? avant.choix : "", maintenant()).run();
    if (ancien) await this.revoquer(ancien.a);
    return { nom, choix: avant?.hub === hub ? avant.choix : "" };
  }
  async liste(id, { liste, suite }) {
    if (!["miens", "aimes"].includes(liste) || !(suite === "" || numero(suite))) throw new Refus("Demande illisible.");
    const l = await this.ligne(id), q = new URLSearchParams({ count: String(PAGE), ...(suite && { max_id: suite }) });
    if (liste === "miens") q.set("publication", "all");
    else for (const [k, v] of Object.entries({ application_id: this.identifiant, is_downloadable: "true", characterization_allowed_user: "everyone" })) q.set(k, v);
    const j = await this.lire(id, (liste === "miens" ? "/api/account/character_models?" : "/api/hearts?") + q);
    const href = j._links?.next?.href;
    let apres = "";
    if (typeof href === "string" && href) try { const m = new URL(href, HUB).searchParams.get("max_id"); if (numero(m) && m !== suite) apres = m; } catch { /* dernière page */ }
    return { modeles: (Array.isArray(j.data) ? j.data : []).slice(0, 100).map((m) => fiche(m, l?.hub ?? "")), suite: apres };
  }
  async modele(id, n) {
    if (!numero(n)) throw new Refus("Cet avatar n'est plus disponible sur VRoid Hub.", 404);
    const l = await this.ligne(id), j = await this.lire(id, "/api/character_models/" + n);
    const f = fiche(j.data?.character_model, l?.hub ?? "");
    if (f.id !== n) throw new Refus("Cet avatar n'est plus disponible sur VRoid Hub.", 404);
    return f;
  }
  /** Les droits sont relus chez pixiv à chaque téléchargement. Rend une adresse temporaire : le fichier ne passe pas par ici. */
  async telecharger(id, n) {
    const f = await this.modele(id, n), non = interdit(f);
    if (non) throw new Refus(non, 403);
    const d = (await this.lire(id, "/api/download_licenses", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ character_model_id: n }) })).data;
    if (!numero(String(d?.id ?? "")) && !/^[\w-]{1,64}$/.test(String(d?.id ?? ""))) throw new Refus("VRoid Hub n'autorise pas cet avatar dans YAM World.", 403);
    // Mêmes en-têtes que l'exemple officiel de pixiv. Un détour par VRoid Hub lui-même est suivi, trois fois au plus.
    let chemin = `/api/download_licenses/${d.id}/download`;
    for (let k = 0; k < 3; k++) {
      const r = await this.api(id, chemin, { headers: { accept: "*/*", "accept-encoding": "gzip" } }), lieu = r.headers.get("location");
      if (r.status < 300 || !lieu) throw panne(`téléchargement : réponse ${r.status} sans adresse`);
      let x;
      try { x = new URL(lieu, this.hub); } catch { throw panne("téléchargement : adresse illisible"); }
      if (this.sure(x)) return { modele: f, url: x.href };
      if (x.origin !== new URL(this.hub).origin) throw panne(`téléchargement : hôte inattendu ${x.host}`);
      chemin = x.pathname + x.search;
    }
    throw panne("téléchargement : trop de détours");
  }
  /** Seule une adresse de stockage de pixiv est donnée au jeu : AWS S3, d'après sa documentation, ou sa distribution CloudFront, observée le 29/12/2026. */
  sure(x) {
    if (this.env.VROID_HUB && x.origin === new URL(this.env.VROID_HUB).origin) return x.pathname.startsWith("/stockage/");
    return x.protocol === "https:" && (x.host === FICHIERS || x.hostname.endsWith(".amazonaws.com")) && !x.username && !x.port;
  }
  async choisir(id, n) {
    if (n !== "") { const non = interdit(await this.modele(id, n)); if (non) throw new Refus(non, 403); }
    await this.db.prepare("UPDATE vroid SET choix = ?, maj = ? WHERE compte = ?").bind(n, maintenant(), id).run();
    return { choix: n };
  }
  /** Vignette pour le navigateur : pixiv n'autorise pas sa lecture directe par une page. Rien n'est gardé ici. */
  async image(id, u) {
    let x;
    try { x = new URL(u); } catch { throw new Refus("Image introuvable.", 404); }
    const essai = this.env.VROID_HUB && x.origin === new URL(this.env.VROID_HUB).origin;
    if (!this.ouvert(id) || !(await this.ligne(id)) || (!essai && (x.protocol !== "https:" || x.host !== IMAGES || x.username))) throw new Refus("Image introuvable.", 404);
    const r = await fetch(x, { redirect: "manual", signal: AbortSignal.timeout(10000) }).catch(() => null), type = r?.headers.get("content-type") ?? "";
    if (!r?.ok || !/^image\/(png|jpeg)$/.test(type) || +(r.headers.get("content-length") ?? 0) > 2e6) throw new Refus("Image introuvable.", 404);
    return { corps: r.body, type };
  }

  // --- Fin ---
  async revoquer(a) { try { await this.oauth("/oauth/revoke", { token: a }); } catch { /* le jeton expirera seul */ } }
  /** Déconnexion ou suppression du compte : le jeton est révoqué chez pixiv et tout est effacé ici. */
  async oublier(id) {
    const l = await this.ligne(id), j = l && this.secret !== "" && (await this.ouvrir(id, l.jetons));
    await this.db.batch([this.db.prepare("DELETE FROM vroid WHERE compte = ?").bind(id), this.db.prepare("DELETE FROM vroid_attentes WHERE compte = ?").bind(id)]);
    if (j) await this.revoquer(j.a);
  }
  async donnees(id) { const l = await this.ligne(id); return l ? { compte: l.nom, avatar: l.choix } : null; }
}
