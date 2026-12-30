// Essaie le site et le serveur sur cet ordinateur, sans compte Cloudflare ni téléchargement : node Outils/web/local.mjs [port] [dossier du site]
// Les services de Cloudflare (fichiers, D1, objet durable, WebSocket) sont remplacés par de petites imitations. Pour l'essai seulement.
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import crypto from "node:crypto";
import { DatabaseSync } from "node:sqlite";
import { fileURLToPath, pathToFileURL } from "node:url";

const racine = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const TYPES = { ".html": "text/html; charset=utf-8", ".js": "text/javascript; charset=utf-8", ".css": "text/css; charset=utf-8", ".json": "application/json", ".webmanifest": "application/manifest+json", ".svg": "image/svg+xml", ".png": "image/png", ".webp": "image/webp", ".m4a": "audio/mp4" };

/** Fichiers du site, avec les en-têtes de `_headers`. */
function fichiers(site) {
  const regles = [];
  const h = path.join(site, "_headers");
  if (fs.existsSync(h)) for (const l of fs.readFileSync(h, "utf8").split(/\r?\n/)) if (/^\S/.test(l)) regles.push([l.trim(), []]); else if (l.trim()) regles.at(-1)[1].push(l.trim().split(/:\s*(.*)/).slice(0, 2));
  return {
    async fetch(q) {
      const u = new URL(q.url ?? q);
      let p = decodeURIComponent(u.pathname);
      if (p.endsWith("/")) p += "index.html";
      else if (!path.extname(p) && fs.existsSync(path.join(site, p + ".html"))) p += ".html"; // comme chez Cloudflare : /vroid rend vroid.html
      const f = path.join(site, p);
      if (!f.startsWith(site) || !fs.existsSync(f) || !fs.statSync(f).isFile() || p === "/_headers") return new Response("Introuvable", { status: 404 });
      const e = new Headers({ "content-type": TYPES[path.extname(f)] ?? "application/octet-stream", "cache-control": "public, max-age=0, must-revalidate", "accept-ranges": "bytes" });
      for (const [motif, l] of regles) if (new RegExp("^" + motif.replace(/[.]/g, "\\.").replace("*", ".*") + "$").test(u.pathname)) for (const [k, v] of l) e.set(k, v);
      const b = fs.readFileSync(f), r = /^bytes=(\d+)-(\d*)$/.exec(q.headers?.get("range") ?? "");
      if (!r) return new Response(b, { headers: e });
      const a = +r[1], z = r[2] ? +r[2] : b.length - 1;
      e.set("content-range", `bytes ${a}-${z}/${b.length}`);
      return new Response(b.subarray(a, z + 1), { status: 206, headers: e });
    },
  };
}

/** Base D1 sur SQLite. */
export function base(fichier = ":memory:") {
  const db = new DatabaseSync(fichier);
  const m = path.join(racine, "web/serveur/migrations");
  // Comme wrangler : chaque migration ne passe qu'une fois.
  db.exec("CREATE TABLE IF NOT EXISTS d1_migrations (nom TEXT PRIMARY KEY)");
  const deja = new Set(db.prepare("SELECT nom FROM d1_migrations").all().map((x) => x.nom)), ancienne = !deja.size && db.prepare("SELECT 1 AS x FROM sqlite_master WHERE name = 'yamin'").get();
  for (const f of fs.readdirSync(m).sort()) {
    if (deja.has(f)) continue;
    if (!ancienne || f > "0003") db.exec(fs.readFileSync(path.join(m, f), "utf8"));
    db.prepare("INSERT INTO d1_migrations VALUES (?)").run(f);
  }
  const faire = (sql, args) => { const r = db.prepare(sql).run(...args); return { success: true, meta: { changes: Number(r.changes), last_row_id: Number(r.lastInsertRowid) } }; };
  const prep = (sql, args = []) => ({
    lot: () => faire(sql, args),
    bind: (...a) => prep(sql, a),
    async first(col) { const r = db.prepare(sql).get(...args) ?? null; return col && r ? r[col] : r; },
    async all() { return { success: true, results: db.prepare(sql).all(...args) }; },
    async run() { return faire(sql, args); },
  });
  return {
    db,
    prepare: (sql) => prep(sql),
    async batch(l) {
      db.exec("BEGIN");
      // Sans attente entre deux écritures : comme chez Cloudflare, aucun autre lot ne peut s'y glisser.
      try { const r = l.map((s) => s.lot()); db.exec("COMMIT"); return r; }
      catch (e) { db.exec("ROLLBACK"); throw e; }
    },
  };
}

/** Extrémité serveur d'un WebSocket : même usage que chez Cloudflare. */
class Prise extends EventTarget {
  constructor() { super(); this.readyState = 1; this.attente = []; this.sortie = []; }
  accept() { this.ouvert = true; for (const t of this.attente.splice(0)) this.recu(t); }
  send(t) { if (this.readyState !== 1) throw new Error("fermé"); this.envoyer(1, Buffer.from(t)); }
  close(code = 1000, raison = "") {
    if (this.readyState === 3) return;
    this.readyState = 3;
    const b = Buffer.alloc(2 + Buffer.byteLength(raison));
    b.writeUInt16BE(code);
    b.write(raison, 2);
    this.envoyer(8, b);
    this.sock?.end();
  }
  envoyer(op, b) { if (this.ecrire) this.ecrire(op, b); else this.sortie.push([op, b]); }
  recu(t) { if (!this.ouvert) this.attente.push(t); else this.dispatchEvent(Object.assign(new Event("message"), { data: t })); }
  fini(code) { if (this.readyState === 3 && this.dit) return; this.dit = true; this.readyState = 3; this.dispatchEvent(Object.assign(new Event("close"), { code })); }
  brancher(sock) {
    this.sock = sock;
    this.ecrire = (op, b) => {
      const n = b.length, t = n < 126 ? Buffer.from([0x80 | op, n]) : n < 65536 ? Buffer.from([0x80 | op, 126, n >> 8, n & 255]) : (() => { const x = Buffer.alloc(10); x[0] = 0x80 | op; x[1] = 127; x.writeBigUInt64BE(BigInt(n), 2); return x; })();
      sock.write(Buffer.concat([t, b]));
    };
    for (const [op, b] of this.sortie.splice(0)) this.ecrire(op, b);
    if (this.readyState === 3) { sock.end(); return; }
    let tampon = Buffer.alloc(0), morceaux = [];
    sock.on("data", (d) => {
      tampon = Buffer.concat([tampon, d]);
      while (tampon.length >= 2) {
        const fin = tampon[0] & 0x80, op = tampon[0] & 15;
        let n = tampon[1] & 127, p = 2;
        if (n === 126) { if (tampon.length < 4) return; n = tampon.readUInt16BE(2); p = 4; }
        else if (n === 127) { if (tampon.length < 10) return; n = Number(tampon.readBigUInt64BE(2)); p = 10; }
        if (tampon.length < p + 4 + n) return;
        const m = tampon.subarray(p, p + 4), c = Buffer.from(tampon.subarray(p + 4, p + 4 + n));
        for (let i = 0; i < n; i++) c[i] ^= m[i & 3];
        tampon = tampon.subarray(p + 4 + n);
        if (op === 8) { this.close(n >= 2 ? c.readUInt16BE(0) : 1000); this.fini(n >= 2 ? c.readUInt16BE(0) : 1005); return; }
        if (op === 9) { this.ecrire(10, c); continue; }
        if (op === 10) continue;
        morceaux.push(c);
        if (fin) { this.recu(Buffer.concat(morceaux).toString("utf8")); morceaux = []; }
      }
    });
    sock.on("close", () => this.fini(1006));
    sock.on("error", () => this.fini(1006));
  }
}
class WebSocketPair { constructor() { const s = new Prise(); this[0] = { serveur: s }; this[1] = s; } }

/** Démarre tout. Rend l'adresse, l'environnement et de quoi arrêter. */
export async function demarrer({ port = 0, site = path.join(racine, "Builds/Web/site"), fichier = ":memory:", vars = {}, admin } = {}) {
  // Le module « cloudflare:workers » n'existe que chez Cloudflare.
  const { register } = await import("node:module");
  register("data:text/javascript," + encodeURIComponent(`export async function resolve(s, c, n) { return s === "cloudflare:workers" ? { url: "data:text/javascript,export class DurableObject { constructor(ctx, env) { this.ctx = ctx; this.env = env; } }", shortCircuit: true } : n(s, c); }`));
  globalThis.WebSocketPair = WebSocketPair;
  const Vraie = globalThis.Response;
  if (!Vraie.yam) globalThis.Response = class extends Vraie {
    static yam = true;
    constructor(corps, o = {}) {
      super(corps, o.status === 101 ? { ...o, status: 200 } : o);
      if (o.webSocket) { Object.defineProperty(this, "status", { value: 101 }); this.webSocket = o.webSocket; }
      this.manuel = o.encodeBody === "manual";
    }
  };
  const mod = await import(pathToFileURL(path.join(racine, "web/serveur/src/index.js")));
  const env = { ASSETS: fichiers(site), DB: base(fichier), ...vars };
  if (admin) Object.defineProperty(env, "COMPTE_ADMIN", { get: admin });
  const objets = new Map();
  // Images : la petite base intégrée d'un objet durable.
  const images = new DatabaseSync(fichier === ":memory:" ? fichier : fichier + ".photos");
  const sql = { databaseSize: 0, exec(q, ...a) { const s = images.prepare(q), v = a.map((x) => (x instanceof ArrayBuffer ? new Uint8Array(x) : x)); return { toArray: () => s.all(...v), ...(/^SELECT/.test(q) ? {} : { fait: s.run(...v) }) }; } };
  const photos = new mod.Photos({ storage: { sql } }, env);
  env.PHOTOS = { sql, idFromName: (n) => n, get: () => new Proxy({}, { get: (_, k) => async (...a) => photos[k](...a) }) };
  env.MONDE = {
    idFromName: (n) => n,
    get: (n) => {
      if (!objets.has(n)) {
        const attente = [];
        const ctx = { waitUntil: (p) => attente.push(p), blockConcurrencyWhile: (f) => f(), attente };
        objets.set(n, new mod.Monde(ctx, env));
      }
      const o = objets.get(n);
      return new Proxy({}, { get: (_, k) => (k === "fetch" ? (q, i) => o.fetch(q instanceof Request ? q : new Request(q, i)) : k === "then" ? undefined : (...a) => o[k](...a)) });
    },
  };
  const requete = (q, corps) => new Request(`http://${q.headers.host}${q.url}`, { method: q.method, headers: Object.entries(q.headers).filter(([k]) => !k.startsWith(":")).map(([k, v]) => [k, "" + v]), body: corps?.length ? corps : undefined, duplex: "half" });
  const ctx = { waitUntil: (p) => p.catch?.((e) => console.error(e)), passThroughOnException() {} };
  // Comme chez Cloudflare : ces chemins passent d'abord par le programme, les autres sont des fichiers.
  const programme = (p) => /^\/(api|jeu|donnees)\//.test(p) && !p.startsWith("/donnees/musique/") && p !== "/donnees/liste.json";
  const serveur = http.createServer(async (q, s) => {
    const l = [];
    for await (const c of q) l.push(c);
    try {
      const r0 = requete(q, Buffer.concat(l)), r = programme(new URL(r0.url).pathname) ? await mod.default.fetch(r0, env, ctx) : await env.ASSETS.fetch(r0);
      s.writeHead(r.status, Object.fromEntries(r.headers));
      s.end(Buffer.from(await r.arrayBuffer()));
    } catch (e) { console.error(e); s.writeHead(500); s.end(); }
  });
  const prises = new Set();
  serveur.on("upgrade", async (q, sock) => {
    prises.add(sock);
    sock.on("close", () => prises.delete(sock));
    sock.setNoDelay?.(true);
    try {
      const r = await mod.default.fetch(requete(q), env, ctx);
      if (!r.webSocket) { sock.end(`HTTP/1.1 ${r.status} Refus\r\ncontent-length: 0\r\nconnection: close\r\n\r\n`); return; }
      const cle = crypto.createHash("sha1").update(q.headers["sec-websocket-key"] + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11").digest("base64"), pr = r.headers.get("sec-websocket-protocol");
      sock.write(`HTTP/1.1 101 Switching Protocols\r\nupgrade: websocket\r\nconnection: Upgrade\r\nsec-websocket-accept: ${cle}\r\n${pr ? `sec-websocket-protocol: ${pr}\r\n` : ""}\r\n`);
      r.webSocket.serveur.brancher(sock);
    } catch (e) { console.error(e); sock.destroy(); }
  });
  await new Promise((r) => serveur.listen(port, "127.0.0.1", r));
  return { adresse: `http://localhost:${serveur.address().port}`, env, objets, serveur, fermer: () => { for (const p of prises) p.destroy(); for (const o of objets.values()) clearInterval(o.horloge); serveur.closeAllConnections(); serveur.close(); } };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const fichier = path.join(racine, "Builds/Web/essai.sqlite");
  const l = await demarrer({ port: +(process.argv[2] ?? 8787), site: path.resolve(process.argv[3] ?? path.join(racine, "Builds/Web/site")), fichier, vars: { CLE_MODERATION: process.env.CLE_MODERATION ?? "" }, admin: () => { try { return fs.readFileSync(path.join(racine, "Builds/Web/admin-essai.txt"), "utf8"); } catch { return process.env.COMPTE_ADMIN ?? ""; } } });
  console.log("YAM World sur " + l.adresse);
}
