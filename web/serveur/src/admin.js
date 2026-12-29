// Panneau d'administration. Un seul compte y entre : celui dont l'identifiant est COMPTE_ADMIN dans Cloudflare.
// Aucune action ne donne ce rôle. Chaque demande est revérifiée, et inscrite au journal avant d'être faite.
import { D, has, kind, article } from "./catalogue.js";
import { DAY, vipOn } from "./modules.js";
import * as P from "./profil.js";
import { juste } from "./yamin.js";

const oui = (data = {}) => ({ ok: true, error: "", data });
const non = (error) => ({ ok: false, error, data: {} });
/** Champs exacts de chaque action : i entier positif, s texte, b booléen. */
const FORMES = Object.fromEntries(Object.entries({
  joueurs: "nom:s", joueur: "id:s", sanction: "id:s genre:s duree:i raison:s source:s preuve:i", lever: "id:s raison:s",
  don: "id:s coins:i iams:i item:s vip:i raison:s order:s", evenement: "id:s minutes:i", annonce: "texte:s",
  dossiers: "", vu: "id:i", appel: "id:i accepter:b reponse:s", journal: "avant:i",
}).map(([k, s]) => [k, s.split(" ").filter(Boolean).map((f) => f.split(":"))]));
/** Plus grand don en une fois : évite une faute de frappe. */
export const DON = { coins: 100000, iams: 1000000, vip: 365 };
const lire = (t) => { try { return JSON.parse(t); } catch { return {}; } };

export class Admin {
  /** monde : l'objet durable, avec la base, les séances et les outils de modération. */
  constructor(monde) { this.m = monde; this.db = monde.db; this.regles = monde.regles; }
  tout(sql, ...a) { return this.db.prepare(sql).bind(...a).all().then((r) => r.results); }
  un(sql, ...a) { return this.db.prepare(sql).bind(...a).first(); }
  t() { return Math.trunc(this.regles.now()); }

  async execute(id, action, p) {
    if (!this.regles.isAdmin(id)) {
      // Rien n'est puni automatiquement : une personne jugera la trace.
      this.m.trace(id, "usurpation", { action: String(action).slice(0, 60) });
      return non("admin_only");
    }
    const s = this.regles.sessions.get(id), nom = action.slice(6);
    if (!s) return non("no_session");
    if (!has(FORMES, nom) || !juste(p, FORMES[nom])) return non("bad_request");
    if (!s.limiter.allow(action, this.regles.now())) return non("too_fast");
    return this[nom](s, p);
  }
  /** Écrit au journal. Si l'écriture échoue, l'action n'a pas lieu. */
  noter(par, action, cible, detail) { return this.db.prepare("INSERT INTO journal_admin (par, action, cible, detail, t) VALUES (?, ?, ?, ?, ?)").bind(par, action, cible, JSON.stringify(detail), this.t()).run(); }

  // --- Joueurs ---
  resume(id, nom, p) { return { id, nom, present: this.m.prises.has(id), role: this.regles.isAdmin(id) ? "admin" : p && vipOn(p, this.regles.now()) ? "yvip" : "normal" }; }
  async joueurs(s, { nom }) {
    const c = nom.trim().normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase(), l = new Map();
    for (const o of this.regles.sessions.values()) if (!o.bot && o.name && (c === "" || o.pid === c || o.name.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase().includes(c))) l.set(o.pid, { ...this.resume(o.pid, o.name, o.profile), lieu: o.room });
    if (c) for (const f of await this.tout("SELECT compte, nom, vip FROM yamin WHERE compte = ?1 OR (cherche >= ?1 AND cherche < ?2) ORDER BY cherche LIMIT 40", c, c + "\uffff")) if (!l.has(f.compte)) l.set(f.compte, { ...this.resume(f.compte, f.nom), ...(f.vip > this.t() && !this.regles.isAdmin(f.compte) && { role: "yvip" }), lieu: "" });
    return oui({ joueurs: [...l.values()].slice(0, 60), presents: this.m.prises.size });
  }
  async joueur(s, { id }) {
    const p = await this.voir(id);
    if (!p) return non("gone");
    return oui({
      joueur: { ...this.resume(id, p.name, p), coins: p.coins, iams: p.iams, jours: Math.max(0, Math.ceil((p.vip.until - this.t()) / DAY)), muet: Math.max(0, Math.trunc(p.muted_until - this.t())), guide: p.guided },
      suspension: (await this.un("SELECT raison, debut, fin FROM bannissements WHERE compte = ? AND (fin = 0 OR fin > ?)", id, this.t())) ?? {},
      pieces: [
        ...(await this.tout("SELECT id, detail, t FROM signalements WHERE compte = ? ORDER BY id DESC LIMIT 20", id)).map((x) => ({ source: "signalement", id: x.id, t: x.t, detail: D.REPORT_REASONS[lire(x.detail).reason] ?? "Signalement YAMIN", texte: (lire(x.detail).context ?? []).filter((m) => m.id === id).map((m) => m.text).slice(-3).join(" / ") })),
        ...(await this.tout("SELECT id, genre, detail, t FROM preuves WHERE compte = ? ORDER BY id DESC LIMIT 20", id)).map((x) => ({ source: "preuve", id: x.id, t: x.t, detail: x.genre, texte: x.detail.slice(0, 200) })),
      ],
      journal: await this.lignes("cible = ?1", id),
    });
  }
  async voir(id) {
    if (!/^[0-9a-f]{16}$/.test(id)) return null;
    const p = this.regles.sessions.get(id)?.profile ?? (await this.m.profil(id));
    return p.name ? p : null;
  }
  /** Change le profil d'une personne présente ou absente, puis l'écrit. */
  async changer(id, faire) {
    await this.m.profil(id).then((p) => {
      const o = this.regles.sessions.get(id);
      if (o) { faire(o); this.regles.touch(o); this.regles.save(o, true); }
      else { const q = this.m.gardes.has(id) ? structuredClone(this.m.gardes.get(id)) : p; faire({ pid: id, profile: q, room: "" }); this.m.gardes.set(id, q); }
    });
    return this.m.ecrire();
  }

  // --- Sanctions ---
  async sanction(s, { id, genre, duree, raison, source, preuve }) {
    const p = await this.voir(id), pourquoi = raison.trim().slice(0, 300);
    if (!p) return non("gone");
    if (this.regles.isAdmin(id)) return non("admin_self");
    if (!pourquoi) return non("admin_reason");
    if (genre === "avertir") {
      await this.noter(s.pid, "avertissement", id, { nom: p.name, raison: pourquoi });
      this.m.dire(id, { e: "avertissement", d: { raison: pourquoi } });
      return oui({ vu: this.m.prises.has(id) });
    }
    if (genre === "muet") {
      if (duree < 1 || duree > 10080) return non("bad_request");
      await this.noter(s.pid, "silence", id, { nom: p.name, minutes: duree, raison: pourquoi });
      await this.changer(id, (o) => { o.profile.muted_until = this.regles.now() + duree * 60; });
      this.m.dire(id, { e: "avertissement", d: { raison: pourquoi, minutes: duree } });
      return oui();
    }
    if (genre === "place") {
      const o = this.regles.sessions.get(id);
      if (!o || o.room === "") return non("gone");
      await this.noter(s.pid, "renvoi sur la place", id, { nom: p.name, lieu: o.room, raison: pourquoi });
      if (this.regles.sessions.get(id) !== o) return non("gone");
      this.regles.enter(o, this.regles.square(o));
      this.m.dire(id, { e: "room", d: { room: this.regles.snapshot(o) } });
      this.m.dire(id, { e: "avertissement", d: { raison: pourquoi } });
      return oui();
    }
    // Suspendre demande une preuve enregistrée pour ce compte. Zéro jour : définitif. La personne peut toujours contester.
    if (genre !== "suspendre" || duree > 3650) return non("bad_request");
    const piece = await this.un(`SELECT * FROM ${source === "signalement" ? "signalements" : "preuves"} WHERE id = ? AND compte = ?`, preuve, id);
    if (!piece) return non("admin_proof");
    await this.noter(s.pid, duree ? "suspension" : "bannissement", id, { nom: p.name, jours: duree, raison: pourquoi, source, preuve });
    await this.m.suspendre(id, pourquoi, piece, duree);
    return oui();
  }
  async lever(s, { id, raison }) {
    if (!/^[0-9a-f]{16}$/.test(id)) return non("bad_request");
    if (!raison.trim()) return non("admin_reason");
    await this.noter(s.pid, "sanctions levées", id, { raison: raison.trim().slice(0, 300) });
    await this.m.gracier(id);
    if ((await this.voir(id))?.muted_until > this.regles.now()) await this.changer(id, (o) => { o.profile.muted_until = 0; o.profile.strikes = []; });
    return oui();
  }

  // --- Récompenses ---
  async don(s, { id, coins, iams, item, vip, raison, order }) {
    const pourquoi = raison.trim().slice(0, 60);
    if (!/^[a-f0-9]{32}$/.test(order) || coins > DON.coins || iams > DON.iams || vip > DON.vip || !(coins || iams || item || vip)) return non("bad_request");
    if (item && !["wear", "furniture", "move"].includes(kind(item))) return non("bad_request");
    if (!pourquoi) return non("admin_reason");
    const p = await this.voir(id);
    if (!p) return non("gone");
    if (P.receipt(p, order)) return oui({ again: true });
    await this.noter(s.pid, "récompense", id, { nom: p.name, coins, iams, item, vip, raison: pourquoi, order });
    let got;
    // Le numéro de commande reste dans le profil : la même demande ne donne jamais deux fois.
    const donner = (o) => {
      if (P.receipt(o.profile, order)) return;
      got = this.regles.give(o, { coins, iams, ...(item && { item }), vip }, "Récompense : " + pourquoi);
      P.sign(o.profile, order, "don_admin", "", 0, this.regles.now());
    };
    await this.changer(id, donner);
    // La personne s'est connectée pendant l'écriture : son profil ouvert reçoit aussi le don.
    const o = this.regles.sessions.get(id);
    if (o && !P.receipt(o.profile, order)) await this.changer(id, donner);
    this.m.dire(id, { e: "don", d: { ...got, raison: pourquoi } });
    return oui({ got: got ?? {} });
  }

  // --- Événements et annonces ---
  async evenement(s, { id, minutes }) {
    if (id !== "" && (!D.EVENTS.some((e) => e.id === id) || minutes < 5 || minutes > 1440)) return non("bad_request");
    await this.noter(s.pid, id ? "événement lancé" : "événement arrêté", "", { evenement: id, minutes });
    const f = (this.regles.forced = id ? { id, until: this.t() + minutes * 60 } : null);
    await this.db.prepare("INSERT INTO etat VALUES ('evenement', ?1) ON CONFLICT (cle) DO UPDATE SET valeur = ?1").bind(JSON.stringify(f)).run();
    this.regles.tick(0);
    return oui({ event: { ...this.regles.event } });
  }
  async annonce(s, { texte }) {
    const t = texte.trim().slice(0, 500);
    if (!t) return non("bad_request");
    await this.noter(s.pid, "annonce", "", { texte: t });
    await this.db.prepare("INSERT INTO yamin_publications (compte, texte, officiel, t) VALUES ('', ?, 1, ?)").bind(t, this.t()).run();
    for (const id of this.m.prises.keys()) this.m.dire(id, { e: "annonce", d: { texte: t } });
    return oui();
  }

  // --- Dossiers à lire ---
  async dossiers() {
    const nom = "(SELECT nom FROM yamin y WHERE y.compte = x.compte) AS nom", net = (l) => l.map((x) => ({ ...x, nom: x.nom ?? "" }));
    return oui({
      signalements: net(await this.tout(`SELECT x.id, x.compte, x.detail, x.t, ${nom} FROM signalements x WHERE vu = 0 ORDER BY id DESC LIMIT 50`)).map((x) => ({ ...x, detail: D.REPORT_REASONS[lire(x.detail).reason] ?? "Signalement YAMIN" })),
      preuves: net(await this.tout(`SELECT x.id, x.compte, x.genre, x.t, ${nom} FROM preuves x ORDER BY id DESC LIMIT 50`)),
      appels: net(await this.tout(`SELECT x.id, x.compte, x.texte, x.t, ${nom} FROM appels x WHERE reponse = '' ORDER BY id LIMIT 50`)),
    });
  }
  async vu(s, { id }) {
    await this.noter(s.pid, "signalement lu", "", { id });
    return (await this.db.prepare("UPDATE signalements SET vu = 1 WHERE id = ?").bind(id).run()).meta.changes ? oui() : non("gone");
  }
  async appel(s, { id, accepter, reponse }) {
    const a = await this.un("SELECT compte FROM appels WHERE id = ? AND reponse = ''", id);
    if (!a) return non("gone");
    await this.noter(s.pid, accepter ? "recours accepté" : "recours refusé", a.compte, { id, reponse: reponse.slice(0, 300) });
    if (accepter) await this.m.gracier(a.compte);
    else await this.db.prepare("UPDATE appels SET reponse = ? WHERE id = ?").bind(reponse.trim().slice(0, 300) || "refusé", id).run();
    return oui();
  }

  // --- Journal ---
  async lignes(ou, ...a) { return (await this.tout(`SELECT id, par, action, cible, detail, t FROM journal_admin WHERE ${ou} ORDER BY id DESC LIMIT 30`, ...a)).map((x) => ({ ...x, detail: lire(x.detail) })); }
  async journal(s, { avant }) { return oui({ lignes: await this.lignes("id < ?1", avant || 2 ** 52) }); }
}
