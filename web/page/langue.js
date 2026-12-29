"use strict";
// Langue des pages, partagée avec le jeu : le choix reste dans ce navigateur. Le texte français sert de clé.
const yamLangue = window.yamLangue = (() => {
  const noms = { fr: "Français", en: "English", es: "Español", it: "Italiano", ar: "العربية", ja: "日本語" }, ordre = ["en", "es", "it", "ar", "ja"];
  const textes = {
    "Chargement": ["Loading", "Carga", "Caricamento", "التحميل", "読み込み"],
    "Chargement…": ["Loading…", "Cargando…", "Caricamento…", "جارٍ التحميل…", "読み込み中…"],
    "Entrer": ["Enter", "Entrar", "Entra", "دخول", "はじめる"],
    "Installer l'application": ["Install the app", "Instalar la aplicación", "Installa l'app", "تثبيت التطبيق", "アプリをインストール"],
    "Tournez votre appareil : YAM World se joue en paysage.": ["Turn your device: YAM World is played in landscape.", "Gira tu dispositivo: YAM World se juega en horizontal.", "Ruota il dispositivo: YAM World si gioca in orizzontale.", "أدِر جهازك: تُلعب YAM World بالوضع الأفقي.", "端末を横向きにしてください。YAM Worldは横画面で遊びます。"],
    "Langue": ["Language", "Idioma", "Lingua", "اللغة", "言語"],
    "Tout est prêt.": ["Everything is ready.", "Todo está listo.", "È tutto pronto.", "كل شيء جاهز.", "準備ができました。"],
    "Réessayer": ["Try again", "Reintentar", "Riprova", "إعادة المحاولة", "もう一度"],
    "Dans Safari, touchez Partager, puis « Sur l'écran d'accueil ».": ["In Safari, tap Share, then “Add to Home Screen”.", "En Safari, toca Compartir y luego «Añadir a pantalla de inicio».", "In Safari, tocca Condividi, poi «Aggiungi alla schermata Home».", "في Safari، اضغط على «مشاركة» ثم «إضافة إلى الشاشة الرئيسية».", "Safariで「共有」をタップし、「ホーム画面に追加」を選んでください。"],
    "Dans Safari, ouvrez le menu Fichier, puis « Ajouter au Dock ».": ["In Safari, open the File menu, then “Add to Dock”.", "En Safari, abre el menú Archivo y luego «Añadir al Dock».", "In Safari, apri il menu File, poi «Aggiungi al Dock».", "في Safari، افتح قائمة «ملف» ثم «إضافة إلى Dock».", "Safariの「ファイル」メニューから「Dockに追加」を選んでください。"],
    "L'affichage 3D s'est arrêté. Votre partie est enregistrée.": ["The 3D display stopped. Your game is saved.", "La pantalla 3D se ha detenido. Tu partida está guardada.", "La grafica 3D si è fermata. La tua partita è salvata.", "توقف العرض ثلاثي الأبعاد. لعبتك محفوظة.", "3D表示が停止しました。ゲームは保存されています。"],
    "Ce navigateur est trop ancien. Mettez-le à jour, ou essayez Chrome, Edge, Firefox ou Safari.": ["This browser is too old. Update it, or try Chrome, Edge, Firefox or Safari.", "Este navegador es demasiado antiguo. Actualízalo o prueba Chrome, Edge, Firefox o Safari.", "Questo browser è troppo vecchio. Aggiornalo o prova Chrome, Edge, Firefox o Safari.", "هذا المتصفح قديم جدًا. حدّثه أو جرّب Chrome أو Edge أو Firefox أو Safari.", "このブラウザーは古すぎます。更新するか、Chrome、Edge、Firefox、Safariをお試しください。"],
    "La 3D (WebGL 2) n'est pas disponible. Vérifiez l'accélération graphique du navigateur.": ["3D (WebGL 2) is not available. Check your browser's graphics acceleration.", "El 3D (WebGL 2) no está disponible. Comprueba la aceleración gráfica del navegador.", "Il 3D (WebGL 2) non è disponibile. Controlla l'accelerazione grafica del browser.", "العرض ثلاثي الأبعاد (WebGL 2) غير متاح. تحقق من تسريع الرسومات في المتصفح.", "3D（WebGL 2）を利用できません。ブラウザーのグラフィックアクセラレーションを確認してください。"],
    "Le jeu n'est pas encore publié ici.": ["The game is not published here yet.", "El juego aún no está publicado aquí.", "Il gioco non è ancora pubblicato qui.", "لم تُنشر اللعبة هنا بعد.", "ゲームはまだここで公開されていません。"],
    "Le téléchargement a échoué. Vérifiez votre connexion.": ["The download failed. Check your connection.", "La descarga ha fallado. Comprueba tu conexión.", "Il download non è riuscito. Controlla la connessione.", "فشل التنزيل. تحقق من اتصالك.", "ダウンロードに失敗しました。接続を確認してください。"],
    "Le jeu n'a pas pu démarrer.": ["The game could not start.", "El juego no ha podido iniciarse.", "Il gioco non si è avviato.", "تعذّر بدء اللعبة.", "ゲームを起動できませんでした。"],
    "Préparation du monde…": ["Preparing the world…", "Preparando el mundo…", "Preparazione del mondo…", "جارٍ تجهيز العالم…", "ワールドを準備中…"],
    "Le jeu n'a pas pu démarrer. Fermez d'autres onglets, puis réessayez.": ["The game could not start. Close other tabs, then try again.", "El juego no ha podido iniciarse. Cierra otras pestañas y vuelve a intentarlo.", "Il gioco non si è avviato. Chiudi altre schede e riprova.", "تعذّر بدء اللعبة. أغلق علامات تبويب أخرى ثم أعد المحاولة.", "ゲームを起動できませんでした。ほかのタブを閉じて、もう一度お試しください。"],
    "Un instant…": ["One moment…", "Un momento…", "Un momento…", "لحظة…", "少しお待ちください…"],
    "Revenir dans YAM World": ["Back to YAM World", "Volver a YAM World", "Torna a YAM World", "العودة إلى YAM World", "YAM Worldに戻る"],
    "Copier le code": ["Copy the code", "Copiar el código", "Copia il codice", "نسخ الرمز", "コードをコピー"],
    "Code copié": ["Code copied", "Código copiado", "Codice copiato", "نُسخ الرمز", "コードをコピーしました"],
    "Retour à YAM World": ["Back to YAM World", "Volver a YAM World", "Torna a YAM World", "العودة إلى YAM World", "YAM Worldに戻る"],
    "Si le jeu ne réagit pas, copiez le code, revenez dans YAM World et collez-le dans l'onglet VRoid Hub. Ne le donnez à personne.": ["If the game does not react, copy the code, go back to YAM World and paste it in the VRoid Hub tab. Do not give it to anyone.", "Si el juego no reacciona, copia el código, vuelve a YAM World y pégalo en la pestaña VRoid Hub. No se lo des a nadie.", "Se il gioco non reagisce, copia il codice, torna in YAM World e incollalo nella scheda VRoid Hub. Non darlo a nessuno.", "إذا لم تستجب اللعبة، فانسخ الرمز وعُد إلى YAM World والصقه في تبويب VRoid Hub. لا تعطه لأحد.", "ゲームが反応しない場合は、コードをコピーしてYAM Worldに戻り、VRoid Hubタブに貼り付けてください。だれにも教えないでください。"],
    "Connexion annulée. Vous pouvez fermer cette page.": ["Connection cancelled. You can close this page.", "Conexión cancelada. Puedes cerrar esta página.", "Connessione annullata. Puoi chiudere questa pagina.", "أُلغي الاتصال. يمكنك إغلاق هذه الصفحة.", "接続をキャンセルしました。このページを閉じてかまいません。"],
    "Cette page ne contient pas de réponse valable. Recommencez depuis YAM World.": ["This page does not contain a valid answer. Start again from YAM World.", "Esta página no contiene una respuesta válida. Vuelve a empezar desde YAM World.", "Questa pagina non contiene una risposta valida. Ricomincia da YAM World.", "لا تحتوي هذه الصفحة على رد صالح. ابدأ من جديد من YAM World.", "このページには有効な応答がありません。YAM Worldからやり直してください。"],
    "Connexion acceptée. Revenez dans l'application YAM World.": ["Connection accepted. Go back to the YAM World app.", "Conexión aceptada. Vuelve a la aplicación YAM World.", "Connessione accettata. Torna nell'app YAM World.", "قُبل الاتصال. عُد إلى تطبيق YAM World.", "接続が許可されました。YAM Worldアプリに戻ってください。"],
    "Connexion acceptée. Retournez dans l'onglet de YAM World…": ["Connection accepted. Go back to the YAM World tab…", "Conexión aceptada. Vuelve a la pestaña de YAM World…", "Connessione accettata. Torna nella scheda di YAM World…", "قُبل الاتصال. عُد إلى علامة تبويب YAM World…", "接続が許可されました。YAM Worldのタブに戻ってください…"],
    "Le jeu a reçu la réponse. Vous pouvez fermer cette page.": ["The game received the answer. You can close this page.", "El juego ha recibido la respuesta. Puedes cerrar esta página.", "Il gioco ha ricevuto la risposta. Puoi chiudere questa pagina.", "تلقّت اللعبة الرد. يمكنك إغلاق هذه الصفحة.", "ゲームが応答を受け取りました。このページを閉じてかまいません。"],
  };
  let garde = "";
  try { garde = localStorage.getItem("yam-langue") ?? ""; } catch { /* stockage refusé */ }
  const appareil = (navigator.languages ?? [navigator.language]).map((l) => String(l).slice(0, 2).toLowerCase()).find((l) => noms[l]);
  const l = {
    noms, id: noms[garde] ? garde : appareil ?? "en",
    t: (s) => textes[s]?.[ordre.indexOf(l.id)] ?? s,
    choisir(id) {
      if (!noms[id]) return;
      l.id = id;
      try { localStorage.setItem("yam-langue", id); } catch { /* stockage refusé */ }
      l.poser();
    },
    // Chaque élément garde son texte français, pour pouvoir changer de langue plusieurs fois.
    ecrire(e, s) { e.dataset.fr = s; e.textContent = l.t(s); },
    poser() {
      document.documentElement.lang = l.id;
      document.documentElement.dir = l.id === "ar" ? "rtl" : "ltr";
      for (const e of document.querySelectorAll("[data-fr]")) e.textContent = l.t(e.dataset.fr);
      for (const e of document.querySelectorAll("[data-fr-label]")) e.setAttribute("aria-label", l.t(e.dataset.frLabel));
    },
  };
  return l;
})();
for (const e of document.querySelectorAll("[data-t]")) e.dataset.fr = e.textContent;
yamLangue.poser();
