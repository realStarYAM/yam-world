// Grille de marche et recherche de chemin A*, mêmes règles que Grille.cs. On ne coupe jamais l'angle d'un obstacle.
import { flat, areaOf, cityKind } from "./catalogue.js";

export const WALK = 3.4, RUN = 5.6;
export const DIRS = [[1, 0], [0, 1], [-1, 0], [0, -1]];
const STEPS = [[1, 0], [0, 1], [-1, 0], [0, -1], [1, 1], [-1, 1], [-1, -1], [1, -1]];
const f32 = Math.fround;
export const same = (a, b) => a[0] === b[0] && a[1] === b[1];
export const gap = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1]);
export const key = (t) => t[0] + "," + t[1];

/** Tas ordonné par coût, puis par case, comme l'ensemble trié du jeu. */
class Tas {
  l = [];
  avant(a, b) { return a.f < b.f || (a.f === b.f && a.i < b.i); }
  put(e) {
    const l = this.l;
    let k = l.push(e) - 1;
    while (k > 0) { const p = (k - 1) >> 1; if (!this.avant(l[k], l[p])) break; [l[k], l[p]] = [l[p], l[k]]; k = p; }
  }
  take() {
    const l = this.l, top = l[0], last = l.pop();
    if (l.length) {
      l[0] = last;
      for (let k = 0; ;) {
        let c = 2 * k + 1;
        if (c >= l.length) break;
        if (c + 1 < l.length && this.avant(l[c + 1], l[c])) c++;
        if (!this.avant(l[c], l[k])) break;
        [l[k], l[c]] = [l[c], l[k]];
        k = c;
      }
    }
    return top;
  }
}

export class Grille {
  constructor(w, h) { this.w = w; this.h = h; this.solide = new Uint8Array(w * h); this.cost = new Float32Array(w * h).fill(1); }

  static build(w, h, items, city = false) {
    const g = new Grille(w, h);
    for (const it of items) {
      if (flat(it.item)) continue;
      const r = areaOf(it);
      for (let y = r.y; y < r.y + r.h; y++) for (let x = r.x; x < r.x + r.w; x++) g.block([x, y], true);
    }
    if (city) for (let x = 0; x < w; x++) for (let y = 0; y < h; y++) if (cityKind(x, y) === "r") g.cost[y * w + x] = 1.6;
    return g;
  }

  has([x, y]) { return x >= 0 && y >= 0 && x < this.w && y < this.h; }
  solid(t) { return !this.has(t) || this.solide[t[1] * this.w + t[0]] === 1; }
  free(t) { return !this.solid(t); }
  block(t, on) { if (this.has(t)) this.solide[t[1] * this.w + t[0]] = on ? 1 : 0; }

  /** Cases de `from` à `to` comprises, ou une liste vide. */
  path(from, to) {
    if (this.solid(from) || this.solid(to)) return [];
    const w = this.w, n = this.solide.length, start = from[1] * w + from[0], goal = to[1] * w + to[0];
    const g = new Float32Array(n).fill(Infinity), up = new Int32Array(n).fill(-1), done = new Uint8Array(n), open = new Tas();
    const guess = (i) => { const dx = Math.abs((i % w) - to[0]), dy = Math.abs(Math.trunc(i / w) - to[1]); return f32(Math.max(dx, dy) + f32(f32(0.41421) * Math.min(dx, dy))); };
    g[start] = 0;
    open.put({ f: guess(start), i: start });
    while (open.l.length) {
      const { i } = open.take();
      if (i === goal) break;
      if (done[i]) continue; // entrée dépassée par une meilleure
      done[i] = 1;
      const x = i % w, y = Math.trunc(i / w);
      for (const [dx, dy] of STEPS) {
        const t = [x + dx, y + dy];
        if (this.solid(t)) continue;
        const slant = dx !== 0 && dy !== 0;
        if (slant && (this.solid([x + dx, y]) || this.solid([x, y + dy]))) continue;
        const j = t[1] * w + t[0], c = f32(g[i] + f32((slant ? f32(1.41421) : 1) * this.cost[j]));
        if (done[j] || c >= g[j]) continue;
        g[j] = c;
        up[j] = i;
        open.put({ f: f32(c + guess(j)), i: j });
      }
    }
    if (g[goal] === Infinity) return [];
    const path = [];
    for (let i = goal; i >= 0; i = up[i]) path.push([i % w, Math.trunc(i / w)]);
    return path.reverse();
  }
}

export function dirOf([dx, dy], by = 0) {
  if (dx * dx + dy * dy < 0.0001) return by;
  return Math.abs(dx) >= Math.abs(dy) ? (dx > 0 ? 0 : 2) : dy > 0 ? 1 : 3;
}
export const minus = (a, b) => [a[0] - b[0], a[1] - b[1]];

/** Case occupée après `elapsed` secondes de marche. */
export function along(path, elapsed, speed) {
  let left = elapsed * speed;
  for (let i = 1; i < path.length; i++) {
    const step = f32(gap(path[i], path[i - 1]));
    if (left < step * 0.5) return path[i - 1];
    if (left < step) return path[i];
    left -= step;
  }
  return path[path.length - 1];
}
