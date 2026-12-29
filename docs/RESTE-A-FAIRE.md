# Bilan et reste à faire

État au 29 décembre 2026. La v0.7.0 est en ligne : <https://yam-world.yam-world.workers.dev>.

## Fait et vérifié

- Modules : YVIP, YAM Calendar, YAM Wheel, YAM Explorer et terrains, YAM Links, YAM Friends, YAM Missions, YAM Shop, thèmes Liquid Glass Or et RGB Or.
- Rôles ADMIN, YVIP et NORMAL : badges, couleurs du tchat, soldes ∞, panneau d'administration, journal.
- Serveur : 48 essais sur 48, dont 11 contre l'usurpation du rôle ADMIN.
- Règles du jeu hors ligne : 958 vérifications, 0 échec.
- Essais à l'écran sous Windows (outil interne) : nouveaux modules, aussi en taille téléphone, et tous les anciens écrans.
- Edge : roles, yamin, enligne, boutique, camera, jeux, fusion, mobile, cadeaux, missions, yvip, explorer, liens, menu, themes, maison, 0 échec.
- Application installable (PWA) : aucun obstacle signalé par Edge. Sans réseau, le jeu s'ouvre, crée un personnage et entre sur la place.
- Site public chez Cloudflare Free : 24 contrôles sur 24 avec deux comptes provisoires, effacés ensuite (comptes, présence, tchat, YAMIN, faux prix et accès ADMIN refusés). Application installable.
- Compilations du 29 décembre, sans erreur : APK 206 Mo, AAB 114 Mo, projet Xcode pour iPhone et iPad (iOS 16 et suivants).

## Limites connues

- L'essai `contacts` (ancien `voix`) dépend du trajet au hasard d'un habitant : un échec, puis deux passages sans échec, sans changement du code.
- L'essai `yamin` attendait dans Edge quand le navigateur perdait le focus : défaut de l'outil d'essai, corrigé.
- Dans le navigateur, la musique ne joue pas sans réseau si elle n'a jamais été téléchargée.
- Unity ne compile que si Unity Hub est ouvert et connecté : il fournit la licence.
- Les applications Android et iOS de la v0.7.0 contiennent l'adresse du serveur public, mais leur jeu en ligne n'a pas encore été essayé sur un vrai appareil.

## Jamais essayé

Vrais téléphones et tablettes, Chrome, Firefox, Safari, la compilation du projet Xcode sur un Mac.

## Décisions et actions du propriétaire

- Essayer l'APK sur un vrai téléphone Android.
- Après la création du compte en ligne, placer son identifiant dans le secret Cloudflare `COMPTE_ADMIN` (voir [ROLES.md](ROLES.md)).
- Choisir un moyen de vérifier l'âge : le lien « couple virtuel » reste fermé d'ici là.
- Relire les prix, les récompenses et les chances de la roue, proposés par défaut.
- Contrôler les dates de Ramadan et de l'Aïd, qui peuvent varier d'un jour.

## Encore « Bientôt » dans le YAM Menu

Atelier, animaux, classements, marché et échanges.
