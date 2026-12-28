// Véhicules : garage et géométrie au sol, mêmes règles que Voitures.cs. Cap en radians, 0 vers +y.
import { Cars, has, isNum, int, num, str, obj, arr, clamp, copy } from "./catalogue.js";
import { gap, key } from "./grille.js";

export const REACH = 2.4, WORKSHOP = 9;
export const All = Cars.CARS;
export const def = (id) => (has(All, id) ? All[id] : null);
export const kind = (id) => str(def(id)?.kind, "car");
export const dents = (id) => kind(id) !== "chair"; // une aide à la mobilité ne s'abîme jamais
export const homeSpot = (id) => Cars[kind(id) === "bus" ? "BUS_SPOT" : "GARAGE_SPOT"];
export const noHurt = () => [0, 0, 0, 0];
export const defaultGarage = () => ({ cars: { yamini: 6, fauteuil_rouge: 1, epilot: 3, royal_comfort: 8, cloud_comfort: 2, ichair_pro: 6, q4_etron: 0, bus_cl1m02: 7 }, active: "yamini", styles: {} });
const defaultStyle = (id) => ({ light: kind(id) !== "car" ? 1 : 0, glow: 0, cloth: def(id)?.cloth ?? 0, hurt: noHurt(), lost: 0 });
export const styleOf = (garage, id) => copy(has(garage.styles, id) ? garage.styles[id] : defaultStyle(id));
const whole = (r, k, most, by = 0) => (isNum(r[k]) ? clamp(int(r[k]), 0, most) : by);

export function cleanGarage(raw) {
  const g = defaultGarage();
  if (!obj(raw?.cars)) return g;
  for (const [id, v] of Object.entries(raw.cars)) if (def(id) && isNum(v)) g.cars[id] = clamp(int(v), 0, Cars.PAINTS.length - 1);
  if (has(g.cars, str(raw.active))) g.active = raw.active;
  for (const [id, r] of Object.entries(obj(raw.styles) ?? {})) {
    if (!has(g.cars, id) || !obj(r)) continue;
    const st = defaultStyle(id);
    st.light = whole(r, "light", Cars.LIGHTS.length - 1, st.light);
    st.glow = whole(r, "glow", Cars.GLOWS.length - 1);
    st.cloth = whole(r, "cloth", Cars.CLOTHS.length - 1, st.cloth);
    if (dents(id) && arr(r.hurt).length === 4) { st.hurt = r.hurt.map((v) => clamp(num(v), 0, 1)); st.lost = whole(r, "lost", 15); }
    g.styles[id] = st;
  }
  return g;
}

const forward = (a) => [Math.sin(a), Math.cos(a)], left = (a) => [Math.cos(a), -Math.sin(a)];
export const idOf = (car) => str(car.car, str(car.id));
export const at = (car) => [car.x, car.y];
export const half = (id) => def(id)?.half ?? [1.08, 2.1];
export function door(car) {
  const id = idOf(car), w = half(id)[0], l = left(car.a), f = forward(car.a);
  return kind(id) === "bus" ? [car.x - l[0] * (w + 1.3) + f[0] * Cars.DOOR, car.y - l[1] * (w + 1.3) + f[1] * Cars.DOOR] : [car.x + l[0] * (w + 0.6) + f[0] * 0.2, car.y + l[1] * (w + 0.6) + f[1] * 0.2];
}
/** Distance d'un point à la carrosserie, zéro à l'intérieur. */
export function distance(car, p) {
  const d = [p[0] - car.x, p[1] - car.y], h = half(idOf(car)), l = left(car.a), f = forward(car.a);
  return Math.hypot(Math.max(0, Math.abs(d[0] * l[0] + d[1] * l[1]) - h[0]), Math.max(0, Math.abs(d[0] * f[0] + d[1] * f[1]) - h[1]));
}
export function tiles(car) {
  const cx = Math.floor(car.x), cy = Math.floor(car.y), n = Math.ceil(Math.hypot(...half(idOf(car)))), l = [];
  for (let x = cx - n; x <= cx + n; x++) for (let y = cy - n; y <= cy + n; y++) if (distance(car, [x + 0.5, y + 0.5]) < 0.15) l.push([x, y]);
  return l;
}
/** Case libre la plus proche de la portière, atteignable depuis `from`, ou null. */
export function beside(grid, car, from, taken = null) {
  const gate = door(car), cx = Math.floor(gate[0]), cy = Math.floor(gate[1]), found = [];
  for (let x = cx - 6; x <= cx + 6; x++)
    for (let y = cy - 6; y <= cy + 6; y++) {
      const c = [x + 0.5, y + 0.5];
      if (grid.free([x, y]) && !taken?.has(key([x, y])) && distance(car, c) > 0.3) found.push([Math.fround(gap(c, gate)), [x, y]]);
    }
  const was = grid.has(from) && grid.solid(from);
  if (was) grid.block(from, false);
  let best = null;
  for (const [, t] of found.sort((a, b) => a[0] - b[0]).slice(0, 24)) if (grid.path(from, t).length) { best = t; break; }
  if (was) grid.block(from, true);
  return best;
}
