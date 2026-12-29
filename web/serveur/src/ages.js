// Protection selon l'âge déclaré. La tranche se recalcule à chaque demande : le jour d'un anniversaire, les droits changent seuls.
export const MINIMUM = 10;
export const GENRES = ["garcon", "fille", "autre"];

/** Âge révolu, ou -1 si la date n'existe pas. Seul le format AAAA-MM-JJ est lu. */
export function age(naissance, t) {
  const m = typeof naissance === "string" ? /^(\d{4})-(\d{2})-(\d{2})$/.exec(naissance) : null;
  if (!m) return -1;
  const [a, mois, j] = m.slice(1).map(Number), d = new Date(Date.UTC(a, mois - 1, j)), n = new Date(t * 1000);
  if (a < 1900 || d.getUTCFullYear() !== a || d.getUTCMonth() !== mois - 1 || d.getUTCDate() !== j) return -1;
  const ans = n.getUTCFullYear() - a - (n.getUTCMonth() + 1 < mois || (n.getUTCMonth() + 1 === mois && n.getUTCDate() < j) ? 1 : 0);
  return d > n || ans > 120 ? -1 : ans;
}
/** "" âge inconnu, "petit" moins de 10 ans, "enfant" 10 à 15, "ado" 16 et 17, "adulte" 18 et plus. */
export function tranche(naissance, t) {
  const a = age(naissance, t);
  return a < 0 ? "" : a < MINIMUM ? "petit" : a < 16 ? "enfant" : a < 18 ? "ado" : "adulte";
}
export const ecrit = (g) => g === "ado" || g === "adulte";
/** Messages privés : entre adultes, ou entre personnes de 16 et 17 ans. */
export const correspond = (a, b) => ecrit(a) && a === b;

/** Interactions à deux. tendre : adultes seulement ; proche : jamais entre un adulte et un mineur. */
export const DUOS = { main: {}, calin: { proche: true }, danse: {}, bisou: { tendre: true }, embrasser: { tendre: true }, amour: { tendre: true } };
export function duoPermis(genre, a, b) {
  const d = DUOS[genre];
  if (d.tendre) return a === "adulte" && b === "adulte";
  return !d.proche || (a !== "" && b !== "" && (a === "adulte") === (b === "adulte"));
}
