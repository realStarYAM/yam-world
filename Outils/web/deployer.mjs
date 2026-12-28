// Publie YAM World chez Cloudflare. Lancé par GitHub Actions, ou à la main : node Outils/web/deployer.mjs
// Attend CLOUDFLARE_API_TOKEN et CLOUDFLARE_ACCOUNT_ID dans l'environnement. Ils ne sont jamais écrits ni affichés.
import fs from "node:fs";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { controler } from "./controler.mjs";

const racine = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../.."), serveur = path.join(racine, "web/serveur");
const VERSION = process.env.WRANGLER ?? "wrangler@4", BASE = "yam-world", CONF = "wrangler.publie.json";
const sec = process.argv.includes("--essai");

function wrangler(args, muet = false) {
  const r = spawnSync("npx", ["--yes", VERSION, ...args], { cwd: serveur, encoding: "utf8", shell: process.platform === "win32", env: { ...process.env, WRANGLER_SEND_METRICS: "false", CI: "true" }, stdio: ["ignore", "pipe", "inherit"], maxBuffer: 64 << 20 });
  if (!muet) process.stdout.write(r.stdout ?? "");
  if (r.status !== 0) { if (muet) process.stderr.write(r.stdout ?? ""); throw new Error(`« wrangler ${args.slice(0, 3).join(" ")} » a échoué.`); }
  return r.stdout;
}

const c = controler();
if (c.erreurs.length) { c.erreurs.forEach((e) => console.error(e)); process.exit(1); }
console.log(`Site : ${c.nombre} fichiers, le plus grand fait ${(c.grand[1] / 1048576).toFixed(1)} Mio sur 25.`);

const conf = JSON.parse(fs.readFileSync(path.join(serveur, "wrangler.jsonc"), "utf8").replace(/^\s*\/\/.*$/gm, ""));
if (sec) {
  // Essai : tout est assemblé et vérifié, rien n'est envoyé, aucun compte n'est nécessaire.
  wrangler(["deploy", "--dry-run", "--outdir", path.join(racine, "Builds/Web/essai-cloudflare")]);
  process.exit(0);
}
for (const k of ["CLOUDFLARE_API_TOKEN", "CLOUDFLARE_ACCOUNT_ID"]) if (!process.env[k]) { console.error(`Il manque ${k}.`); process.exit(1); }

// La base est créée au premier déploiement, puis retrouvée par son nom.
const trouver = () => JSON.parse(wrangler(["d1", "list", "--json"], true)).find((d) => d.name === BASE)?.uuid;
let id = trouver();
if (!id) { wrangler(["d1", "create", BASE], true); id = trouver(); }
if (!id) throw new Error("La base D1 est introuvable.");
conf.d1_databases[0].database_id = id;
fs.writeFileSync(path.join(serveur, CONF), JSON.stringify(conf));
try {
  wrangler(["d1", "migrations", "apply", BASE, "--remote", "--config", CONF]);
  const sortie = wrangler(["deploy", "--config", CONF]);
  const adresse = process.env.ADRESSE || /https:\/\/[\w.-]+\.workers\.dev/.exec(sortie)?.[0];
  if (!adresse) { console.log("Publié. Adresse non reconnue : vérification à faire à la main."); process.exit(0); }
  // Une première adresse workers.dev met parfois une minute à répondre.
  let dernier = "";
  for (let i = 0; i < 12; i++) {
    try {
      const jeu = JSON.parse(fs.readFileSync(path.join(racine, "Builds/Web/site/donnees/liste.json"), "utf8")).tous.find((f) => f.endsWith(".wasm"));
      const [page, sante, code] = await Promise.all([fetch(adresse + "/"), fetch(adresse + "/api/sante"), fetch(`${adresse}/${jeu}`, { method: "HEAD" })]);
      if (page.ok && sante.ok && (await sante.json()).ok && code.ok && code.headers.get("content-type") === "application/wasm") {
        console.log("YAM World répond : " + adresse);
        if (process.env.GITHUB_STEP_SUMMARY) fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, `YAM World est en ligne : ${adresse}\n`);
        process.exit(0);
      }
      dernier = `page ${page.status}, serveur ${sante.status}, jeu ${code.status}`;
    } catch (e) { dernier = e.message; }
    await new Promise((r) => setTimeout(r, 10000));
  }
  console.error("Publié, mais le site ne répond pas encore : " + dernier);
  process.exitCode = 1;
} finally { fs.rmSync(path.join(serveur, CONF), { force: true }); }
