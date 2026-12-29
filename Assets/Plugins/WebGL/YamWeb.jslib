// Pont entre le jeu et le navigateur : fichiers, sauvegarde, musiques, thème et liaison avec le serveur.
mergeInto(LibraryManager.library, {
  $YamWeb: {
    resultat: "",
    sons: {},
    liens: {},
    texte: function (s) {
      var n = lengthBytesUTF8(s) + 1, p = _malloc(n);
      stringToUTF8(s, p, n);
      return p;
    }
  },

  // --- Page ---
  YamEntree: function () { return !window.yam || window.yam.entree ? 1 : 0; },
  YamPret: function () { if (window.yam && window.yam.pret) window.yam.pret(); },
  YamSombre: function () { return window.matchMedia && matchMedia("(prefers-color-scheme: dark)").matches ? 1 : 0; },
  YamCalme: function () { return window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches ? 1 : 0; },
  YamMemoire: function () { return navigator.deviceMemory || 0; },
  YamOuvrir__deps: ["$YamWeb"],
  YamOuvrir: function (url) { window.open(UTF8ToString(url), "_blank", "noopener"); },

  // --- Retour de VRoid Hub : la page de retour, ouverte dans un autre onglet du même site, remet sa réponse ici ---
  YamHub__deps: ["$YamWeb"],
  YamHub: function () {
    if (!YamWeb.hub && window.BroadcastChannel) {
      YamWeb.hub = new BroadcastChannel("yam-vroid");
      YamWeb.hubDit = "";
      YamWeb.hub.onmessage = function (m) {
        var d = m.data;
        if (!d || typeof d.code !== "string" || typeof d.etat !== "string") return;
        YamWeb.hubDit = d.etat + "." + d.code;
        YamWeb.hub.postMessage("recu:" + d.etat);
      };
    }
    var r = YamWeb.hubDit || "";
    YamWeb.hubDit = "";
    return YamWeb.texte(r);
  },

  // --- Langue : la même pour la page et pour le jeu ---
  YamLangue__deps: ["$YamWeb"],
  YamLangue: function () { return YamWeb.texte(window.yamLangue ? window.yamLangue.id : ""); },
  YamParler: function (id) { if (window.yamLangue) window.yamLangue.choisir(UTF8ToString(id)); },

  YamCopier: function (t) { if (navigator.clipboard) navigator.clipboard.writeText(UTF8ToString(t)).catch(function () {}); },

  YamTelecharger: function (nom, p, n) {
    var name = UTF8ToString(nom), f = new File([HEAPU8.slice(p, p + n)], name, { type: "image/png" });
    window.yamFichier = { nom: name, taille: n };
    var lien = function () {
      var a = document.createElement("a"), u = URL.createObjectURL(f);
      a.href = u; a.download = name; a.style.display = "none";
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(function () { URL.revokeObjectURL(u); }, 60000);
    };
    // iPhone et iPad : la feuille de partage propose « Enregistrer l'image ».
    var apple = /iPad|iPhone|Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints;
    if (apple && navigator.canShare && navigator.canShare({ files: [f] })) navigator.share({ files: [f] }).catch(function (e) { if (e.name !== "AbortError") lien(); });
    else lien();
  },

  // --- Sauvegarde : le dossier du jeu vit dans IndexedDB ---
  YamGarder: function () {
    if (window.yamGarde) { window.yamGarde = 2; return; }
    window.yamGarde = 1;
    var tour = function () {
      FS.syncfs(false, function (e) {
        if (e) console.warn("YAM sauvegarde : " + e);
        var encore = window.yamGarde === 2;
        window.yamGarde = 0;
        if (encore) { window.yamGarde = 1; tour(); }
      });
    };
    tour();
  },
  YamDurable: function () { if (navigator.storage && navigator.storage.persist) navigator.storage.persist(); },
  YamGuetter: function () {
    var dire = function () { if (document.visibilityState === "hidden") SendMessage("Jeu", "Cache"); };
    document.addEventListener("visibilitychange", dire);
    window.addEventListener("pagehide", function () { SendMessage("Jeu", "Cache"); });
  },

  // --- Choix d'un fichier ---
  YamChoisir__deps: ["$YamWeb"],
  YamChoisir: function (dossier, types) {
    var dir = UTF8ToString(dossier), e = document.createElement("input");
    YamWeb.resultat = "";
    e.type = "file";
    // iPhone et iPad ne connaissent pas ces extensions : tout est proposé, le jeu contrôle ensuite.
    if (!/iPad|iPhone|Macintosh/.test(navigator.userAgent) || !navigator.maxTouchPoints) e.accept = UTF8ToString(types);
    e.style.display = "none";
    document.body.appendChild(e);
    var fin = function (r) { YamWeb.resultat = r; e.remove(); };
    e.addEventListener("cancel", function () { fin("annule"); });
    e.addEventListener("change", function () {
      var f = e.files[0];
      if (!f) return fin("annule");
      if (f.size > 150 * 1024 * 1024) return fin("lourd");
      f.arrayBuffer().then(function (b) {
        var vers = dir + "/" + f.name.replace(/[\/\\]/g, "_");
        FS.writeFile(vers, new Uint8Array(b));
        fin(vers);
      }).catch(function () { fin("erreur"); });
    });
    e.click();
  },
  YamResultat__deps: ["$YamWeb"],
  YamResultat: function () { return YamWeb.texte(YamWeb.resultat); },

  // --- Musiques : lues au fil de l'eau par le navigateur, sans passer par la mémoire du jeu ---
  YamSon__deps: ["$YamWeb"],
  YamSon: function (id, url) {
    var s = YamWeb.sons[id];
    if (s) { s.pause(); s.removeAttribute("src"); s.load(); }
    var a = YamWeb.sons[id] = new Audio();
    a.preload = "auto";
    a.src = UTF8ToString(url);
  },
  YamSonJouer__deps: ["$YamWeb"],
  YamSonJouer: function (id) {
    var a = YamWeb.sons[id];
    if (!a) return;
    var p = a.play();
    // Lecture refusée avant le premier geste : elle repart au suivant.
    if (p) p.catch(function (e) {
      if (e.name !== "NotAllowedError") return;
      var encore = function () { window.removeEventListener("pointerdown", encore, true); if (YamWeb.sons[id] === a && a.yamVeut) a.play().catch(function () {}); };
      window.addEventListener("pointerdown", encore, true);
    });
    a.yamVeut = true;
  },
  YamSonPause__deps: ["$YamWeb"],
  YamSonPause: function (id) { var a = YamWeb.sons[id]; if (a) { a.yamVeut = false; a.pause(); } },
  YamSonVolume__deps: ["$YamWeb"],
  YamSonVolume: function (id, v) { var a = YamWeb.sons[id]; if (a) { a.volume = Math.max(0, Math.min(1, v)); a.muted = v <= 0; } },
  YamSonTemps__deps: ["$YamWeb"],
  YamSonTemps: function (id) { var a = YamWeb.sons[id]; return a ? a.currentTime : 0; },
  YamSonDuree__deps: ["$YamWeb"],
  YamSonDuree: function (id) { var a = YamWeb.sons[id]; return a && a.duration && isFinite(a.duration) ? a.duration : 1e6; },
  YamSonAller__deps: ["$YamWeb"],
  YamSonAller: function (id, t) { var a = YamWeb.sons[id]; if (a) a.currentTime = t; },
  // 0 attente, 1 prêt, 2 joue, 3 fini, 4 erreur
  YamSonEtat__deps: ["$YamWeb"],
  YamSonEtat: function (id) {
    var a = YamWeb.sons[id];
    if (!a || a.error) return 4;
    if (a.ended) return 3;
    if (!a.paused && a.readyState >= 3) return 2;
    return a.readyState >= 3 ? 1 : 0;
  },
  YamSonFin__deps: ["$YamWeb"],
  YamSonFin: function (id) { var a = YamWeb.sons[id]; if (a) { a.yamVeut = false; a.pause(); a.removeAttribute("src"); a.load(); delete YamWeb.sons[id]; } },

  // --- Liaison avec le serveur ---
  YamLien__deps: ["$YamWeb"],
  YamLien: function (id, url, jeton) {
    var l = YamWeb.liens[id] = { file: [], etat: 0 };
    try {
      // Le jeton voyage dans l'en-tête de protocole, jamais dans l'adresse.
      var w = l.w = new WebSocket(UTF8ToString(url), ["yam1", UTF8ToString(jeton)]);
      w.onopen = function () { l.etat = 1; };
      w.onmessage = function (m) { if (typeof m.data === "string") l.file.push(m.data); };
      w.onclose = function (e) { l.etat = 2; l.code = e.code; };
    } catch (e) { l.etat = 2; l.code = 0; }
  },
  YamLienEtat__deps: ["$YamWeb"],
  YamLienEtat: function (id) { var l = YamWeb.liens[id]; return l ? l.etat : 2; },
  YamLienCode__deps: ["$YamWeb"],
  YamLienCode: function (id) { var l = YamWeb.liens[id]; return l && l.code || 0; },
  YamLienLire__deps: ["$YamWeb"],
  YamLienLire: function (id) { var l = YamWeb.liens[id]; return YamWeb.texte(l && l.file.length ? l.file.shift() : ""); },
  YamLienDire__deps: ["$YamWeb"],
  YamLienDire: function (id, t) { var l = YamWeb.liens[id]; if (l && l.etat === 1) l.w.send(UTF8ToString(t)); },
  YamLienFin__deps: ["$YamWeb"],
  YamLienFin: function (id) { var l = YamWeb.liens[id]; if (l && l.w) { l.w.onclose = null; l.w.onmessage = null; l.w.close(1000); } delete YamWeb.liens[id]; }
});
