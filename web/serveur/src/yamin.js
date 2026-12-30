// YAMIN : profils, amis, fil, messages, avis et photos. Chaque action arrive par la liaison du jeu, donc d'un compte déjà reconnu.
// Le serveur décide de tout ce qui se voit : blocage, confidentialité, chat guidé et modération passent avant l'affichage.
import { D, Cars, has } from "./catalogue.js";
import { M, readPlace, vipOn } from "./modules.js";
import * as F from "./filtre.js";
import { lire } from "./jpeg.js";
import { tranche, ecrit, correspond } from "./ages.js";

export const REACTIONS = ["coeur", "rire", "bravo", "wow", "soutien"], STATUTS = ["en_ligne", "absent", "occupe", "invisible"], BANNIERES = 15; // les trois dernières sont réservées aux membres YVIP
const PAGE = 15, PHOTOS = 60, TEXTE = 400, BIO = 160, BILLET = 180, SEUIL = 3, JOUR = 86400;
const oui = (data = {}) => ({ ok: true, error: "", data });
const non = (error) => ({ ok: false, error, data: {} });
const hex = (n) => [...crypto.getRandomValues(new Uint8Array(n))].map((b) => b.toString(16).padStart(2, "0")).join("");
const paire = (a, b) => (a < b ? a + b : b + a);
const cherchable = (nom) => nom.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();

/** Champs exacts de chaque action : i entier, s texte, b booléen. */
const FORMES = Object.fromEntries(Object.entries({
  nombre: "", profil: "id:s", regler: "bio:s banniere:i statut:s trouvable:b demandes:b rejoindre:b profil:s",
  amis: "", chercher: "nom:s", demander: "id:s", repondre: "id:s oui:b", retirer: "id:s", proche: "id:s oui:b", bloquer: "id:s", rejoindre: "id:s",
  fil: "genre:s avant:i", publier: "texte:s photo:s partage:i visible:s", effacer: "genre:s id:i", reagir: "id:i genre:s", commentaires: "id:i", commenter: "id:i texte:s",
  conversations: "", messages: "id:s avant:i", ecrire: "id:s texte:s", avis: "", signaler: "genre:s id:s raison:s",
  liens: "", lier: "id:s genre:s", lien_repondre: "id:s oui:b", delier: "id:s", liens_voir: "qui:s", inviter: "id:s", bloques: "",
  billet: "", album: "", ranger: "id:s album:s", jeter: "id:s",
}).map(([k, s]) => [k, s.split(" ").filter(Boolean).map((f) => f.split(":"))]));
export const juste = (p, forme) => p !== null && typeof p === "object" && !Array.isArray(p) && Object.keys(p).length === forme.length && forme.every(([k, t]) => has(p, k) && (t === "i" ? Number.isInteger(p[k]) && p[k] >= 0 && p[k] < 2 ** 53 : t === "b" ? typeof p[k] === "boolean" : typeof p[k] === "string" && p[k].length <= 1000));

export class Yamin {
  /** regles : les séances du jeu ; dire(id, message) ; signaler(par, compte, détail) ; photos() rend l'objet durable des images. */
  constructor({ db, regles, present, dire, signaler, photos, clock = () => Math.floor(Date.now() / 1000) }) {
    Object.assign(this, { db, regles, present, dire, noter: signaler, photos, clock });
    this.fiches = new Map();
    this.billets = new Map();
    this.derniers = new Map();
  }
  tout(sql, ...a) { return this.db.prepare(sql).bind(...a).all().then((r) => r.results); }
  un(sql, ...a) { return this.db.prepare(sql).bind(...a).first(); }
  faire(sql, ...a) { return this.db.prepare(sql).bind(...a).run(); }

  async execute(id, action, p) {
    const s = this.regles.sessions.get(id), nom = action.slice(6);
    if (!s) return non("no_session");
    if (!has(FORMES, nom) || !juste(p, FORMES[nom])) return non("bad_request");
    if (!s.limiter.allow(action, this.regles.now())) return non("too_fast");
    if (s.name === "") return non("no_profile");
    await this.ficher(s);
    return this[nom](s, p);
  }

  // --- Protection selon l'âge ---
  /** Tranche d'âge d'une personne présente ou absente. */
  async age(id) { const s = this.regles.sessions.get(id); return s ? this.regles.ageOf(s) : tranche((await this.un("SELECT naissance FROM ages WHERE compte = ?", id))?.naissance, this.clock()); }
  /** Après une déclaration ou une correction : ce qui n'est plus permis disparaît des compteurs et des liens. */
  async vieillir(id) {
    const a = await this.age(id);
    if (a === "adulte") return;
    const couples = Object.keys(M.LINKS).filter((k) => M.LINKS[k].adult);
    await this.db.batch([
      ...couples.flatMap((k) => [this.db.prepare("DELETE FROM yamin_liens WHERE genre = ?2 AND (compte = ?1 OR autre = ?1)").bind(id, k), this.db.prepare("DELETE FROM yamin_lien_demandes WHERE genre = ?2 AND (de = ?1 OR vers = ?1)").bind(id, k)]),
      this.db.prepare("UPDATE yamin_messages SET lu = 1 WHERE lu = 0 AND (vers = ?1 OR de = ?1)").bind(id),
    ]);
    if (!ecrit(a)) await this.faire("UPDATE yamin SET bio = '' WHERE compte = ?", id);
  }

  // --- Profils ---
  /** Reporte ici ce que le jeu sait déjà : nom, tenue, niveau et chat guidé. */
  async ficher(s) {
    const p = s.profile, points = 10 * p.gift_days.length + 2 * (p.wear.length + p.moves.length + Math.max(0, Object.keys(p.garage.cars).length - 1)) + Object.keys(p.furniture).length;
    const l = [s.name, JSON.stringify(p.look), points, p.guided ? 1 : 0, vipOn(p, this.regles.now()) ? p.vip.until : 0, p.vip.card], cle = l.join("\n");
    if (this.fiches.get(s.pid) === cle) return;
    await this.faire("INSERT INTO yamin (compte, nom, cherche, visage, points, guide, vip, carte) VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8) ON CONFLICT (compte) DO UPDATE SET nom = ?2, cherche = ?3, visage = ?4, points = ?5, guide = ?6, vip = ?7, carte = ?8", s.pid, l[0], cherchable(l[0]), l[1], l[2], l[3], l[4], l[5]);
    this.fiches.set(s.pid, cle);
  }
  presence(f) { return f.statut === "invisible" || !this.present(f.compte) ? "hors_ligne" : f.statut; }
  carte(f) { return { id: f.compte, nom: f.nom, visage: JSON.parse(f.visage || "{}"), niveau: 1 + Math.floor(Math.sqrt(f.points / 10)), presence: this.presence(f), vip: this.vip(f), role: this.regles.isAdmin(f.compte) ? "admin" : this.vip(f) ? "yvip" : "normal" }; }
  vip(f) { return f.vip > this.clock() || this.regles.isAdmin(f.compte); }
  fiche(id) { return this.un("SELECT * FROM yamin WHERE compte = ?", id); }
  async separes(a, b) { return !!(await this.un("SELECT 1 AS x FROM yamin_blocages WHERE (compte = ?1 AND autre = ?2) OR (compte = ?2 AND autre = ?1)", a, b)); }
  async lies(a, b) { return !!(await this.un("SELECT 1 AS x FROM yamin_amis WHERE compte = ? AND ami = ?", a, b)); }
  /** Fiche d'une autre personne. Un blocage ou un compte absent donnent la même réponse. */
  async autre(s, id) {
    const f = id === s.pid ? null : await this.fiche(id);
    return f && !(await this.separes(s.pid, id)) && !(await this.un("SELECT 1 AS x FROM bannissements WHERE compte = ? AND (fin = 0 OR fin > ?)", id, this.clock())) ? f : null;
  }

  async profil(s, { id }) {
    const moi = id === "" || id === s.pid, f = moi ? await this.fiche(s.pid) : await this.autre(s, id);
    if (!f) return non("yamin_absent");
    const ami = !moi && (await this.lies(s.pid, id)), ouvert = moi || ami || f.profil === "tous";
    const d = { ...this.carte(f), banniere: f.banniere, moi, ami, ouvert, bio: ouvert ? f.bio : "", carte: this.vip(f) ? f.carte : "", jours: f.vip > this.clock() && moi ? Math.ceil((f.vip - this.clock()) / JOUR) : 0 };
    if (moi) Object.assign(d, { statut: f.statut, trouvable: !!f.trouvable, demandes: !!f.demandes, rejoindre: !!f.rejoindre, profil: f.profil, points: f.points });
    else {
      const dem = await this.tout("SELECT de FROM yamin_demandes WHERE (vers = ?1 AND de = ?2) OR (vers = ?2 AND de = ?1)", s.pid, id);
      Object.assign(d, { demande: dem.some((x) => x.de === id) ? "recue" : dem.length ? "envoyee" : "", proche: ami && !!(await this.un("SELECT proche FROM yamin_amis WHERE compte = ? AND ami = ?", s.pid, id)).proche, rejoindre: ami && !!f.rejoindre && ["en_ligne", "absent"].includes(this.presence(f)) });
    }
    if (ouvert) d.publications = (await this.un("SELECT count(*) AS n FROM yamin_publications WHERE compte = ? AND cache = 0", f.compte)).n;
    d.liens = moi || (ouvert && (f.liens === "tous" || (f.liens === "amis" && ami))) ? (await this.tout("SELECT y.*, l.genre FROM yamin_liens l JOIN yamin y ON y.compte = l.autre WHERE l.compte = ?1 AND (?2 = 1 OR y.liens <> 'personne') AND NOT EXISTS (SELECT 1 FROM yamin_blocages b WHERE (b.compte = ?3 AND b.autre = y.compte) OR (b.compte = y.compte AND b.autre = ?3)) ORDER BY l.t LIMIT 30", f.compte, +moi, s.pid)).filter((x) => !M.LINKS[x.genre]?.adult || this.regles.ageOf(s) === "adulte").map((x) => ({ id: x.compte, nom: x.nom, genre: x.genre })) : [];
    d.amis = ouvert ? (await this.un("SELECT count(*) AS n FROM yamin_amis WHERE compte = ?", f.compte)).n : 0;
    return oui(d);
  }
  async regler(s, p) {
    if (p.banniere >= 12 && !vipOn(s.profile, this.regles.now())) return non("vip_only");
    if (!STATUTS.includes(p.statut) || p.banniere >= BANNIERES || !["tous", "amis"].includes(p.profil)) return non("bad_request");
    const avant = (await this.fiche(s.pid)).bio, muet = this.regles.silence(s), bio = p.bio.trim() === "" || p.bio === avant ? { text: p.bio.trim() } : muet ? { error: muet } : this.regles.vet(s, p.bio, BIO);
    if (bio.error) return non(bio.error);
    await this.faire("UPDATE yamin SET bio = ?, banniere = ?, statut = ?, trouvable = ?, demandes = ?, rejoindre = ?, profil = ? WHERE compte = ?", bio.text, p.banniere, p.statut, +p.trouvable, +p.demandes, +p.rejoindre, p.profil, s.pid);
    return oui();
  }

  // --- Amis ---
  async amis(s) {
    const l = await this.tout("SELECT y.*, a.proche FROM yamin_amis a JOIN yamin y ON y.compte = a.ami WHERE a.compte = ? ORDER BY a.proche DESC, y.cherche LIMIT 300", s.pid);
    const recues = await this.tout("SELECT y.* FROM yamin_demandes d JOIN yamin y ON y.compte = d.de WHERE d.vers = ? ORDER BY d.t DESC LIMIT 100", s.pid);
    const envoyees = await this.tout("SELECT y.* FROM yamin_demandes d JOIN yamin y ON y.compte = d.vers WHERE d.de = ? ORDER BY d.t DESC LIMIT 100", s.pid);
    return oui({ amis: l.map((f) => ({ ...this.carte(f), proche: !!f.proche, rejoindre: !!f.rejoindre && ["en_ligne", "absent"].includes(this.presence(f)) })), recues: recues.map((f) => this.carte(f)), envoyees: envoyees.map((f) => ({ ...this.carte(f), presence: "" })) });
  }
  async chercher(s, { nom }) {
    const c = cherchable(F.clean(nom));
    if (c.length < 3) return non("yamin_court");
    const l = await this.tout("SELECT * FROM yamin y WHERE cherche >= ?1 AND cherche < ?2 AND trouvable = 1 AND compte <> ?3 AND NOT EXISTS (SELECT 1 FROM yamin_blocages b WHERE (b.compte = ?3 AND b.autre = y.compte) OR (b.compte = y.compte AND b.autre = ?3)) ORDER BY cherche LIMIT 20", c, c + "\uffff", s.pid);
    return oui({ gens: l.map((f) => ({ ...this.carte(f), presence: "" })) });
  }
  async demander(s, { id }) {
    const f = await this.autre(s, id);
    if (!f) return non("yamin_absent");
    if (await this.lies(s.pid, id)) return non("yamin_deja");
    if (await this.un("SELECT 1 AS x FROM yamin_demandes WHERE vers = ? AND de = ?", s.pid, id)) return this.repondre(s, { id, oui: true }); // les deux se sont demandés
    if (!f.demandes) return non("yamin_ferme");
    if ((await this.un("SELECT count(*) AS n FROM yamin_demandes WHERE de = ?", s.pid)).n >= 50) return non("too_many");
    const r = await this.faire("INSERT OR IGNORE INTO yamin_demandes VALUES (?, ?, ?)", s.pid, id, this.clock());
    if (r.meta.changes) await this.aviser(id, "demande", s);
    return oui();
  }
  async repondre(s, p) {
    const r = await this.faire("DELETE FROM yamin_demandes WHERE vers = ? AND de = ?", s.pid, p.id);
    if (!r.meta.changes) return non("gone");
    if (!p.oui) return oui();
    for (const x of [s.pid, p.id]) if ((await this.un("SELECT count(*) AS n FROM yamin_amis WHERE compte = ?", x)).n >= 300) return non("too_many");
    const t = this.clock();
    await this.db.batch([[s.pid, p.id], [p.id, s.pid]].map(([a, b]) => this.db.prepare("INSERT OR IGNORE INTO yamin_amis VALUES (?, ?, 0, ?)").bind(a, b, t)));
    await this.aviser(p.id, "ami", s);
    return oui();
  }
  async rompre(a, b) {
    await this.db.batch([
      this.db.prepare("DELETE FROM yamin_amis WHERE (compte = ?1 AND ami = ?2) OR (compte = ?2 AND ami = ?1)").bind(a, b),
      ...["yamin_demandes", "yamin_lien_demandes"].map((t) => this.db.prepare(`DELETE FROM ${t} WHERE (de = ?1 AND vers = ?2) OR (de = ?2 AND vers = ?1)`).bind(a, b)),
      this.db.prepare("DELETE FROM yamin_liens WHERE (compte = ?1 AND autre = ?2) OR (compte = ?2 AND autre = ?1)").bind(a, b),
    ]);
  }
  async retirer(s, { id }) { await this.rompre(s.pid, id); return oui(); }
  async proche(s, p) { return (await this.faire("UPDATE yamin_amis SET proche = ? WHERE compte = ? AND ami = ?", +p.oui, s.pid, p.id)).meta.changes ? oui() : non("bad_request"); }
  async bloquer(s, { id }) {
    const f = id === s.pid ? null : await this.fiche(id);
    return f ? this.regles.block(s, { id }, f.nom) : non("bad_request");
  }
  /** Le jeu annonce chaque blocage, d'où qu'il vienne. */
  async blocage(a, b, mis) {
    if (!mis) { await this.faire("DELETE FROM yamin_blocages WHERE compte = ? AND autre = ?", a, b); return; }
    await this.faire("INSERT OR IGNORE INTO yamin_blocages VALUES (?, ?)", a, b);
    await this.rompre(a, b);
    await this.faire("DELETE FROM yamin_avis WHERE (compte = ?1 AND de = ?2) OR (compte = ?2 AND de = ?1)", a, b);
  }
  async rejoindre(s, { id }) {
    const f = (await this.lies(s.pid, id)) ? await this.autre(s, id) : null, o = this.regles.sessions.get(id);
    if (!f || !f.rejoindre || !o || !o.room || !["en_ligne", "absent"].includes(this.presence(f))) return non("yamin_occupe");
    const chez = readPlace(o.room)?.owner;
    if (chez && chez !== id && chez !== s.pid) return non("yamin_occupe"); // chez quelqu'un d'autre : ce n'est pas à lui d'inviter
    return oui({ lieu: o.room });
  }

  /** Invite un ami présent là où l'on est. Rien ne le déplace : il choisit de venir ou non. */
  async inviter(s, { id }) {
    const f = (await this.lies(s.pid, id)) ? await this.autre(s, id) : null, chez = readPlace(s.room);
    if (!f || !["en_ligne", "absent"].includes(this.presence(f)) || (chez && chez.owner !== s.pid)) return non("yamin_occupe");
    this.dire(id, { e: "yamin", d: { genre: "invitation", id: s.pid, nom: s.name, lieu: s.room, ou: this.regles.placeView(s.room, s)?.name ?? "" } });
    return oui();
  }
  async bloques(s) { return oui({ gens: (await this.tout("SELECT y.* FROM yamin_blocages b JOIN yamin y ON y.compte = b.autre WHERE b.compte = ? ORDER BY y.cherche LIMIT 200", s.pid)).map((f) => ({ ...this.carte(f), presence: "" })) }); }

  // --- YAM Links : chaque lien demande l'accord des deux, et chacun peut le défaire seul ---
  async liens(s) {
    const lire = (sql) => this.tout(sql, s.pid), carte = (f) => ({ ...this.carte(f), genre: f.genre, t: f.t });
    return oui({
      liens: (await lire("SELECT y.*, l.genre, l.t FROM yamin_liens l JOIN yamin y ON y.compte = l.autre WHERE l.compte = ? ORDER BY l.t")).map(carte),
      recues: (await lire("SELECT y.*, d.genre, d.t FROM yamin_lien_demandes d JOIN yamin y ON y.compte = d.de WHERE d.vers = ? ORDER BY d.t DESC LIMIT 100")).map(carte),
      envoyees: (await lire("SELECT y.*, d.genre, d.t FROM yamin_lien_demandes d JOIN yamin y ON y.compte = d.vers WHERE d.de = ? ORDER BY d.t DESC LIMIT 100")).map((f) => ({ ...carte(f), presence: "" })),
      voir: (await this.fiche(s.pid)).liens,
    });
  }
  async plein(genre, ...l) { for (const x of l) if ((await this.un("SELECT count(*) AS n FROM yamin_liens WHERE compte = ? AND genre = ?", x, genre)).n >= M.LINKS[genre].max) return true; return false; }
  async lier(s, { id, genre }) {
    if (!has(M.LINKS, genre)) return non("bad_request");
    if (M.LINKS[genre].adult && this.regles.ageOf(s) !== "adulte") return non("link_adult");
    const f = await this.autre(s, id);
    if (!f || !(await this.lies(s.pid, id))) return non("link_friends");
    if (M.LINKS[genre].adult && (await this.age(id)) !== "adulte") return non("duo_closed");
    if (await this.un("SELECT 1 AS x FROM yamin_liens WHERE compte = ? AND autre = ?", s.pid, id)) return non("link_have");
    if (await this.plein(genre, s.pid, id)) return non("link_full");
    if (await this.un("SELECT 1 AS x FROM yamin_lien_demandes WHERE vers = ? AND de = ? AND genre = ?", s.pid, id, genre)) return this.lien_repondre(s, { id, oui: true });
    const r = await this.faire("INSERT OR IGNORE INTO yamin_lien_demandes VALUES (?, ?, ?, ?)", s.pid, id, genre, this.clock());
    if (!r.meta.changes) return non("link_have");
    await this.aviser(id, "lien", s);
    return oui();
  }
  async lien_repondre(s, p) {
    const d = await this.un("SELECT genre FROM yamin_lien_demandes WHERE vers = ? AND de = ?", s.pid, p.id);
    if (!d) return non("gone");
    if (p.oui && M.LINKS[d.genre].adult && (this.regles.ageOf(s) !== "adulte" || (await this.age(p.id)) !== "adulte")) return non("link_adult");
    if (p.oui && (!(await this.lies(s.pid, p.id)) || (await this.plein(d.genre, s.pid, p.id)))) return non("link_full");
    // La demande disparaît d'abord : répondre deux fois ne crée jamais deux liens.
    if (!(await this.faire("DELETE FROM yamin_lien_demandes WHERE vers = ? AND de = ?", s.pid, p.id)).meta.changes) return non("gone");
    if (!p.oui) return oui();
    const t = this.clock();
    await this.db.batch([...[[s.pid, p.id], [p.id, s.pid]].map(([a, b]) => this.db.prepare("INSERT OR IGNORE INTO yamin_liens VALUES (?, ?, ?, ?)").bind(a, b, d.genre, t)), this.db.prepare("DELETE FROM yamin_lien_demandes WHERE vers = ? AND de = ?").bind(p.id, s.pid)]);
    await this.aviser(p.id, "lien_oui", s);
    return oui();
  }
  async delier(s, { id }) {
    const r = await this.db.batch([
      this.db.prepare("DELETE FROM yamin_liens WHERE (compte = ?1 AND autre = ?2) OR (compte = ?2 AND autre = ?1)").bind(s.pid, id),
      this.db.prepare("DELETE FROM yamin_lien_demandes WHERE de = ? AND vers = ?").bind(s.pid, id),
    ]);
    return r.some((x) => x.meta.changes) ? oui() : non("gone");
  }
  async liens_voir(s, { qui }) {
    if (!["tous", "amis", "personne"].includes(qui)) return non("bad_request");
    await this.faire("UPDATE yamin SET liens = ? WHERE compte = ?", qui, s.pid);
    return oui();
  }

  // --- Fil ---
  /** Condition commune : ce que `?1` a le droit de voir. */
  static VOIR = `p.cache = 0 AND NOT EXISTS (SELECT 1 FROM yamin_blocages b WHERE (b.compte = ?1 AND b.autre = p.compte) OR (b.compte = p.compte AND b.autre = ?1))
    AND NOT EXISTS (SELECT 1 FROM bannissements x WHERE x.compte = p.compte AND (x.fin = 0 OR x.fin > ?2))
    AND (p.officiel = 1 OR p.compte = ?1 OR EXISTS (SELECT 1 FROM yamin_amis m WHERE m.compte = ?1 AND m.ami = p.compte) OR (p.visible = 'tous' AND (SELECT profil FROM yamin y2 WHERE y2.compte = p.compte) = 'tous'))`;
  static LIRE = `SELECT p.*, y.nom, y.visage, y.points, y.statut, y.vip, (SELECT count(*) FROM yamin_commentaires c WHERE c.publication = p.id AND c.cache = 0) AS commentaires,
    (SELECT count(*) FROM yamin_publications q WHERE q.partage = p.id AND p.id > 0 AND q.cache = 0) AS partages, (SELECT genre FROM yamin_reactions r WHERE r.publication = p.id AND r.compte = ?1) AS mienne, f.large, f.haut, f.lieu
    FROM yamin_publications p LEFT JOIN yamin y ON y.compte = p.compte LEFT JOIN yamin_photos f ON f.id = p.photo`;
  async montrer(s, l, dedans = false) {
    const res = [];
    for (const p of l) {
      const r = await this.tout("SELECT genre, count(*) AS n FROM yamin_reactions WHERE publication = ? GROUP BY genre", p.id);
      const o = { id: p.id, auteur: p.officiel ? { id: "", nom: "YAM World", visage: {}, niveau: 0, presence: "" } : this.carte(p), texte: p.texte, photo: p.photo, visible: p.visible, officiel: !!p.officiel, t: p.t, commentaires: p.commentaires, partages: p.partages, mienne: p.mienne ?? "", moi: p.compte === s.pid, reactions: Object.fromEntries(r.map((x) => [x.genre, x.n])) };
      if (p.photo) Object.assign(o, { large: p.large, haut: p.haut, lieu: p.lieu });
      if (p.partage && !dedans) o.origine = (await this.montrer(s, await this.tout(`${Yamin.LIRE} WHERE p.id = ?3 AND ${Yamin.VOIR}`, s.pid, this.clock(), p.partage), true))[0] ?? { id: 0 };
      res.push(o);
    }
    return res;
  }
  /** genre : "tous", "amis", "officiel" ou un compte. */
  async fil(s, { genre, avant }) {
    const ou = { tous: "1", amis: "p.compte = ?1 OR EXISTS (SELECT 1 FROM yamin_amis m WHERE m.compte = ?1 AND m.ami = p.compte)", officiel: "p.officiel = 1" }[genre], compte = ou ? "" : genre || s.pid;
    const l = await this.tout(`${Yamin.LIRE} WHERE p.id < ?3 AND (${ou ?? "p.compte = ?4"}) AND ${Yamin.VOIR} ORDER BY p.id DESC LIMIT ${PAGE + 1}`, s.pid, this.clock(), avant || 2 ** 52, ...(ou ? [] : [compte]));
    return oui({ publications: await this.montrer(s, l.slice(0, PAGE)), suite: l.length > PAGE });
  }
  async visible(s, id) { return (await this.tout(`SELECT p.* FROM yamin_publications p WHERE p.id = ?3 AND ${Yamin.VOIR}`, s.pid, this.clock(), id))[0]; }
  /** Texte libre : refusé en chat guidé, sauf une phrase de la liste. */
  mots(s, brut, cible) {
    const muet = this.regles.silence(s);
    if (muet) return { error: muet };
    const t = brut.trim();
    if (s.profile.guided && !D.QUICK.includes(t)) return { error: "guided" };
    const r = this.regles.vet(s, t, TEXTE), k = this.derniers.get(s.pid), maintenant = this.clock();
    if (r.error) return r;
    if (k && k.cible === cible && k.texte === r.text && maintenant - k.t < 60) return { error: "yamin_repete" };
    this.derniers.set(s.pid, { cible, texte: r.text, t: maintenant });
    return r;
  }
  async publier(s, p) {
    if (!["tous", "amis"].includes(p.visible) || (p.photo && p.partage)) return non("bad_request");
    if (p.photo && !(await this.un("SELECT 1 AS x FROM yamin_photos WHERE id = ? AND compte = ?", p.photo, s.pid))) return non("bad_request");
    let partage = 0, origine;
    if (p.partage) {
      origine = await this.visible(s, p.partage);
      if (origine?.partage) origine = await this.visible(s, origine.partage);
      // Une publication réservée à des amis ne sort jamais de leur cercle.
      if (!origine || (!origine.officiel && (origine.visible !== "tous" || (await this.fiche(origine.compte))?.profil !== "tous"))) return non("yamin_prive");
      partage = origine.id;
    }
    if (p.texte.trim() === "" && !p.photo && !partage) return non("bad_request");
    if ((await this.un("SELECT count(*) AS n FROM yamin_publications WHERE compte = ? AND t > ?", s.pid, this.clock() - JOUR)).n >= 30) return non("too_many");
    let texte = "";
    if (p.texte.trim() !== "") { const r = this.mots(s, p.texte, "fil"); if (r.error) return non(r.error); texte = r.text; }
    const r = await this.faire("INSERT INTO yamin_publications (compte, texte, photo, partage, visible, t) VALUES (?, ?, ?, ?, ?, ?)", s.pid, texte, p.photo, partage, p.visible, this.clock());
    if (partage && !origine.officiel) await this.aviser(origine.compte, "partage", s, partage);
    return oui({ id: r.meta.last_row_id });
  }
  async effacer(s, { genre, id }) {
    if (genre === "publication") {
      const r = await this.faire("DELETE FROM yamin_publications WHERE id = ? AND compte = ?", id, s.pid);
      if (!r.meta.changes) return non("gone");
      await this.db.batch(["commentaires", "reactions"].map((t) => this.db.prepare(`DELETE FROM yamin_${t} WHERE publication = ?`).bind(id)));
      return oui();
    }
    if (genre === "commentaire") return (await this.faire("DELETE FROM yamin_commentaires WHERE id = ?1 AND (compte = ?2 OR publication IN (SELECT id FROM yamin_publications WHERE compte = ?2))", id, s.pid)).meta.changes ? oui() : non("gone");
    if (genre === "message") return (await this.faire("DELETE FROM yamin_messages WHERE id = ? AND de = ?", id, s.pid)).meta.changes ? oui() : non("gone");
    return non("bad_request");
  }
  async reagir(s, { id, genre }) {
    if (genre !== "" && !REACTIONS.includes(genre)) return non("bad_request");
    const p = await this.visible(s, id);
    if (!p) return non("gone");
    if (genre === "") await this.faire("DELETE FROM yamin_reactions WHERE publication = ? AND compte = ?", id, s.pid);
    else {
      const neuf = !(await this.un("SELECT 1 AS x FROM yamin_reactions WHERE publication = ? AND compte = ?", id, s.pid));
      await this.faire("INSERT INTO yamin_reactions VALUES (?1, ?2, ?3) ON CONFLICT DO UPDATE SET genre = ?3", id, s.pid, genre);
      if (neuf && p.compte !== s.pid && !p.officiel) await this.aviser(p.compte, "reaction", s, id);
    }
    return oui();
  }
  async commentaires(s, { id }) {
    if (!(await this.visible(s, id))) return non("gone");
    const l = await this.tout("SELECT c.*, y.nom, y.visage, y.points, y.statut, y.vip FROM yamin_commentaires c JOIN yamin y ON y.compte = c.compte WHERE c.publication = ?1 AND c.cache = 0 AND NOT EXISTS (SELECT 1 FROM yamin_blocages b WHERE (b.compte = ?2 AND b.autre = c.compte) OR (b.compte = c.compte AND b.autre = ?2)) ORDER BY c.id DESC LIMIT 100", id, s.pid);
    return oui({ commentaires: l.reverse().map((c) => ({ id: c.id, auteur: this.carte(c), texte: c.texte, t: c.t, moi: c.compte === s.pid })) });
  }
  async commenter(s, { id, texte }) {
    const p = await this.visible(s, id);
    if (!p) return non("gone");
    if (p.compte !== s.pid && !p.officiel && !ecrit(await this.age(p.compte))) return non("yamin_age");
    const r = this.mots(s, texte, "c" + id);
    if (r.error) return non(r.error);
    await this.faire("INSERT INTO yamin_commentaires (publication, compte, texte, t) VALUES (?, ?, ?, ?)", id, s.pid, r.text, this.clock());
    if (p.compte !== s.pid && !p.officiel) await this.aviser(p.compte, "commentaire", s, id);
    return oui();
  }

  // --- Messages privés, entre amis seulement ---
  async conversations(s) {
    const muet = this.regles.silence(s);
    if (muet) return non(muet);
    const l = await this.tout("SELECT y.*, m.texte, m.t, m.de, (SELECT count(*) FROM yamin_messages n WHERE n.vers = ?1 AND n.lu = 0 AND n.de = a.ami) AS nouveaux FROM yamin_amis a JOIN yamin y ON y.compte = a.ami LEFT JOIN yamin_messages m ON m.id = (SELECT max(id) FROM yamin_messages x WHERE x.paire = CASE WHEN a.ami < ?1 THEN a.ami || ?1 ELSE ?1 || a.ami END) WHERE a.compte = ?1 ORDER BY m.id DESC, a.proche DESC, y.cherche LIMIT 100", s.pid);
    const ages = new Map((await this.tout("SELECT compte, naissance FROM ages WHERE compte IN (SELECT ami FROM yamin_amis WHERE compte = ?)", s.pid)).map((x) => [x.compte, tranche(x.naissance, this.clock())])), moi = this.regles.ageOf(s);
    return oui({ conversations: l.filter((f) => correspond(moi, ages.get(f.compte) ?? "")).map((f) => ({ ...this.carte(f), dernier: f.texte ?? "", t: f.t ?? 0, de_moi: f.de === s.pid, nouveaux: f.nouveaux })) });
  }
  async messages(s, { id, avant }) {
    if (!(await this.lies(s.pid, id))) return non("yamin_amis_seuls");
    const ferme = await this.ferme(s, id);
    if (ferme) return non(ferme);
    const l = await this.tout("SELECT * FROM yamin_messages WHERE paire = ? AND id < ? ORDER BY id DESC LIMIT 41", paire(s.pid, id), avant || 2 ** 52);
    await this.faire("UPDATE yamin_messages SET lu = 1 WHERE vers = ? AND lu = 0 AND de = ?", s.pid, id);
    return oui({ ami: this.carte(await this.fiche(id)), messages: l.slice(0, 40).reverse().map((m) => ({ id: m.id, moi: m.de === s.pid, texte: m.texte, t: m.t })), suite: l.length > 40 });
  }
  /** Pourquoi ces deux personnes ne peuvent pas s'écrire en privé, ou "". */
  async ferme(s, id) { return this.regles.silence(s) || (correspond(this.regles.ageOf(s), await this.age(id)) ? "" : "yamin_age"); }
  async ecrire(s, { id, texte }) {
    const f = await this.autre(s, id);
    if (!f || !(await this.lies(s.pid, id))) return non("yamin_amis_seuls");
    const ferme = await this.ferme(s, id);
    if (ferme) return non(ferme);
    if (f.guide && !D.QUICK.includes(texte.trim())) return non("yamin_guide");
    const r = this.mots(s, texte, "m" + id);
    if (r.error) return non(r.error);
    const t = this.clock(), { meta } = await this.faire("INSERT INTO yamin_messages (paire, de, vers, texte, t) VALUES (?, ?, ?, ?, ?)", paire(s.pid, id), s.pid, id, r.text, t);
    this.dire(id, { e: "yamin", d: { genre: "message", id: s.pid, nom: s.name, texte: r.text, n: meta.last_row_id, t, calme: f.statut === "occupe" } });
    return oui({ id: meta.last_row_id, texte: r.text, t });
  }

  // --- Avis ---
  async aviser(id, genre, s, cible = 0) {
    if (id === s.pid) return; // personne ne se prévient soi-même
    const t = this.clock();
    // Deux fois la même nouvelle en une heure n'en font qu'une.
    const r = await this.faire("INSERT INTO yamin_avis (compte, genre, de, cible, t) SELECT ?1, ?2, ?3, ?4, ?5 WHERE NOT EXISTS (SELECT 1 FROM yamin_avis WHERE compte = ?1 AND genre = ?2 AND de = ?3 AND cible = ?4 AND t > ?5 - 3600)", id, genre, s.pid, cible, t);
    if (r.meta.changes && this.present(id)) this.dire(id, { e: "yamin", d: { genre, id: s.pid, nom: s.name, cible, calme: (await this.fiche(id))?.statut === "occupe" } });
  }
  async avis(s) {
    const l = await this.tout("SELECT a.*, y.nom, y.visage, y.points, y.statut, y.vip FROM yamin_avis a JOIN yamin y ON y.compte = a.de WHERE a.compte = ? ORDER BY a.id DESC LIMIT 50", s.pid);
    await this.faire("UPDATE yamin_avis SET lu = 1 WHERE compte = ? AND lu = 0", s.pid);
    return oui({ avis: l.map((a) => ({ id: a.id, genre: a.genre, de: this.carte({ ...a, compte: a.de }), cible: a.cible, lu: !!a.lu, t: a.t })) });
  }
  async nombre(s) {
    const n = await this.un("SELECT (SELECT count(*) FROM yamin_lien_demandes WHERE vers = ?1) AS liens, (SELECT count(*) FROM yamin_avis WHERE compte = ?1 AND lu = 0) AS avis, (SELECT count(*) FROM yamin_messages WHERE vers = ?1 AND lu = 0) AS messages, (SELECT count(*) FROM yamin_demandes WHERE vers = ?1) AS demandes", s.pid);
    return oui({ avis: n.avis, messages: this.regles.silence(s) ? 0 : n.messages, demandes: n.demandes, liens: n.liens });
  }

  // --- Signalements ---
  /** Le contenu est copié dans le signalement : l'effacer ensuite n'efface pas la preuve. À trois personnes, il est masqué en attendant une décision humaine. */
  async signaler(s, { genre, id, raison }) {
    if (!has(D.REPORT_REASONS, raison)) return non("bad_request");
    let c = null;
    if (genre === "publication") c = await this.visible(s, +id);
    else if (genre === "commentaire") c = await this.un("SELECT * FROM yamin_commentaires WHERE id = ?", +id);
    else if (genre === "message") c = await this.un("SELECT * FROM yamin_messages WHERE id = ? AND vers = ?", +id, s.pid);
    else if (genre === "profil") c = await this.fiche(id);
    const compte = c?.compte ?? c?.de;
    if (!c || compte === s.pid || c.officiel) return non("bad_request");
    if (genre === "commentaire" && !(await this.visible(s, c.publication))) return non("bad_request");
    const r = await this.faire("INSERT OR IGNORE INTO yamin_alertes VALUES (?, ?, ?)", genre, String(id), s.pid);
    if (!r.meta.changes) return oui(); // déjà signalé par cette personne
    this.noter(s.pid, compte, { yamin: genre, id, raison, nom: c.nom, texte: c.texte ?? c.bio, photo: c.photo ?? "", t: this.clock() });
    const n = (await this.un("SELECT count(*) AS n FROM yamin_alertes WHERE genre = ? AND cible = ?", genre, String(id))).n;
    if (n >= SEUIL && (genre === "publication" || genre === "commentaire")) await this.faire(`UPDATE yamin_${genre}s SET cache = 1 WHERE id = ?`, +id);
    return oui();
  }

  // --- YAM Camera ---
  /** Un billet par photo, donné seulement à une personne présente dans un lieu du jeu. Le lieu, les personnes et l'heure viennent d'ici, pas de l'image. */
  async billet(s) {
    if (s.room === "") return non("bad_request");
    const n = await this.un("SELECT count(*) AS n, sum(t > ?) AS jour FROM yamin_photos WHERE compte = ?", this.clock() - JOUR, s.pid);
    if (n.n >= PHOTOS) return non("yamin_album_plein");
    if ((n.jour ?? 0) >= 30) return non("too_many");
    const t = this.clock(), billet = hex(16);
    for (const [k, b] of this.billets) if (b.fin < t || b.compte === s.pid) this.billets.delete(k);
    const chez = readPlace(s.room) ? this.regles.placeView(s.room, s)?.name || "Une maison" : "";
    this.billets.set(billet, { compte: s.pid, fin: t + BILLET, lieu: chez || (D.ROOMS[s.room]?.name ?? ""), gens: this.regles.room(s.room).members.map((id) => this.regles.sessions.get(id)?.name).filter(Boolean) });
    return oui({ billet, secondes: BILLET });
  }
  /** Image reçue par l'adresse /api/photo. Rend [réponse, code HTTP]. */
  async recevoir(id, billet, octets) {
    const b = this.billets.get(billet), t = this.clock();
    if (!b || b.compte !== id || b.fin < t || !this.present(id)) return ["Cette photo n'a pas été prise dans YAM World à l'instant.", 403];
    this.billets.delete(billet);
    const taille = lire(octets);
    if (!taille) return ["Image refusée : seules les captures de YAM Camera sont acceptées.", 415];
    const e = [...new Uint8Array(await crypto.subtle.digest("SHA-256", octets))].map((x) => x.toString(16).padStart(2, "0")).join("");
    if (await this.un("SELECT 1 AS x FROM yamin_photos WHERE compte = ? AND empreinte = ?", id, e)) return ["Cette photo est déjà dans vos albums.", 409];
    const photo = hex(16);
    if (!(await this.photos().poser(photo, octets.buffer.slice(octets.byteOffset, octets.byteOffset + octets.length)))) return ["L'espace des photos est plein pour le moment. Enregistrez-la sur votre appareil.", 507];
    await this.faire("INSERT INTO yamin_photos (id, compte, lieu, gens, large, haut, taille, empreinte, t) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)", photo, id, b.lieu, JSON.stringify(b.gens), taille.large, taille.haut, octets.length, e, t);
    return [{ ok: true, photo, lieu: b.lieu, large: taille.large, haut: taille.haut, t }, 200];
  }
  /** Une photo se voit par la personne qui l'a prise, ou par une publication que l'on a le droit de voir. */
  async voit(id, photo) {
    return !!(await this.un(`SELECT 1 AS x FROM yamin_photos WHERE id = ?3 AND compte = ?1 UNION ALL SELECT 1 FROM yamin_publications p WHERE p.photo = ?3 AND ${Yamin.VOIR} LIMIT 1`, id, this.clock(), photo));
  }
  async album(s) {
    const l = await this.tout("SELECT id, album, lieu, gens, large, haut, t FROM yamin_photos WHERE compte = ? ORDER BY t DESC, id LIMIT ?", s.pid, PHOTOS);
    return oui({ photos: l.map((p) => ({ ...p, gens: JSON.parse(p.gens) })), place: PHOTOS });
  }
  async ranger(s, { id, album }) {
    const nom = F.clean(album).slice(0, 24);
    if (nom !== "" && F.check(nom)[0] !== "ok") return non("chat_refused");
    return (await this.faire("UPDATE yamin_photos SET album = ? WHERE id = ? AND compte = ?", nom, id, s.pid)).meta.changes ? oui() : non("gone");
  }
  async jeter(s, { id }) {
    if (!(await this.faire("DELETE FROM yamin_photos WHERE id = ? AND compte = ?", id, s.pid)).meta.changes) return non("gone");
    const l = await this.tout("SELECT id FROM yamin_publications WHERE photo = ? AND compte = ?", id, s.pid);
    for (const p of l) await this.effacer(s, { genre: "publication", id: p.id });
    await this.photos().retirer([id]);
    return oui();
  }

  // --- Compte ---
  async donnees(id) {
    const l = async (t, ou) => this.tout(`SELECT * FROM yamin_${t} WHERE ${ou}`, id);
    return { profil: await this.fiche(id), amis: await l("amis", "compte = ?1"), liens: await l("liens", "compte = ?1"), publications: await l("publications", "compte = ?1"), commentaires: await l("commentaires", "compte = ?1"), messages: await l("messages", "de = ?1 OR vers = ?1"), photos: await l("photos", "compte = ?1") };
  }
  async oublier(id) {
    const photos = (await this.tout("SELECT id FROM yamin_photos WHERE compte = ?", id)).map((p) => p.id);
    this.fiches.delete(id);
    await this.db.batch([
      ...["commentaires", "reactions"].map((t) => `DELETE FROM yamin_${t} WHERE compte = ?1 OR publication IN (SELECT id FROM yamin_publications WHERE compte = ?1)`),
      "DELETE FROM yamin_publications WHERE compte = ?1", "DELETE FROM yamin_photos WHERE compte = ?1", "DELETE FROM yamin WHERE compte = ?1", "DELETE FROM yamin_amis WHERE compte = ?1 OR ami = ?1", "DELETE FROM yamin_demandes WHERE de = ?1 OR vers = ?1", "DELETE FROM yamin_liens WHERE compte = ?1 OR autre = ?1", "DELETE FROM yamin_lien_demandes WHERE de = ?1 OR vers = ?1",
      "DELETE FROM yamin_blocages WHERE compte = ?1 OR autre = ?1", "DELETE FROM yamin_messages WHERE de = ?1 OR vers = ?1", "DELETE FROM yamin_avis WHERE compte = ?1 OR de = ?1", "DELETE FROM yamin_alertes WHERE par = ?1",
    ].map((q) => this.db.prepare(q).bind(id)));
    if (photos.length) await this.photos().retirer(photos);
  }
}
