// Contrôle strict d'une capture : exactement la forme que produit YAM Camera. Une photo de téléphone, une capture d'écran ou un fichier
// retouché portent presque toujours autre chose (EXIF, profil de couleur, commentaire, JPEG progressif) et sont refusés.
export const POIDS = 400 * 1024;

/** { large, haut } si l'image est acceptée, sinon null. */
export function lire(o) {
  if (o.length < 500 || o.length > POIDS || o[0] !== 0xff || o[1] !== 0xd8 || o.at(-2) !== 0xff || o.at(-1) !== 0xd9) return null;
  let i = 2, taille = null;
  while (i + 4 <= o.length) {
    if (o[i] !== 0xff) return null;
    const m = o[i + 1], n = (o[i + 2] << 8) | o[i + 3], d = i + 4;
    if (n < 2 || i + 2 + n > o.length) return null;
    if (m === 0xe0) { if (i !== 2 || String.fromCharCode(...o.subarray(d, d + 4)) !== "JFIF" || n > 16) return null; }
    else if (m === 0xc0) {
      if (taille || n !== 17 || o[d] !== 8 || o[d + 5] !== 3) return null;
      taille = { haut: (o[d + 1] << 8) | o[d + 2], large: (o[d + 3] << 8) | o[d + 4] };
    } else if (m === 0xda) {
      if (!taille) return null;
      // Après les données de l'image, il ne reste que la marque de fin.
      for (let j = i + 2 + n; j < o.length - 1; j++) if (o[j] === 0xff && o[j + 1] !== 0 && !(o[j + 1] >= 0xd0 && o[j + 1] <= 0xd7)) return j === o.length - 2 && bonne(taille) ? taille : null;
      return null;
    } else if (m !== 0xdb && m !== 0xc4 && m !== 0xdd) return null;
    i += 2 + n;
  }
  return null;
}
const bonne = ({ large, haut }) => large >= 200 && haut >= 200 && large <= 1600 && haut <= 1600 && large / haut <= 4 && haut / large <= 4;
