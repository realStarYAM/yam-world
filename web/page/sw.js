"use strict";
// Garde le jeu et les lieux déjà visités, pour les retrouver plus vite et sans réseau. Jamais les comptes ni les échanges avec le serveur.
const VERSION = "/*VERSION*/";
const PAGE = "yam-page-" + VERSION, FICHIERS = "yam-fichiers";
const BASE = ["./", "page.css", "langue.js", "page.js", "manifest.webmanifest", "icones/icone-page.webp", "donnees/liste.json"];

self.addEventListener("install", (e) => e.waitUntil(caches.open(PAGE).then((c) => c.addAll(BASE)).then(() => self.skipWaiting())));

self.addEventListener("activate", (e) => e.waitUntil((async () => {
  for (const n of await caches.keys()) if (n.startsWith("yam-") && n !== PAGE && n !== FICHIERS) await caches.delete(n);
  // Les fichiers qui ne servent plus à cette version libèrent leur place.
  const c = await caches.open(PAGE), r = await c.match("donnees/liste.json");
  if (r) {
    const l = await r.json(), utiles = new Set(l.tous.map((f) => new URL(f, self.registration.scope).href)), f = await caches.open(FICHIERS);
    for (const q of await f.keys()) if (!utiles.has(q.url)) await f.delete(q);
  }
  await self.clients.claim();
})()));

self.addEventListener("fetch", (e) => {
  const u = new URL(e.request.url), scope = new URL(self.registration.scope);
  if (e.request.method !== "GET" || u.origin !== scope.origin || e.request.headers.has("range")) return;
  const p = u.pathname.slice(scope.pathname.length);
  if (p.startsWith("api/") || p.startsWith("donnees/musique/") || p === "vroid") return; // le retour de VRoid Hub (api/vroid/callback) n'est jamais gardé
  // Nom avec empreinte : le contenu ne change jamais.
  if (/^(jeu|donnees)\/.*\.[0-9a-f]{10}\.\w+$/.test(p)) {
    e.respondWith(caches.open(FICHIERS).then(async (c) => {
      const la = await c.match(e.request, { ignoreVary: true });
      if (la) return la;
      const r = await fetch(e.request);
      if (r.ok) e.waitUntil(c.put(e.request, r.clone()).catch(() => {}));
      return r;
    }));
    return;
  }
  // Page et liste : la version en ligne d'abord, la copie sans réseau.
  e.respondWith(fetch(e.request).then((r) => {
    if (r.ok) { const copie = r.clone(); e.waitUntil(caches.open(PAGE).then((c) => c.put(e.request, copie))); }
    return r;
  }).catch(async () => (await caches.match(e.request, { ignoreSearch: true })) || (e.request.mode === "navigate" ? caches.match("./") : Response.error())));
});
