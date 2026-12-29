// Création, nettoyage et porte-monnaie d'un profil, version 7. Mêmes règles que Profil.cs.
import { D, Worlds, Furniture, Wear, Moves, has, isNum, int, num, str, bool, obj, arr, clamp, copy, cleanLook, defaultLook, area, areaOf, inside, overlaps, flat, kind, price } from "./catalogue.js";
import { M, clean, outdoor } from "./modules.js";
import { cleanGarage, defaultGarage } from "./voitures.js";

export const VERSION = 7, WELCOME = "bienvenue";
const RECEIPTS = 400;
const last = (l, n) => l.slice(Math.max(0, l.length - n));
const page = (n) => ({ in: n, out: 0 });

export const homeItem = (uid, item, x, y, rot) => ({ uid, item, x, y, rot });
const defaultHome = () => ({ name: "", kind: "maison", made: 0, w: D.HOME_SIZE, h: D.HOME_SIZE, floor: 0, wall: 0, open: true, next_uid: 5, items: [homeItem(1, "lit", 0, 0, 0), homeItem(2, "lampe", 1, 0, 0), homeItem(3, "tapis", 4, 3, 0), homeItem(4, "plante", 8, 0, 0)] });

/** Porte au milieu du côté est, comme dans la maison d'origine. */
export const door = (home) => [home.w - 1, Math.trunc(home.h / 2)];
export const homeView = (h) => ({ floor: h.floor, wall: h.wall, w: h.w, h: h.h, out: outdoor(h), kind: h.kind, name: h.name });
/** Vrai si tous les meubles tiennent dans ces dimensions. */
export const fits = (home) => home.items.every((o) => canPlace(home, o.item, o.x, o.y, o.rot, o.uid));
/** Limites, porte dégagée et chevauchement. Les tapis passent sous les meubles. */
export function canPlace(home, item, x, y, rot, ignore = -1) {
  if (!has(Furniture, item) || rot < 0 || rot > 3 || x < 0 || y < 0) return false;
  const r = area(item, x, y, rot), f = flat(item);
  if (r.x + r.w > home.w || r.y + r.h > home.h) return false;
  if (!f && inside(r, ...door(home))) return false;
  return !home.items.some((o) => o.uid !== ignore && flat(o.item) === f && overlaps(r, areaOf(o)));
}

export function expected(p, purse) {
  const b = obj(p.books)?.[purse];
  return obj(b) && int(b.in, -1) >= 0 && int(b.out, -1) >= 0 ? Math.max(-1, int(b.in) - int(b.out)) : -1;
}
export const balanced = (p) => ["coins", "iams"].every((k) => expected(p, k) === p[k]);
export const openBooks = (p) => { p.books = { coins: page(p.coins), iams: page(p.iams) }; };
export const restore = (p) => { for (const k of ["coins", "iams"]) if (expected(p, k) >= 0) p[k] = expected(p, k); };

export const create = (pid) => ({
  version: VERSION, id: pid, name: "", look: defaultLook(), coins: 0, iams: 0, gifts: {}, wear: [], furniture: copy(D.START_FURNITURE), home: defaultHome(),
  world: "", blocked: {}, guided: true, duos: 2, access: 0, ledger: [], books: { coins: page(0), iams: page(0) }, moves: [], orders: [], gift_days: [],
  vip: { until: 0, days: 0, theme: "", bubble: "", card: "" }, bigger: false, lots: [], spins: [], calendars: {}, missions: { active: [], done: {}, total: 0 }, favs: [], recent: [], contest: { week: 0, votes: [], entry: 0 },
  garage: defaultGarage(), day: 0, daily_done: false, iams_today: 0, event_today: 0, strikes: [], muted_until: 0,
});

/** Un profil peut être ancien ou abîmé : on reconstruit tout. */
export function sanitize(raw, pid) {
  const p = create(pid);
  p.name = str(raw.name);
  p.coins = clamp(int(raw.coins), 0, 9999999);
  p.iams = clamp(int(raw.iams), 0, 9999999);
  for (const [k, v] of Object.entries(obj(raw.gifts) ?? {})) if (isNum(v)) p.gifts[k] = v;
  const old = int(raw.version, 1) < 4;
  if (old && p.name !== "" && !has(p.gifts, WELCOME)) p.gifts[WELCOME] = 0;
  for (const id of arr(raw.wear)) if (typeof id === "string" && has(Wear, id) && !p.wear.includes(id)) p.wear.push(id);
  p.look = cleanLook(raw.look, p.wear) ?? p.look;
  p.furniture = {};
  for (const [k, v] of Object.entries(obj(raw.furniture) ?? {})) if (has(Furniture, k) && int(v) > 0) p.furniture[k] = Math.min(int(v), 999);
  clean(p, raw, (h, most, w, tall) => {
    const size = (v, d) => clamp(int(v, d), M.HOME_MIN, most);
    const home = { name: str(h.name).slice(0, 24), kind: has(M.PLACE_KINDS, h.kind) ? h.kind : "maison", made: Math.max(0, int(h.made)), w: size(h.w, w), h: size(h.h, tall), floor: clamp(int(h.floor), 0, D.FLOORS.length - 1), wall: clamp(int(h.wall), 0, D.WALLS.length - 1), open: bool(h.open, true), next_uid: 1, items: [] };
    for (const it of arr(h.items)) if (obj(it) && canPlace(home, str(it.item), int(it.x), int(it.y), int(it.rot))) home.items.push(homeItem(home.items.length + 1, it.item, int(it.x), int(it.y), int(it.rot)));
    home.next_uid = home.items.length + 1;
    return home;
  });
  for (const [k, v] of Object.entries(obj(raw.blocked) ?? {})) p.blocked[k] = str(v);
  p.ledger = last(arr(raw.ledger).filter(obj).map((e) => entry(num(e.t), int(e.delta), str(e.why), str(e.cur))), 60);
  if (old && p.name === "") { p.coins = 0; p.ledger = []; }
  openBooks(p);
  for (const k of ["coins", "iams"]) { const n = expected(raw, k); if (n >= 0) { p[k] = n; p.books[k] = { in: int(raw.books[k].in), out: int(raw.books[k].out) }; } }
  for (const id of arr(raw.moves)) if (typeof id === "string" && has(Moves, id) && !p.moves.includes(id)) p.moves.push(id);
  p.orders = last(arr(raw.orders).filter((o) => obj(o) && str(o.id) !== "").map((o) => ({ id: o.id, item: str(o.item), cur: str(o.cur), price: int(o.price), t: int(o.t) })), RECEIPTS);
  p.gift_days = last(arr(raw.gift_days).filter(isNum).map((d) => int(d)), RECEIPTS);
  p.garage = cleanGarage(raw.garage);
  p.world = Worlds.includes(raw.world) ? raw.world : "";
  p.guided = bool(raw.guided, true);
  p.duos = clamp(int(raw.duos, 2), 0, 2);
  p.access = clamp(int(raw.access), 0, 3);
  for (const k of ["day", "iams_today", "event_today"]) p[k] = Math.max(0, int(raw[k]));
  p.daily_done = bool(raw.daily_done);
  p.strikes = arr(raw.strikes).filter(isNum);
  p.muted_until = num(raw.muted_until);
  return p;
}

function entry(t, delta, why, cur = "") {
  const e = { t: Math.trunc(t), delta, why };
  if (cur === "iams") e.cur = cur;
  return e;
}

/** Profils aux soldes illimités : seulement celui du compte ADMIN, et seulement en mémoire. Rien n'en est écrit dans le profil. */
export const illimites = new WeakSet();

/** `cur` : "" pour les YAMS, "iams" pour les IAMS. Un solde illimité ne bouge jamais, ses mouvements restent dans l'historique. */
export function pay(p, delta, why, now, cur = "") {
  const k = cur === "iams" ? "iams" : "coins";
  if (!illimites.has(p)) {
    if (p[k] + delta < 0) return false;
    p[k] += delta;
    p.books[k][delta > 0 ? "in" : "out"] += Math.abs(delta);
  }
  p.ledger.push(entry(now, delta, why, cur));
  if (p.ledger.length > 60) p.ledger = last(p.ledger, 60);
  return true;
}

/** Cadeau de bienvenue, une seule fois par compte. */
export function gift(p, now) {
  if (has(p.gifts, WELCOME)) return false;
  p.gifts[WELCOME] = now;
  pay(p, D.START_COINS, "Cadeau de bienvenue", now);
  pay(p, D.START_IAMS, "Cadeau de bienvenue", now, "iams");
  return true;
}
export function dayGift(p, now) {
  const day = Math.trunc(now / 86400);
  if (p.gift_days.includes(day)) return false;
  p.gift_days = last([...p.gift_days, day], RECEIPTS);
  return pay(p, D.SHOP.gift, "Cadeau du jour, YAM Shop", now);
}
export const receipt = (p, order) => p.orders.find((o) => o.id === order) ?? null;
export const sign = (p, id, item, cur, cost, now) => { p.orders = last([...p.orders, { id, item, cur, price: cost, t: Math.trunc(now) }], RECEIPTS); };

/** Exemplaires possédés d'un article. */
export function count(p, id) {
  switch (kind(id)) {
    case "wear": return price(id) === 0 || p.wear.includes(id) ? 1 : 0;
    case "furniture": return has(p.furniture, id) ? p.furniture[id] : 0;
    case "move": return p.moves.includes(id) ? 1 : 0;
    case "car": return has(p.garage.cars, id) ? 1 : 0;
    default: return 0;
  }
}
export function rollDay(p, now) {
  const day = Math.trunc(now / 86400);
  if (day <= p.day && day >= p.day - 2) return;
  Object.assign(p, { day, daily_done: false, iams_today: 0, event_today: 0 });
}

const LIMITS = {
  duo: [8, 0.5], aide: [8, 0.5], aide_mode: [8, 0.5], chat: [4, 0.5], quick: [4, 0.5], emote: [5, 1], move: [12, 6], run: [12, 6], car_move: [24, 15], car_hit: [5, 2], report: [3, 0.02], travel: [5, 0.5], create_profile: [6, 0.2], set_look: [6, 0.5], yamin_publier: [3, 0.01], yamin_commenter: [5, 0.1], yamin_ecrire: [8, 0.4], yamin_demander: [8, 0.02], yamin_chercher: [5, 0.2], yamin_billet: [4, 0.15], yamin_signaler: [4, 0.02], explorer: [8, 1.5], place_view: [8, 1], wheel_spin: [3, 0.1], mission_photo: [4, 0.2], home_size: [10, 1.5], yamin_lier: [5, 0.02], yamin_inviter: [5, 0.05], "*": [20, 8] };
/** Seau à jetons par catégorie d'action. */
export class Debit {
  b = new Map();
  allow(action, now) {
    const k = has(LIMITS, action) ? action : "*", [cap, rate] = LIMITS[k], was = this.b.get(k) ?? [cap, now];
    const n = Math.min(cap, was[0] + Math.max(0, now - was[1]) * rate), ok = n >= 1;
    this.b.set(k, [ok ? n - 1 : n, now]);
    return ok;
  }
}
