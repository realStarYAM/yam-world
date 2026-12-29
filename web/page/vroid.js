"use strict";
// Retour de VRoid Hub : remet la réponse au jeu ouvert à côté, ou à l'application du téléphone.
// Le code reçu ne sert qu'une fois, et seulement au compte YAM World qui a commencé la connexion.
const $ = (id) => document.getElementById(id);
const q = new URLSearchParams(location.search), code = q.get("code") ?? "", etat = q.get("state") ?? "", rep = etat + "." + code;
history.replaceState(null, "", location.pathname); // le code ne reste ni dans la barre d'adresse, ni dans l'historique

function manuel() {
  yamLangue.ecrire($("aide"), "Si le jeu ne réagit pas, copiez le code, revenez dans YAM World et collez-le dans l'onglet VRoid Hub. Ne le donnez à personne.");
  $("aide").hidden = $("copier").hidden = false;
}
$("copier").onclick = async () => {
  try { await navigator.clipboard.writeText(rep); yamLangue.ecrire($("copier"), "Code copié"); }
  catch { $("aide").textContent = rep; }
};

if (!/^[\w.~-]{4,512}$/.test(code) || !/^[mw][\w-]{20,80}$/.test(etat)) yamLangue.ecrire($("etat"), q.get("error") === "access_denied" ? "Connexion annulée. Vous pouvez fermer cette page." : "Cette page ne contient pas de réponse valable. Recommencez depuis YAM World.");
else if (etat[0] === "m") {
  const lien = "yamworld://vroidhub?" + new URLSearchParams({ code, state: etat });
  yamLangue.ecrire($("etat"), "Connexion acceptée. Revenez dans l'application YAM World.");
  $("ouvrir").hidden = false;
  $("ouvrir").onclick = () => { location.href = lien; };
  manuel();
  location.href = lien;
} else {
  yamLangue.ecrire($("etat"), "Connexion acceptée. Retournez dans l'onglet de YAM World…");
  const canal = new BroadcastChannel("yam-vroid"), secours = setTimeout(manuel, 4000);
  canal.onmessage = (m) => {
    if (m.data !== "recu:" + etat) return;
    clearTimeout(secours);
    yamLangue.ecrire($("etat"), "Le jeu a reçu la réponse. Vous pouvez fermer cette page.");
    $("aide").hidden = $("copier").hidden = true;
    window.close();
  };
  canal.postMessage({ code, etat });
}
