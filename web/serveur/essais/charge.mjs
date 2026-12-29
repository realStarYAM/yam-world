// node web/serveur/essais/charge.mjs : temps de calcul des règles avec 90 joueurs dans trois lieux, pendant dix minutes de jeu.
import { Monde } from "../src/monde.js";
import * as P from "../src/profil.js";
let t = 1.8e9, octets = 0, envois = 0;
const m = new Monde({ emit: (_, e, d) => { octets += JSON.stringify({ e, d }).length; envois++; }, save() {}, proof() {}, report() {}, clock: () => t });
const l = [];
for (let i = 0; i < 90; i++) {
  const id = "joueur" + i, p = P.create(id);
  p.name = "Joueur " + i;
  m.connect(id, p, false, "1990-05-17"); m.execute(id, "hello", {}); m.execute(id, "travel", { room: ["plaza", "cafe", "city"][i % 3] });
  l.push(id);
}
const durees = [];
let n = 0, refus = {};
for (let s = 0; s < 600; s++) {
  t += 1; m.tick(1);
  for (const id of l) {
    if (Math.random() > 0.4) continue;
    const g = m.room(m.sessions.get(id).room).grid, a = performance.now();
    const r = Math.random() < 0.85 ? m.execute(id, "move", { x: Math.floor(Math.random() * g.w), y: Math.floor(Math.random() * g.h) }) : m.execute(id, "quick", { index: 1 });
    durees.push(performance.now() - a); n++;
    if (!r.ok) refus[r.error] = (refus[r.error] ?? 0) + 1;
  }
}
durees.sort((a, b) => a - b);
console.log(`${n} actions : moyenne ${(durees.reduce((a, b) => a + b) / n).toFixed(2)} ms, 99 % sous ${durees[Math.floor(n * 0.99)].toFixed(2)} ms, pire ${durees.at(-1).toFixed(1)} ms ; ${(octets / 1e6 / 600 * 8).toFixed(2)} Mbit/s envoyés`, refus);
