// Vérifie que le site tient dans l'offre gratuite de Cloudflare et ne contient rien de privé : node Outils/web/controler.mjs [dossier]
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";

const racine = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const FICHIER = 25 * 1024 * 1024, NOMBRE = 20000; // par fichier, et par version publiée
const PRIVE = ['client_secret":', "VROID_CLIENT_SECRET=", "Pixiv.VroidSdk", "credential.json"];

export function controler(site = path.join(racine, "Builds/Web/site")) {
  const erreurs = [], l = [];
  for (const f of fs.readdirSync(site, { recursive: true })) {
    const p = path.join(site, f);
    if (!fs.statSync(p).isFile()) continue;
    const b = fs.readFileSync(p), nom = f.replaceAll("\\", "/");
    l.push([nom, b.length]);
    if (b.length > FICHIER) erreurs.push(`${nom} pèse ${(b.length / 1048576).toFixed(1)} Mio, la limite est de 25 Mio.`);
    let clair = b;
    if (nom.endsWith(".br")) try { clair = zlib.brotliDecompressSync(b); } catch { erreurs.push(`${nom} est abîmé.`); }
    for (const m of PRIVE) if (clair.includes(m)) erreurs.push(`${nom} contient « ${m} ».`);
  }
  if (l.length > NOMBRE) erreurs.push(`${l.length} fichiers, la limite est de ${NOMBRE}.`);
  const noms = new Set(l.map(([n]) => n)), liste = JSON.parse(fs.readFileSync(path.join(site, "donnees/liste.json"), "utf8"));
  for (const f of ["index.html", "page.js", "page.css", "vroid.html", "vroid.js", "sw.js", "manifest.webmanifest", "_headers", "icones/icone-32.png", "icones/icone-page.webp", "icones/icone-192.png", "icones/icone-512.png", "icones/icone-masque-512.png", ...liste.tous.map((x) => x + ".br"), ...Object.values(liste.directs).map((x) => "donnees/" + x)]) if (!noms.has(f)) erreurs.push(`${f} manque.`);
  l.sort((a, b) => b[1] - a[1]);
  return { erreurs, nombre: l.length, total: l.reduce((s, [, t]) => s + t, 0), grand: l[0] };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const r = controler(process.argv[2] && path.resolve(process.argv[2]));
  console.log(`${r.nombre} fichiers sur ${NOMBRE}, ${(r.total / 1048576).toFixed(1)} Mio en tout. Le plus grand : ${r.grand[0]}, ${(r.grand[1] / 1048576).toFixed(1)} Mio sur 25.`);
  for (const e of r.erreurs) console.error("Refusé : " + e);
  process.exit(r.erreurs.length ? 1 : 0);
}
