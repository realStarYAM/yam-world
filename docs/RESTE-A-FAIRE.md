# Bilan et reste à faire

État au 29 décembre 2026. La v0.7.2 est en ligne : <https://yam-world.yam-world.workers.dev>.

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
- Les applications Android et iOS n'ont pas été recompilées : elles gardent les anciens écrans et les anciennes voix. Le serveur y refuse quand même une personne bannie.
- Un compte d'essai vide, « Milo 838 », est resté sur le site public.
- L'essai `contacts` (ancien `voix`) dépend du trajet au hasard d'un habitant : un échec, puis deux passages sans échec, sans changement du code.
- L'essai `yamin` attendait dans Edge quand le navigateur perdait le focus : défaut de l'outil d'essai, corrigé.
- Dans le navigateur, la musique ne joue pas sans réseau si elle n'a jamais été téléchargée.
- Unity ne compile que si Unity Hub est ouvert et connecté : il fournit la licence.
- Les applications Android et iOS de la v0.7.0 contiennent l'adresse du serveur public, mais leur jeu en ligne n'a pas encore été essayé sur un vrai appareil.

## Jamais essayé

Vrais téléphones et tablettes, Chrome, Firefox, Safari, la compilation du projet Xcode sur un Mac.

## Décisions et actions du propriétaire

- Essayer l'APK sur un vrai téléphone Android.
- Choisir un moyen de vérifier l'âge : le lien « couple virtuel » reste fermé d'ici là.
- Relire les prix, les récompenses et les chances de la roue, proposés par défaut.
- Contrôler les dates de Ramadan et de l'Aïd, qui peuvent varier d'un jour.

## Encore « Bientôt » dans le YAM Menu

Atelier, animaux, classements, marché et échanges.
