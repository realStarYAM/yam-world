# Bilan et reste à faire

État au 29 décembre 2026, v0.7.3 : <https://yam-world.yam-world.workers.dev>.

## En préparation, non publié (30 décembre 2026)

- Éditeur d'avatars et réglages des fauteuils commencés avec Gemini, puis relus, corrigés et essayés de nouveau.
- Serveur : 101 essais sur 101. Règles hors ligne : 1190 vérifications, 0 échec.
- Sous Windows, 0 échec : éditeur, studio, création, propulsion, gros plans, bras, joystick, conduites, aides, étreintes, aide, interactions à deux, gestes, format téléphone, VRoid Hub (faux serveur), boutique, en ligne, langues, rôles, thèmes.
- Edge, 0 échec : éditeur, studio, création, interactions à deux, aide, âge, format téléphone, propulsion, aides à la marche, fauteuils et avatars importés.
- Pas encore fait : essai sur un vrai téléphone, compilations Android et iOS de cette version.
- Limite : les retouches de l'éditeur ne sont pas envoyées aux autres joueurs.

## Fait et vérifié dans la v0.7.3

- Âge et droits, interactions à deux, étape « Accessibilité », aide entre joueurs, trois catégories de fauteuils, deux conduites : voir `AGES.md` et `ACCESSIBILITE.md`.
- Serveur : 101 essais sur 101. Règles hors ligne : 1170 vérifications, 0 échec.
- Sous Windows, sans échec : création, studio, boutique, thèmes, liens, rôles, modération, YAMIN, gestes, VRoid Hub (faux serveur pixiv), jeu en ligne, format téléphone, six langues.
- Mains et commandes mesurées sur les neuf fauteuils, à l'arrêt, en marche et en tournant. Pour la conduite assistée, 50 trajets au hasard par essai, sans blocage.
- Aide entre joueurs rejouée en format téléphone, en arabe et en japonais. Écrans de l'âge rejoués en arabe.
- Edge : création, âge, interactions à deux et aide.

## Fait et vérifié dans la v0.7.2

- Six langues : 64 écrans parcourus dans chacune des cinq langues traduites, aucun texte oublié. Vingt nouveaux lieux, tchats séparés.
- Modération : signalement, preuves, bannissement, déconnexion, contestation, débannissement et historique, joués en entier dans les six langues, sous Windows et dans Edge, et en taille téléphone en français et en arabe.
- Serveur : 81 essais sur 81. Règles du jeu hors ligne : 1137 vérifications, 0 échec.
- Anciens écrans rejoués sous Windows : création, tenue, maison, boutique, jeux, cadeaux, YAMIN, liens, menu, missions, YVIP, explorer, thèmes, voitures, gestes, rôles, VRoid Hub (avec un faux serveur pixiv), 0 échec.
- Edge : modération, rôles, mondes, langues, en ligne, YAMIN, création, boutique, maison, jeux, liens, menu, mobile, 0 échec.
- Site public : 74 fichiers, 71 Mio, dans les limites de Cloudflare Free. 35 contrôles sur 35 avec deux comptes provisoires, effacés ensuite.

## Limites connues

- Dans Edge sans fenêtre, le niveau des effets sonores ne se mesure pas : trois vérifications de `contacts` y échouent. Elles passent sous Windows.
- Les traductions n'ont pas été relues par des personnes dont c'est la langue.
- Le bannissement vise un compte, pas un appareil. La notification de l'administrateur s'affiche dans le jeu, pas sur le téléphone fermé.
- Une application plus ancienne que la v0.7.3 ne peut plus créer de compte en ligne : le serveur demande de mettre le jeu à jour.
- Un compte d'essai vide, « Milo 838 », est resté sur le site public.
- L'essai `contacts` (ancien `voix`) dépend du trajet au hasard d'un habitant : un échec, puis deux passages sans échec, sans changement du code.
- L'essai `yamin` attendait dans Edge quand le navigateur perdait le focus : défaut de l'outil d'essai, corrigé.
- Dans le navigateur, la musique ne joue pas sans réseau si elle n'a jamais été téléchargée.
- Unity ne compile que si Unity Hub est ouvert et connecté : il fournit la licence.
- Les applications Android et iOS contiennent l'adresse du serveur public, mais leur jeu en ligne n'a pas encore été essayé sur un vrai appareil.

## Jamais essayé

Vrais téléphones et tablettes, Chrome, Firefox, Safari, la compilation du projet Xcode sur un Mac.

## Décisions et actions du propriétaire

- Essayer l'APK sur un vrai téléphone Android.
- L'âge est déclaré, pas vérifié. Décider si un accord parental est demandé avant 15 ans : voir `AGES.md`.
- Relire les prix, les récompenses et les chances de la roue, proposés par défaut.
- Contrôler les dates de Ramadan et de l'Aïd, qui peuvent varier d'un jour.

## Encore « Bientôt » dans le YAM Menu

Atelier, animaux, classements, marché et échanges.
