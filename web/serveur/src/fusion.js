// Jeu de fusion : la partie est rejouée ici à partir du jeton. Mêmes règles que Fusion.cs.
const SIDE = 4, GOAL = 11, WAYS = "hbgd";
export const MOST = 20000;

export class Fusion {
  constructor(token) {
    this.cells = new Array(16).fill(0);
    this.score = 0;
    this.won = false;
    let r = 2166136261;
    for (let i = 0; i < token.length; i++) r = Math.imul(r ^ token.charCodeAt(i), 16777619) >>> 0;
    this.r = r === 0 ? 1 : r;
    this.add();
    this.add();
  }
  next(n) {
    let r = this.r;
    r = (r ^ (r << 13)) >>> 0;
    r = (r ^ (r >>> 17)) >>> 0;
    r = (r ^ (r << 5)) >>> 0;
    this.r = r;
    return r % n;
  }
  add() {
    const free = [];
    for (let i = 0; i < 16; i++) if (this.cells[i] === 0) free.push(i);
    if (!free.length) return;
    const at = free[this.next(free.length)];
    this.cells[at] = this.next(10) === 0 ? 2 : 1;
  }
  push(way) {
    if (way.length !== 1 || !WAYS.includes(way)) return false;
    const at = (line, k) => (way === "h" ? k * SIDE + line : way === "b" ? (SIDE - 1 - k) * SIDE + line : way === "g" ? line * SIDE + k : line * SIDE + SIDE - 1 - k);
    const now = new Array(16).fill(0);
    let moved = false;
    for (let line = 0; line < SIDE; line++) {
      let put = -1, merged = true;
      for (let k = 0; k < SIDE; k++) {
        const from = at(line, k), v = this.cells[from];
        if (v === 0) continue;
        if (!merged && now[at(line, put)] === v) {
          merged = true;
          now[at(line, put)]++;
          this.score += 1 << (v + 1);
          if (v + 1 >= GOAL) this.won = true;
        } else {
          put++;
          merged = false;
          now[at(line, put)] = v;
        }
        if (at(line, put) !== from) moved = true;
      }
    }
    if (!moved) return false;
    this.cells = now;
    this.add();
    return true;
  }
  /** Rejoue une partie. Null si un coup est impossible. */
  static replay(token, moves) {
    if (moves.length > MOST) return null;
    const f = new Fusion(token);
    for (const c of moves) if (!f.push(c)) return null;
    return f;
  }
}
