# Journal des versions

## v0.7.4 — Éditeur d'avatars (30 décembre 2026)

### Ajouté

- **Onglet « Éditeur » dans YAM Fashion Studio** : visage, yeux et sourcils, nez et bouche, corps, peau et cheveux, avec un aperçu immédiat. Chaque section se réinitialise. Un avatar VRoid Hub, ou dont l'auteur interdit les modifications, n'est jamais modifié ; le fichier VRM d'origine non plus.
- Les réglages de l'éditeur restent sur l'appareil : les autres joueurs voient l'avatar sans ces retouches. L'écran le dit.
- Cadrages « Visage », « Buste » et « Corps » dans l'aperçu.
- Appareils auditifs visibles aussi sur un avatar importé ou VRoid Hub.
- Poignées de poussée rabattables sur l'e-Pilot.

### Corrigé

- Fauteuils : coudes, mains et genoux réglés pour chaque modèle. Les mains au repos se posent sur le vrai accoudoir, et le corps ne s'enfonce presque plus dans le coussin du YAM Royal et du YAM Cloud.
- Une jupe ou un manteau long ne traverse plus le dossier ni l'assise.

## v0.7.3 — Accessibilité et protection des joueurs

### Ajouté

- **Inscription avec l'âge** : pseudo, garçon, fille ou autre, et date de naissance. Refusée avant 10 ans. Les comptes existants répondent une fois.
- **Protection des mineurs**, décidée par le serveur : ni tchat ni messages privés avant 16 ans, messages privés séparés entre les 16-17 ans et les adultes. Voir `docs/AGES.md`.
- **Interactions à deux** : câlin, danse, bisou, baiser et déclaration d'amour, en plus du salut et de la poignée de main, debout ou en fauteuil roulant. Les interactions romantiques sont réservées à deux adultes d'accord, et les mineurs ne les voient jamais.
- **Invitations** : accepter, refuser, ne plus en recevoir, bloquer ou signaler.
- Lien « Couple virtuel » ouvert entre deux adultes.
- YAM Administration montre la tranche d'âge et permet de la corriger.
- **Étape « Accessibilité »** à la création de l'avatar et dans le YAM Fashion Studio : sans handicap, avec handicap ou préfère ne pas préciser. Fauteuils roulants, béquilles, déambulateur, canne et aides auditives. La réponse reste privée.
- **Aider** : pousser un fauteuil manuel ou marcher à côté d'un fauteuil électrique, avec l'accord de la personne assise. Chacun arrête quand il veut. Voir `docs/ACCESSIBILITE.md`.
- **Deux conduites pour un fauteuil électrique** : autonome, ou assistée quand la personne assise laisse conduire. Elle retire alors sa main de la commande et reprend le contrôle quand elle veut.
- **Commande du fauteuil électrique à droite ou à gauche**, au choix.

### Corrigé

- **YAM iChair, YAM Cloud et YAM Royal sont de nouveau des fauteuils manuels.** Les joysticks ajoutés par erreur sont retirés. Trois catégories : manuel, électrique et hybride.
- La main se ferme vraiment sur la commande et la suit. Sur un fauteuil manuel, les mains poussent les cerceaux propres à chaque modèle.
- Câlin, bisou sur la joue et baiser : les corps se placent selon qu'ils sont debout ou assis, sans que les fauteuils se chevauchent. La personne en fauteuil reste assise.
- Un clic sur un onglet pouvait se perdre, parce que le bouton touché grandissait un peu et déplaçait ses voisins.

## v0.7.2 — International Update

### Ajouté

- **Six langues** : français, anglais, arabe, japonais, italien et espagnol, avec un sélecteur dans les réglages. Menus, missions, événements, dialogues des habitants et notifications sont traduits. En arabe, l'interface se lit de droite à gauche.
- **Un monde par langue** : vingt nouveaux lieux publics, chacun avec ses noms et son décor. Le tchat reste dans la ville où il est écrit. Chacun commence dans la ville de sa langue et visite librement les autres.
- Compte, avatars, amis, maison, YAMS, IAMS, YVIP et droits ADMIN sont les mêmes dans tous les mondes.
- **Filtre du tchat** dans les six langues.
- **Signaler** un profil, un message du tchat, une publication ou un commentaire. Le signalement arrive dans YAM Administration avec ses preuves, et l'administrateur est prévenu dans le jeu.
- **Bannir et débannir**, réservés à l'administrateur et vérifiés par le serveur : motif obligatoire, durée en heures, en jours ou à vie. La personne est déconnectée tout de suite, dans toutes les villes et sur tous ses appareils.
- **Écran de bannissement** avec le motif, la date de fin et la contestation.
- **Historique** des signalements et des sanctions. Aucun signalement ne bannit tout seul. Voir `docs/ROLES.md`.

### Corrigé

- Après un changement de langue, des textes arabes ou japonais pouvaient rester vides.
- Dans le navigateur, l'arabe et le japonais s'affichaient en losanges. Corrigé le jour de la mise en ligne.
- L'onglet du fauteuil roulant était traduit comme un meuble.

### Retiré

- **Toutes les voix** : les six fichiers audio, leur code, le choix de la voix de l'avatar, son volume et l'interrupteur des réactions vocales, dans toutes les langues et sur toutes les plateformes. Il n'y avait pas de synthèse vocale.
- **Toutes les réactions automatiques de collision** : plus aucune phrase ni bulle quand un personnage ou un fauteuil roulant touche quelqu'un ou un obstacle, dans aucune langue. Musiques, effets sonores, fauteuils roulants et autres options d'accessibilité ne changent pas.

## v0.7.1 — VRoid Hub

### Retiré le 29 décembre 2026

- **Toutes les voix** : les six fichiers audio, leur code et leurs réglages. Il n'y avait pas de synthèse vocale.
- **Toutes les réactions automatiques de collision** : plus aucune phrase ni bulle quand un personnage ou un fauteuil roulant touche quelqu'un ou un obstacle. Musiques, effets sonores, tchat, fauteuils roulants et autres options d'accessibilité ne changent pas.

### Ajouté

- **VRoid Hub sur le Web, Android, iPhone et iPad**, par l'API officielle de pixiv : connexion OAuth 2.0 avec PKCE, avatars personnels et aimés, conditions de l'auteur, aperçu 3D et choix du personnage. Voir `docs/VROID_HUB.md`.
- **Avatar synchronisé** : le numéro de l'avatar porté suit le compte YAM World sur les autres appareils. Le modèle est redemandé à pixiv, et les droits sont relus à chaque téléchargement.
- Taille et nombre de triangles affichés avant le chargement, avec un avertissement pour les avatars lourds.
- **Nouvelle icône** sur le Web, Android, iPhone et iPad. Le Y violet seul sert aux très petites tailles. L'ancienne est gardée dans `Outils/icones/ancienne`.

### Sécurité

- Le secret de l'application et les jetons restent sur le serveur, les jetons sont chiffrés. L'appareil télécharge le modèle directement chez pixiv.
- La connexion reste réservée au compte fondateur tant que pixiv n'a pas donné son accord.
- Les adresses demandées au serveur ne sont plus notées dans les journaux de Cloudflare.

### Inchangé

- L'importation manuelle d'un fichier VRM, avec ou sans connexion.
- Les autres joueurs voient l'avatar YAM : pixiv demande un accord séparé pour montrer un avatar VRoid Hub à d'autres personnes.

## v0.7.0 — En ligne (29 décembre 2026)

Version Web et serveur en ligne. Les applications Android et iOS ne sont pas dans les boutiques.

### Ajouté

- **YAM World Web** : le jeu dans un navigateur, installable comme une application (PWA). Lieux, avatars et véhicules sont reçus au moment où ils servent, et la qualité graphique s'adapte à l'appareil. Voir `docs/WEB.md`.
- **Jeu en ligne** : serveur pour Cloudflare Workers, avec comptes sans e-mail ni mot de passe, partie partagée entre appareils, achats et récompenses vérifiés, signalements, sanctions décidées par une personne et contestation.
- **Rôles ADMIN, YVIP et NORMAL**, décidés par le serveur : badges, couleurs du tchat, soldes illimités du compte fondateur, panneau d'administration et journal. Voir `docs/ROLES.md`.
- **YVIP** : statut de 1 à 365 jours payé en YAMS ou reçu en récompense, avec badge, bulles, cartes, articles exclusifs et deux thèmes, Liquid Glass Or et RGB Or. Voir `docs/MODULES.md`, comme pour les cinq modules suivants.
- **YAM Calendar** : une case par jour, trois parcours, sept saisons, versions standard et YVIP.
- **YAM Wheel** : un tour gratuit par jour, chances affichées.
- **YAM Missions** : onze missions minutées, récompensées une fois par jour.
- **YAM Explorer** : lieux, maisons, favoris, historique, recherche et concours. Terrains, agrandissement et dimensions modulables.
- **YAM Links** : liens d'amitié et de famille, avec l'accord des deux personnes. YAMIN gagne les invitations et la liste des personnes bloquées.
- **YAM Camera** : photographier le monde 3D sans l'interface, avec rotation, hauteur, zoom et aperçu. En plein écran ou avec un cadre ajustable, au choix dans les réglages. La photo va dans un album, sur l'appareil en PNG, ou dans une publication.
- **YAMIN**, le réseau social du jeu : profils, fil, réactions, commentaires, partages, amis, messages privés, statuts, albums et annonces. Voir `docs/YAMIN.md`.
- **YAM Menu** : toutes les fonctions en cinq catégories repliables, avec recherche et raccourcis. Ce qui n'existe pas encore porte « Bientôt ».
- **Thème RGB personnalisable** : arc-en-ciel, ou sa propre couleur avec trois curseurs.
- **VRoid Hub** : connexion au compte pixiv dans le navigateur, liste de ses avatars et des avatars aimés, puis port direct dans le jeu. Expressions, gestes et fauteuil roulant fonctionnent comme avec un fichier VRM.
- Les conditions fixées par l'auteur s'affichent avant le téléchargement. Les avatars que YAM World n'a pas le droit d'utiliser ne sont pas proposés.
- Téléchargement à la demande, avec un cache chiffré de 6 avatars sur ordinateur et 3 sur téléphone, que l'on peut vider.
- **Fusion 2048**, troisième mini-jeu : pousser et fusionner des tuiles sur une grille de 4 cases sur 4, au clavier, au doigt ou avec des flèches à l'écran. Atteindre la tuile 2048 rapporte 5 YAMS, une fois par partie.
- **YAM Shop** : vêtements, accessoires, meubles, véhicules, gestes et danses, payables en YAMS ou en IAMS (1 YAMS = 10 IAMS). Aperçu avant achat, confirmation, inventaire. Aucun achat en argent réel.
- **Cadeau quotidien** de 50 YAMS dans YAM Shop, en plus du vœu de la fontaine.
- **Collection YAM Streetwear** : huit pièces, dont un T-shirt offert à tous. Cinq nouveaux gestes et danses : Victoire, Révérence, Robot, Vague et Pas chassé. Tout ce qui était gratuit le reste.
- **Contrôle des achats sur l'appareil** : pas de double paiement ni de double cadeau, soldes vérifiés, sauvegarde scellée. En ligne, le serveur vérifie tout : voir `docs/YAM_SHOP.md`.
- Le SDK de pixiv et les identifiants restent hors du dépôt et des versions publiques : voir `docs/VROID_HUB.md`. Sans eux, l'importation locale des VRM reste disponible.

### Sécurité

- Une partie hors ligne reprise en ligne n'apporte ni YVIP, ni objet YVIP ou de saison, et au plus 1 000 YAMS et 10 000 IAMS : personne n'a pu la vérifier.
- Création de comptes limitée à 30 par jour et par connexion, adresses IPv6 comprises.

### Modifié

- **Économie** : les mini-jeux rapportent des IAMS, dans la limite de 200 par jour. Seule exception : 5 YAMS pour la tuile 2048 de Fusion. Les YAMS se gagnent à la fontaine et dans les événements. Les soldes existants ne changent pas.
- Le tchat public s'affiche sur fond sombre : blanc, or, ou vert et or selon le rôle.
- Icône des IAMS plus argentée. Compteurs, messages de gain et porte-monnaie indiquent toujours la bonne monnaie.
- La boutique de meubles devient le rayon Meubles de YAM Shop. Le studio de mode demande maintenant une confirmation avant de payer.
- **Performances** : beaucoup moins de mémoire avec des avatars VRM importés, changements d'avatar et de lieu plus fluides. Les qualités Basse et Moyenne limitent les textures d'avatar à 1 024 et 2 048 pixels.
- Linux est suspendu : le code reste, mais plus aucune version Linux n'est construite ni publiée.

### Corrigé

- Le nom d'une personne cachée derrière une autre ne s'affiche plus par-dessus celle-ci. Son nom revient dès qu'elle est visible.
- VRoid Hub : quand la copie d'un avatar gardée sur l'appareil est illisible, elle est jetée et l'avatar est retéléchargé, au lieu d'afficher « VRoid Hub ne répond pas ».
- Fauteuils Cloud Comfort, Royal Comfort et iChair Pro : le bras et la manche ne traversent plus le montant du dossier. L'avatar se tient plus droit et pose la paume sur le joystick.
- Fauteuils : les cheveux longs ne percent plus le dossier. Ils restent devant, ou passent par-dessus un dossier bas, et ne restent plus en l'air après un changement de fauteuil.
- Fauteuils : la queue d'un avatar ne traverse plus le dossier. Elle contourne la hanche et se pose sur les genoux.

## v0.6.0 — Musique et thèmes (28 décembre 2026)

Développeur : YAMWORLD.

### Ajouté

- **Lecteur musical** : dix titres instrumentaux (Raï, Kabyle, Electro Disco, Afrohouse, Hip-hop, Techno, Oriental, K-pop, French Touch, Brazilian Funk). Lecture, pause, suivant, précédent, aléatoire, boucle sur la liste ou sur un titre, volume.
- **Musiques hors des applications** : MP3 à 128 kb/s dans la Release `musiques-v1`, lus au fil de l'eau. Rien n'est téléchargé avant d'avoir lancé un titre.
- **Cache temporaire de 10 Mo au plus**, que l'on peut vider. Les titres gardés se lisent sans Internet.
- **Économie de données** : le lecteur refuse les données mobiles sauf accord, et couper la musique arrête tout téléchargement.
- **Cadeau de bienvenue** : 150 YAMS et 2 500 IAMS à la création d'un personnage, une seule fois, avec une fenêtre qui montre les deux pièces en relief. Les anciens profils gardent leur solde. Le jeu est hors ligne : ce contrôle se fait sur l'appareil, pas sur un serveur.
- **IAMS** : deuxième monnaie, visible en haut à gauche et dans le porte-monnaie. Rien ne s'achète encore avec.
- **Vingt thèmes d'interface**, enregistrés automatiquement, avec un contraste d'au moins 4,5 pour tous les textes.
- **Sans animations ni clignotements** : fige aussi les décors des thèmes.

### Corrigé

- Posture en fauteuil roulant : cuisses posées sur l'assise, dos contre le dossier, pieds sur le repose-pieds, mains au-dessus des genoux pendant les danses, genoux de chaque côté de la colonne de l'e-Pilot.
- Des taches de sous-vêtement traversaient les hauts pendant les mouvements.
- Robes et manteau portés par un corps masculin : une plaque sombre apparaissait sur la poitrine et une fente à la taille.
- Un manteau épais traversait le dossier du fauteuil iChair.

### Changé

- Dans Réglages, « Réduire les animations » s'appelle maintenant « Sans animations ni clignotements ».
- Le choix clair, sombre ou automatique est dans l'onglet Thèmes, pour YAM Classic.

## v0.5.1 — Unity Edition (27 décembre 2026)

Développeur : YAMWORLD.

### Remplacé

- **Moteur** : Unity 6.7 LTS avec URP à la place de Godot. Les données, les avatars et les règles du jeu sont repris de la v0.5.
- **Clavier à l'écran de YAM World** : retiré, au profit du clavier du système sur chaque appareil.

### Ajouté

- **Introduction animée** : le logo Unity se transforme en logo YAM World, dessinée en temps réel, sans GIF ni vidéo. Elle peut être passée et devient fixe avec les animations réduites.
- **Jingle d'ouverture**, calé sur la transformation du logo. Il s'arrête si l'introduction est passée.
- **Musique** : Island Discovery le jour, Cozy Night Loop la nuit, en boucle, avec un fondu croisé de 5 secondes et un volume séparé.
- **Réactions vocales** : trois phrases en voix féminine et masculine, son 3D, sous-titres, volume séparé, pause de 5 secondes et interrupteur. Les niveaux des fichiers sont égalisés, les cris un peu plus bas.
- **Boom cartoon** quand un avatar à pied touche un meuble ou le décor, jamais une autre personne. Les voitures ont leur propre bruit de collision.
- **Android, iPhone et iPad** : paysage uniquement, commandes tactiles, encoches, réglages d'images par seconde et de batterie, choix d'un fichier VRM avec le sélecteur du système.
- **Véhicules de la v0.5** : seize véhicules à conduire (voitures, moto, bus, fauteuils), garage, concession, peintures, lumières, chocs et réparation, bus avec rampe et passagers, panneaux de Yam City et fauteuils roulants importés. Les véhicules GLB ajoutés dans la v0.5 sont repris.
- **Conduite tactile** : volant et pédales utilisables à deux doigts, vérifiés sur sept formats d'écran.
- **Trois gestes et sept danses** : coucou, grand salut, montrer ; swing, hip-hop, Gangnam et quatre breakdances. Ils s'adaptent à chaque avatar et aux fauteuils roulants.
- **Poignée de main** entre deux personnes, seulement si les deux sont d'accord.
- **Chat** : emojis, accents et écritures du monde entier. Les emojis composés ne sont plus coupés.

### Corrigé

- Un piéton restait bloqué contre une voiture ou un bus arrêté avec quelqu'un au volant. Il le contourne maintenant.
- Dans la Yamini, la tête d'une personne en fauteuil haut dépassait du toit.
- Android : un décor mal lu laissait le monde vide. Le fichier est maintenant relu, et l'erreur est écrite au journal.

### À savoir

- Multijoueur, mode 2D et glisser-déposer ne sont pas encore repris. Ils restent dans la v0.5.
- Android : essayé sur émulateur seulement. Au premier lancement, l'émulateur lit parfois mal un décor pourtant intact ; à vérifier sur un vrai téléphone.
- Linux : essayé dans WSL, à 5 à 7 images par seconde. La conduite reste à vérifier sur un vrai PC Linux.
- Trois animations reçues ne sont pas dans le jeu : « Hell Slammer A et B », une prise de combat, et « Dancing Twerk », peu adaptée à un jeune public.
- La version macOS n'est pas construite : le module Unity n'est pas installé.
- Le projet Xcode compile avec Xcode 27 sur un Mac M4, sans signature. Le jeu s'ouvre sur iPad et un avatar VRM y a été importé ; les autres fonctions restent à vérifier sur les appareils Apple. Corrigé après ces essais : framework `UniformTypeIdentifiers` lié, signature automatique et numéro de construction.
- iPad : les boutons « Importer » ne répondaient plus quand iPadOS fermait la fenêtre Fichiers sans prévenir le jeu. Corrigé et essayé au simulateur, à confirmer sur l'iPad.
