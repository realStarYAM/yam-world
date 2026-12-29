// « Aider » : une personne debout pousse un fauteuil manuel, ou marche à côté d'un fauteuil électrique.
// Fauteuil électrique : la personne assise conduit ; elle peut laisser conduire l'autre, et reprendre à tout moment.
// Rien ne commence sans l'accord des deux ; chacun peut arrêter à tout moment.
import { Wear, copy } from "./catalogue.js";
import { WALK, dirOf, minus, same, key } from "./grille.js";

const ok = (data = {}) => ({ ok: true, error: "", data });
const err = (error) => ({ ok: false, error, data: {} });
const REFUS_MODE = 60; // secondes avant de pouvoir reproposer de conduire
const LOIN = 12; // cases au plus entre les deux quand l'aide commence
export const manuel = (id) => ["manual", "hybrid"].includes(Wear[id]?.power);
const assis = (s) => s.look.chair !== "";

export const Aide = {
  /** Proposer ou accepter : la même demande. L'une est debout, l'autre en fauteuil, et c'est le serveur qui le constate. */
  aide(s, { id }) {
    const o = this.sessions.get(id);
    if (id === s.pid || !o || o.room !== s.room || this.blocked(s.pid, id)) return err("bad_request");
    if (s.profile.duos < 1) return err("duo_off");
    if (o.profile.duos < 1 || this.now() < (o.refus.get(s.pid) ?? 0)) return err("duo_closed");
    if (assis(s) === assis(o)) return err("aide_who");
    if (s.aide?.id === id) return ok(); // un double appui sur « Accepter »
    if (s.aide || o.aide) return err("aide_busy");
    const libre = (q) => q.state === "" || q.state === "dance";
    if (!libre(s) || !libre(o)) return err("busy");
    const again = s.hand === id && s.handKind === "aide" && this.offering(s), both = o.hand === s.pid && o.handKind === "aide" && this.offering(o);
    s.hand = id;
    s.handKind = "aide";
    s.refus.delete(id);
    s.handAt = this.now();
    const b = assis(s) ? s : o, a = b === s ? o : s, push = manuel(b.look.chair);
    if (!both) {
      if (!again) this.emit(id, "aide_ask", { id: s.pid, name: s.name, push, helper: a === s });
      return ok();
    }
    s.hand = o.hand = "";
    // Le fauteuil attend sur place ; l'autre personne vient se placer derrière lui, ou au plus près.
    this.halte(b);
    const grid = this.room(s.room).grid, from = this.tileOf(a), pris = this.pris(a, b);
    const cases = [[1, 0], [0, 1], [-1, 0], [0, -1]].map(([x, y]) => [b.tile[0] + x, b.tile[1] + y]).filter((t) => grid.free(t) && !pris.has(key(t)));
    const dos = (t) => (dirOf(minus(b.tile, t), -1) === b.dir ? 0 : 1), chemins = cases.sort((p, q) => dos(p) - dos(q)).map((t) => (same(t, from) ? [from] : grid.path(from, t))).filter((c) => c.length && c.length <= LOIN);
    if (!chemins.length) return err("no_path");
    this.marche(a, chemins[0]);
    a.aide = { id: b.pid, push, a: true, drive: false };
    b.aide = { id: a.pid, push, a: false, drive: false };
    this.cast(s.room, "aide", { a: a.pid, b: b.pid, push, on: true }, b.pid);
    return ok();
  },
  /** Conduite assistée d'un fauteuil électrique. Seule la personne assise peut l'accorder ; les deux peuvent y mettre fin. */
  aide_mode(s, { on }) {
    if (!s.aide || s.aide.push || on < 0 || on > 1) return err("bad_request");
    const o = this.sessions.get(s.aide.id), a = s.aide.a ? s : o, b = a === s ? o : s;
    if (on === 0) {
      if (a.aide.drive) this.conduite(a, b, false);
      else if (s === b && a.aide.ask) {
        Object.assign(a.aide, { ask: false, non: this.now() + REFUS_MODE });
        this.emit(a.pid, "duo_no", { id: b.pid, name: b.name });
      }
      return ok();
    }
    if (a.aide.drive) return ok();
    if (s === b) { this.conduite(a, b, true); return ok(); }
    if (this.now() < (a.aide.non ?? 0)) return err("duo_closed");
    if (!a.aide.ask) { a.aide.ask = true; this.emit(b.pid, "aide_mode_ask", { id: a.pid, name: a.name }); }
    return ok();
  },
  /** Le fauteuil s'arrête à la case suivante, puis l'autre personne conduit. */
  conduite(a, b, drive) {
    a.aide.drive = b.aide.drive = drive;
    a.aide.ask = false;
    const i = b.path.findIndex((t) => same(t, this.tileOf(b)));
    if (i >= 0 && i < b.path.length - 1) this.ensemble(a, b, b.path[i + 1]);
    this.cast(a.room, "aide_mode", { a: a.pid, b: b.pid, drive }, a.pid);
  },
  aide_stop(s) { this.finAide(s); return ok(); },

  /** Cases occupées par les autres, sans compter les deux personnes. */
  pris(a, b) { const t = this.taken(a); if (b) { const seul = this.taken(b); for (const k of [...t]) if (!seul.has(k)) t.delete(k); } return t; },
  halte(s, dire = false) {
    const marchait = s.path.length > 0 && !same(this.tileOf(s), s.tile);
    this.walked(s);
    if (marchait) s.tile = this.spareTile(s, this.tileOf(s));
    s.path = [];
    if (marchait || dire || s.state !== "") { s.state = ""; this.cast(s.room, "state", this.pose(s), s.pid); }
  },
  marche(s, path) {
    this.walked(s);
    Object.assign(s, { path, counted: 0, t0: this.now(), speed: WALK, state: "", tile: path.at(-1) });
    if (path.length > 1) { s.dir = dirOf(minus(path.at(-1), path.at(-2)), s.dir); this.cast(s.room, "move", { id: s.pid, path, speed: WALK }, s.pid); }
  },
  /** Les deux avancent ensemble, au pas : l'accompagnateur suit exactement le trajet du fauteuil, une case derrière. */
  goAide(s, p) {
    const o = this.sessions.get(s.aide.id), a = s.aide.a ? s : o, b = a === s ? o : s;
    if (!s.aide.push) {
      if (s === a && !s.aide.drive) return err("aide_drive");
      if (s === b && s.aide.drive) this.conduite(a, b, false); // se déplacer soi-même, c'est reprendre le contrôle
    }
    return this.ensemble(a, b, [p.x, p.y]);
  },
  ensemble(a, b, goal) {
    const grid = this.room(a.room).grid;
    if (grid.solid(goal)) return err("no_path");
    const start = this.tileOf(b), from = this.tileOf(a), pris = this.pris(a, b);
    if (same(goal, start)) return ok();
    const path = grid.path(start, goal);
    while (path.length > 1 && (pris.has(key(path.at(-1))) || (path.length > 2 && pris.has(key(path.at(-2)))))) path.pop();
    const lead = same(from, start) ? [from] : grid.path(from, start);
    if (path.length < 2 || !lead.length) return err("no_path");
    this.marche(b, path);
    this.marche(a, [...lead, ...path.slice(1, -1)]);
    return ok();
  },
  /** Fin de l'aide, d'un commun accord ou non : chacun s'arrête sur sa propre case. */
  finAide(s) {
    if (!s.aide) return;
    const o = this.sessions.get(s.aide.id), a = s.aide.a ? s : o, b = a === s ? o : s;
    a.aide = b.aide = null;
    this.cast(s.room, "aide", { a: a.pid, b: b.pid, push: false, on: false }, s.pid);
    for (const q of [b, a]) this.halte(q, true);
  },
  aideView(s) { return s.aide ? { id: s.aide.id, push: s.aide.push, a: s.aide.a, drive: s.aide.drive } : null; },
};
