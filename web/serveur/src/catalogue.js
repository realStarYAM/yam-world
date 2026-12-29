// Mêmes données que le jeu : prix, lieux, objets et textes ne sont écrits qu'une fois.
import data from "../../../Assets/StreamingAssets/yam/catalogue.json" with { type: "json" };
import cars from "../../../Assets/StreamingAssets/yam/vehicules.json" with { type: "json" };
import ville from "../../../Assets/StreamingAssets/yam/ville.json" with { type: "json" };

export const D = data, Cars = cars, Ville = ville;
export const Wear = data.WEAR, Furniture = data.FURNITURE, Moves = data.MOVES, Rooms = data.ROOMS, Games = data.GAMES;
// Gestes ajoutés au catalogue par le jeu (Gestes.cs), puis ceux de YAM Shop.
export const GESTES = ["hello", "bigwave", "point", "dance_swing", "dance_hiphop", "dance_gangnam", "dance_uprock", "dance_footwork", "dance_freeze", "dance_breakend"];
export const Emotes = new Set([...Object.keys(data.EMOTES), ...GESTES, ...Object.keys(Moves)]);

/** Mondes par langue. Le français garde les lieux d'origine ; ailleurs, « en:plaza » est la place du monde anglais. */
export const Worlds = data.WORLDS;
export const baseOf = (id) => (Object.hasOwn(Rooms, id) ? (Rooms[id].base ?? id) : id);
export const worldOf = (id) => (Object.hasOwn(Rooms, id) ? (Rooms[id].lang ?? Worlds[0]) : "");
export const local = (lang, base) => (Worlds.indexOf(lang) > 0 ? `${lang}:${base}` : base);

export const has = (o, k) => o != null && Object.hasOwn(o, k);
export const isNum = (v) => typeof v === "number" && Number.isFinite(v);
export const int = (v, d = 0) => (isNum(v) ? Math.trunc(Math.max(-2147483648, Math.min(2147483647, v))) : d);
export const num = (v, d = 0) => (isNum(v) ? v : d);
export const str = (v, d = "") => (typeof v === "string" ? v : d);
export const bool = (v, d = false) => (typeof v === "boolean" ? v : d);
export const obj = (v) => (v !== null && typeof v === "object" && !Array.isArray(v) ? v : null);
export const arr = (v) => (Array.isArray(v) ? v : []);
export const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
export const copy = (v) => structuredClone(v);

export const thing = (id) => (has(Furniture, id) ? Furniture[id] : data.UNKNOWN_THING);
export const flat = (id) => thing(id).flat === true;
export function area(item, x, y, rot) {
  const [w, h] = thing(item).size;
  return rot % 2 === 1 ? { x, y, w: h, h: w } : { x, y, w, h };
}
export const areaOf = (it) => area(it.item, it.x, it.y, it.rot);
export const inside = (r, x, y) => x >= r.x && y >= r.y && x < r.x + r.w && y < r.y + r.h;
export const overlaps = (a, b) => a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h;

export const kind = (id) => (has(Wear, id) ? "wear" : has(Furniture, id) ? "furniture" : has(Moves, id) ? "move" : has(Cars.CARS, id) ? "car" : "");
export const article = (id) => (has(Wear, id) ? Wear[id] : has(Furniture, id) ? Furniture[id] : has(Moves, id) ? Moves[id] : has(Cars.CARS, id) ? Cars.CARS[id] : null);
/** Prix en YAMS (`cur` vide) ou en IAMS. Zéro ou moins : pas en vente. */
export function price(id, cur = "") {
  const yams = article(id)?.price ?? -1;
  return cur === "iams" && yams > 0 ? yams * data.SHOP.iams_rate : yams;
}

export function eventAt(unix) {
  const slot = Math.trunc(unix / data.EVENT_LENGTH);
  return { ...data.EVENTS[slot % data.EVENTS.length], ends_at: (slot + 1) * data.EVENT_LENGTH };
}
/** Sol de la ville : r route, l parking, w trottoir, g herbe, p place. */
export const cityKind = (x, y) => ville.kinds[y][x];

/** Tenue saine : clés connues, bornes respectées, objets possédés. Null si une valeur est invalide. */
export function cleanLook(raw, owned) {
  if (!obj(raw)) return null;
  const look = {}, by = data.DEFAULT_LOOK;
  const get = (k) => (has(raw, k) ? raw[k] : data.NEW_LOOK_KEYS.includes(k) ? by[k] : null);
  for (const [k, n] of Object.entries(data.COLOR_KEYS)) {
    const v = get(k);
    if (!isNum(v) || int(v) < 0 || int(v) >= n) return null;
    look[k] = int(v);
  }
  for (const slot of data.SLOTS) {
    const id = get(slot);
    if (typeof id !== "string") return null;
    const w = has(Wear, id) ? Wear[id] : null;
    if (id === "" && data.OPTIONAL_SLOTS.includes(slot)) look[slot] = "";
    else if (w && w.slot === slot && (w.price === 0 || owned.includes(id))) look[slot] = id;
    else return null;
  }
  // Un fauteuil roulant remplace les béquilles, le déambulateur ou la canne.
  if (look.chair !== "") look.aid = "";
  return look;
}
export const defaultLook = () => copy(data.DEFAULT_LOOK);
