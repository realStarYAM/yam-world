// Assemble la version Web : le jeu compilé par Unity, ses données découpées et compressées, la page et la PWA.
//   node Outils/web/preparer.mjs [dossier du jeu] [dossier de sortie]
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import crypto from "node:crypto";
import { promisify } from "node:util";
import { fileURLToPath } from "node:url";
import { spawnSync } from "node:child_process";

// La compression la plus forte est lente : dix fichiers à la fois. Ce réglage ne se fait qu'au lancement de Node.
if (!process.env.UV_THREADPOOL_SIZE) process.exit(spawnSync(process.execPath, process.argv.slice(1), { stdio: "inherit", env: { ...process.env, UV_THREADPOOL_SIZE: "10" } }).status ?? 1);

const br = promisify(zlib.brotliCompress), K = zlib.constants;
const racine = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const jeu = path.resolve(process.argv[2] ?? path.join(racine, "Builds/Web/jeu"));
const sortie = path.resolve(process.argv[3] ?? path.join(racine, "Builds/Web/site"));
const source = path.join(racine, "Assets/StreamingAssets/yam");
const reserve = path.join(racine, "Builds/Web/reserve"); // fichiers déjà compressés, repris tels quels tant que leur contenu ne change pas
const LIMITE = 25 * 1024 * 1024; // un fichier au plus, chez Cloudflare

const empreinte = (b) => crypto.createHash("sha256").update(b).digest("hex").slice(0, 10);
const tous = [];
let brut = 0, serre = 0;

/** Rien de privé ne doit partir : ni secret, ni SDK de pixiv. */
function controler(nom, b) {
  for (const mot of ['client_secret":', "Pixiv.VroidSdk", "credential.json"]) if (b.includes(mot)) throw new Error(`« ${mot} » trouvé dans ${nom} : publication refusée.`);
}

async function publier(dossier, nom, b, qualite = 11) {
  const ext = path.extname(nom), nu = `${dossier}/${nom.slice(0, -ext.length)}.${empreinte(b)}${ext}`;
  const garde = path.join(reserve, crypto.createHash("sha256").update(b).digest("hex") + ".br");
  const pret = fs.existsSync(garde);
  if (!pret) controler(nom, b);
  const c = pret ? fs.readFileSync(garde) : await br(b, { params: { [K.BROTLI_PARAM_QUALITY]: qualite, [K.BROTLI_PARAM_LGWIN]: 24, [K.BROTLI_PARAM_SIZE_HINT]: b.length } });
  if (c.length > LIMITE) throw new Error(`${nom} dépasse 25 Mo une fois compressé.`);
  if (!pret) {
    fs.mkdirSync(reserve, { recursive: true });
    fs.writeFileSync(garde + ".tmp", c);
    fs.renameSync(garde + ".tmp", garde);
  }
  const vers = path.join(sortie, nu + ".br");
  fs.mkdirSync(path.dirname(vers), { recursive: true });
  fs.writeFileSync(vers, c);
  brut += b.length;
  serre += c.length;
  tous.push(nu);
  return { nom: nu, taille: c.length };
}

/** Lot de petits fichiers : YAML, nombre, puis pour chacun la longueur du nom, le nom, la longueur et le contenu. */
function lot(fichiers) {
  const p = [Buffer.from("YAML"), Buffer.alloc(4)];
  p[1].writeInt32LE(fichiers.length);
  for (const f of fichiers) {
    const n = Buffer.from(f), b = fs.readFileSync(path.join(source, f)), t = Buffer.alloc(2), l = Buffer.alloc(4);
    t.writeUInt16LE(n.length);
    l.writeInt32LE(b.length);
    p.push(t, n, l, b);
  }
  return Buffer.concat(p);
}

const liste = fs.readdirSync(source, { recursive: true }).map((f) => f.replaceAll("\\", "/")).filter((f) => !f.endsWith(".meta") && fs.statSync(path.join(source, f)).isFile()).sort();
const range = (f) => {
  if (/^avatars\/.*\.vrm$|^fashion\/.*\.vrm$|^vehicules\/.*\.glb$|^salles\/.*\.glb$|^langues\/|^polices\//.test(f)) return ""; // à la demande
  if (f.startsWith("meubles/")) return "meubles";
  if (f.startsWith("fashion/vignettes/") || /^avatars\/.*\.png$/.test(f)) return "vignettes";
  return "socle";
};

fs.rmSync(sortie, { recursive: true, force: true });
fs.mkdirSync(path.join(sortie, "donnees"), { recursive: true });

const build = path.join(jeu, "Build");
const un = (fin) => {
  const l = fs.readdirSync(build).filter((f) => f.endsWith(fin));
  if (l.length !== 1) throw new Error(`Un seul fichier ${fin} est attendu dans ${build}, ${l.length} trouvé(s).`);
  return fs.readFileSync(path.join(build, l[0]));
};
const [loader, framework, data, code] = await Promise.all([publier("jeu", "loader.js", un(".loader.js")), publier("jeu", "framework.js", un(".framework.js")), publier("jeu", "jeu.data", un(".data")), publier("jeu", "jeu.wasm", un(".wasm"))]);

const parLot = Map.groupBy(liste, range);
const fichiers = Object.fromEntries(await Promise.all((parLot.get("") ?? []).map(async (f) => [f, (await publier("donnees", f, fs.readFileSync(path.join(source, f)))).nom.slice(8)])));
const lots = {};
const tailles = {};
for (const nom of ["socle", "meubles", "vignettes"]) {
  const r = await publier("donnees", nom + ".lot", lot(parLot.get(nom)));
  lots[nom] = r.nom.slice(8);
  tailles[nom] = r.taille;
}

// Musiques : déjà compressées, lues directement par le navigateur, avec reprise au milieu du fichier.
const directs = {};
for (const f of fs.readdirSync(path.join(racine, "web/musique"))) {
  const b = fs.readFileSync(path.join(racine, "web/musique", f)), ext = path.extname(f), nu = `musique/${f.slice(0, -ext.length)}.${empreinte(b)}${ext}`;
  fs.mkdirSync(path.join(sortie, "donnees/musique"), { recursive: true });
  fs.writeFileSync(path.join(sortie, "donnees", nu), b);
  directs["musique/" + f] = nu;
}

const version = /bundleVersion: (.+)/.exec(fs.readFileSync(path.join(racine, "ProjectSettings/ProjectSettings.asset"), "utf8"))[1].trim();
fs.writeFileSync(path.join(sortie, "donnees/liste.json"), JSON.stringify({ version, fichiers, lots, directs, tous }));

fs.cpSync(path.join(racine, "web/page"), sortie, { recursive: true });
const js = path.join(sortie, "page.js"), sw = path.join(sortie, "sw.js");
fs.writeFileSync(js, fs.readFileSync(js, "utf8").replace("/*JEU*/null", JSON.stringify({ version, loader: loader.nom, framework: framework.nom, data: data.nom, code: code.nom })));
fs.writeFileSync(sw, fs.readFileSync(sw, "utf8").replace("/*VERSION*/", empreinte(Buffer.concat([Buffer.from(tous.join()), ...["index.html", "page.css", "langue.js", "page.js"].map((f) => fs.readFileSync(path.join(sortie, f)))]))));

const mo = (n) => (n / 1e6).toFixed(1) + " Mo";
const depart = loader.taille + framework.taille + data.taille + code.taille + tailles.socle + tailles.meubles;
console.log(`Jeu : code ${mo(code.taille)}, données ${mo(data.taille)}, liaison ${mo(framework.taille)}`);
console.log(`Lots : ${Object.entries(tailles).map(([n, t]) => `${n} ${mo(t)}`).join(", ")}`);
console.log(`Avant d'entrer : ${mo(depart)}, plus le lieu et l'avatar. En tout : ${mo(brut)} deviennent ${mo(serre)}, ${tous.length} fichiers.`);
