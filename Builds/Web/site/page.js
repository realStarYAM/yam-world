"use strict";
// Page d'accueil : charge le jeu, montre l'avancement, puis attend un geste pour entrer (le navigateur l'exige pour le son).
const JEU = {"version":"0.7.4","loader":"jeu/loader.19f96cc2ea.js","framework":"jeu/framework.912cdf2151.js","data":"jeu/jeu.90197ac1d6.data","code":"jeu/jeu.f493a28bc4.wasm"};
const $ = (id) => document.getElementById(id);
const canvas = $("unity-canvas"), etat = $("etat"), entrer = $("entrer"), installer = $("installer"), aide = $("aide");
const mobile = /iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || navigator.maxTouchPoints > 1 && /Macintosh/.test(navigator.userAgent);
const installe = matchMedia("(display-mode: standalone), (display-mode: fullscreen)").matches || navigator.standalone;

const yam = window.yam = {
  entree: false,
  pret() {
    avance(100);
    yamLangue.ecrire(etat, "Tout est prêt.");
    $("barre").hidden = true;
    entrer.hidden = false;
    entrer.focus();
  },
};

function avance(p) {
  $("barre").setAttribute("aria-valuenow", Math.round(p));
  $("barre").firstElementChild.style.width = p + "%";
}

function echec(texte) {
  $("barre").hidden = true;
  yamLangue.ecrire(etat, texte);
  entrer.hidden = false;
  yamLangue.ecrire(entrer, "Réessayer");
  entrer.onclick = () => location.reload();
}

entrer.onclick = async () => {
  yam.entree = true;
  $("accueil").classList.add("parti");
  document.body.classList.add("entre");
  setTimeout(() => { $("accueil").hidden = true; }, 400);
  canvas.focus();
  if (mobile && !installe && document.documentElement.requestFullscreen) {
    try {
      await document.documentElement.requestFullscreen({ navigationUI: "hide" });
      await screen.orientation.lock("landscape");
    } catch { /* refusé par le navigateur : le jeu reste dans la page */ }
  }
};

// --- Langue ---
const choix = $("langue");
for (const [id, nom] of Object.entries(yamLangue.noms)) choix.add(new Option(nom, id, false, id === yamLangue.id));
choix.onchange = () => {
  yamLangue.choisir(choix.value);
  // Le jeu a peut-être déjà lu sa langue : il est repris au début, ses fichiers sont déjà là.
  if (yam.jeu || JEU) location.reload();
};

// --- Installation ---
let demande = null;
addEventListener("beforeinstallprompt", (e) => { e.preventDefault(); demande = e; installer.hidden = false; });
addEventListener("appinstalled", () => { installer.hidden = true; });
installer.onclick = async () => {
  if (demande) { demande.prompt(); await demande.userChoice; demande = null; installer.hidden = true; return; }
  aide.hidden = !aide.hidden;
};
if (!installe && /iPhone|iPad|iPod|Macintosh/.test(navigator.userAgent) && /Safari/.test(navigator.userAgent) && !/Chrome|CriOS|Edg|FxiOS/.test(navigator.userAgent)) {
  yamLangue.ecrire(aide, mobile ? "Dans Safari, touchez Partager, puis « Sur l'écran d'accueil »." : "Dans Safari, ouvrez le menu Fichier, puis « Ajouter au Dock ».");
  installer.hidden = false;
}
if ("serviceWorker" in navigator && isSecureContext) navigator.serviceWorker.register("sw.js").catch(() => {});

// --- Chargement ---
canvas.addEventListener("contextmenu", (e) => e.preventDefault());
canvas.addEventListener("webglcontextlost", () => { $("accueil").hidden = false; $("accueil").classList.remove("parti"); echec("L'affichage 3D s'est arrêté. Votre partie est enregistrée."); });

function possible() {
  if (typeof WebAssembly !== "object") return "Ce navigateur est trop ancien. Mettez-le à jour, ou essayez Chrome, Edge, Firefox ou Safari.";
  const gl = document.createElement("canvas").getContext("webgl2");
  if (!gl) return "La 3D (WebGL 2) n'est pas disponible. Vérifiez l'accélération graphique du navigateur.";
  gl.getExtension("WEBGL_lose_context")?.loseContext();
  return "";
}

const refus = JEU ? possible() : "Le jeu n'est pas encore publié ici.";
if (refus) echec(refus);
else {
  const s = document.createElement("script");
  s.src = JEU.loader;
  s.onerror = () => echec("Le téléchargement a échoué. Vérifiez votre connexion.");
  s.onload = () => createUnityInstance(canvas, {
    dataUrl: JEU.data, frameworkUrl: JEU.framework, codeUrl: JEU.code, streamingAssetsUrl: "donnees",
    companyName: "YAMWORLD", productName: "YAM World", productVersion: JEU.version,
    // Écrans très fins : le jeu dessine au plus deux points par point de page.
    devicePixelRatio: Math.min(devicePixelRatio || 1, mobile ? 1.5 : 2),
    cacheControl: () => "no-store", // le travailleur de service garde déjà les fichiers
    showBanner: (m, type) => { console[type === "error" ? "error" : "warn"](m); if (type === "error") echec("Le jeu n'a pas pu démarrer."); },
  }, (p) => { avance(p * 85); if (p >= 0.9) yamLangue.ecrire(etat, "Préparation du monde…"); })
    .then((u) => { yam.jeu = u; })
    .catch((e) => { console.error(e); echec("Le jeu n'a pas pu démarrer. Fermez d'autres onglets, puis réessayez."); });
  document.body.appendChild(s);
}
