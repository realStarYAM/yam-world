# YAM World v0.7 — Unity Edition

Monde social en 3D, en français, développé par YAMWORLD. Aucun achat en argent réel, aucune télémétrie. Le jeu fonctionne hors ligne ; le jeu en ligne, avec un compte sans e-mail ni mot de passe, est ouvert à l'adresse officielle **<https://yam-world.yam-world.workers.dev>**. Publication : [docs/WEB.md](docs/WEB.md).

- Unity 6.7 LTS (6000.7.1f1), URP, C#
- Web (WebGL 2, application installable), Android (Vulkan), iPhone et iPad (Metal).
- Windows et macOS restent construits le temps de vérifier la version Web, puis seront arrêtés. Linux est suspendu. Leur code est conservé.

## Ouvrir et construire

1. Dans Unity Hub, ajoutez ce dossier et ouvrez-le avec Unity 6000.7.1f1.
2. Ouvrez `Assets/YAM/YAM World.unity`, puis appuyez sur Lecture.
3. Le menu **YAM World** construit chaque version dans `Builds/`.

| Version | Résultat | Module Unity nécessaire |
|---|---|---|
| Web | `Builds/Web/jeu`, puis `Outils/web/envoyer.sh` | Web Build Support |
| Windows (à arrêter) | `Builds/Windows/YAM World.exe` | installé |
| Android | `Builds/Android/YAM World.apk` et `.aab` | Android Build Support, SDK, NDK, OpenJDK |
| iPhone et iPad | `Builds/iOS/Unity-iPhone.xcodeproj` | iOS Build Support |
| macOS (à arrêter) | `Builds/macOS/` | Mac Build Support (Mono) |

Les dossiers `…BackUpThisFolder_ButDontShipItWithYourGame` servent au diagnostic. Ne les distribuez pas.

### VRoid Hub

La connexion à VRoid Hub passe par le serveur, qui garde le secret de l'application. Elle attend l'accord de pixiv pour s'ouvrir à tous. Fonctionnement, mise en service et règles : [docs/VROID_HUB.md](docs/VROID_HUB.md).

### Publier sur Android

L'APK et l'AAB sont signés avec une clé de test. L'APK s'installe directement sur un appareil. Pour le Play Store, créez votre clé dans Project Settings > Player > Publishing Settings, gardez-la en lieu sûr, puis reconstruisez l'AAB.

### Terminer sur iPhone et iPad

Il faut un Mac avec Xcode et un compte Apple. Ouvrez `Unity-iPhone.xcodeproj` et lancez sur l'appareil : l'équipe et la signature automatique sont déjà réglées. Si Xcode refuse le compte, reconnectez-le dans Xcode > Settings > Apple Accounts. iOS 16 au minimum.

### IPA sans Mac, avec GitHub Actions

GitHub compile un IPA non signé pour iPhone et iPad (ARM64), à signer ensuite, par exemple avec Signulous.

1. Dans Unity, sur le PC : **YAM World > Préparer le projet Xcode (iOS et iPadOS)**.
2. Lancez `bash Outils/ios/envoyer.sh`, puis enregistrez et envoyez `Outils/ios/export.json`. La compilation démarre.
3. Dans GitHub : **Actions > IPA iOS non signé**, ouvrez la compilation et téléchargez l'artefact `IPA-non-signe`, gardé 3 jours.

**Run workflow** la relance à la main. Cochez « Publier aussi dans GitHub Releases » pour garder l'IPA.

L'export Xcode vit seul dans la branche `ios-xcode`, remplacée à chaque envoi et nettoyée des informations personnelles. Un projet Xcode ou SwiftUI ajouté au dépôt est détecté automatiquement et passe en premier.

## Commandes

| Action | Souris | Écran tactile |
|---|---|---|
| Marcher, s'asseoir, parler | clic | toucher |
| Courir | double-clic | double appui |
| Déplacer la vue | glisser, bouton gauche | glisser un doigt |
| Tourner la vue | glisser, bouton droit | tourner deux doigts |
| Zoomer | molette | écarter ou rapprocher deux doigts |
| Nom d'un bouton | survoler | garder le doigt posé |

Chaque geste a aussi un bouton à l'écran.

**Écrire.** Le jeu utilise le clavier du système : Gboard, Samsung Keyboard, SwiftKey, clavier Apple, etc. Le champ remonte quand le clavier s'ouvre. Sous Windows, Réglages > Accessibilité ouvre le clavier visuel de Windows, pour écrire à la souris seule.

Les emojis et les écritures d'Asie utilisent les polices du système. Sous Linux, si des caractères manquent, installez `fonts-noto-color-emoji` et `fonts-noto-cjk` (noms sous Ubuntu et Debian).

## Conduire

« Ma voiture » vous y emmène et vous fait monter. « Garage » sert à choisir, peindre, réparer ou rappeler un véhicule, et à ajouter le vôtre (GLB ou glTF). La concession YAM Motors propose des essais gratuits.

| Action | Souris | Clavier | Écran tactile |
|---|---|---|---|
| Tourner | déplacer le pointeur, ou glisser le volant | flèches ou Q et D | glisser le volant |
| Accélérer | clic gauche maintenu | flèche haut ou Z | Accélérer |
| Freiner, puis reculer | clic droit maintenu | flèche bas, S ou Espace | Freiner |

Sans rien maintenir : l'allure automatique garde la vitesse choisie, et « Un clic » transforme les pédales en interrupteurs. La voiture freine toute seule devant une personne. Dans la Yamini et le bus, on reste dans son fauteuil roulant.

## Gestes et danses

Le bouton Expressions ouvre deux pages, Gestes et Danses. En fauteuil roulant, le haut du corps danse ; les danses au sol y sont remplacées par la danse du fauteuil.

Pour serrer la main de quelqu'un, cliquez sur cette personne puis sur « Serrer la main ». Le geste ne se fait que si elle accepte.

## Téléphones et tablettes

- Paysage uniquement, dans les deux sens.
- Formats prévus : 16:9, 16:10, 19.5:9, 20:9 et 4:3, encoches comprises.
- 60 images par seconde par défaut, au choix 30, 60 ou 120. La finesse de l'image baisse si l'appareil peine.
- Économie de batterie : 30 images par seconde à 20 % ou moins, si l'appareil n'est pas branché.
- Android 10 au minimum, processeur ARM 64 bits et Vulkan.

## Lecteur musical

Le bouton « Musique » de la barre latérale ouvre le lecteur : dix titres instrumentaux, lecture et pause, suivant et précédent, aléatoire, boucle (liste, ce titre ou une fois) et volume.

- Les musiques ne sont pas dans les applications. Elles sont dans la Release [`musiques-v1`](https://github.com/realStarYAM/yam-world/releases/tag/musiques-v1), en MP3 à 128 kb/s, et lues au fil de l'eau.
- Rien n'est téléchargé tant que vous n'avez pas lancé un titre. Un seul titre arrive à la fois (1,5 à 3,9 Mo).
- Le cache temporaire garde les derniers titres, 10 Mo au plus. « Vider le cache » l'efface.
- Le lecteur ne joue pas en données mobiles, sauf si vous activez « Musique en données mobiles ». Couper « Musique » arrête tout téléchargement.
- Sans Internet, la musique d'ambiance continue et les titres gardés restent lisibles.

Pour changer les musiques, modifiez la branche `musiques` : elle met à jour la Release. La liste des titres et leur taille exacte sont dans `Assets/YAM/Interface/Radio.cs`.

## Thèmes

Réglages > Thèmes : YAM Classic, Liquid Glass, Liquid Glass Dark, RGB Gaming, Cyberpunk, Sakura, Kabylie, Ocean, Luxury Gold, Midnight, Galaxy, Candy, Retro 90s, Y2K, Forest, Desert, Ice Crystal, Neon, Minimal Light et Minimal Dark.

Le choix change toute l'interface et s'enregistre aussitôt. Aucun thème ne clignote : les décors dérivent lentement. « Sans animations ni clignotements » les fige. Couleurs et formes sont dans `Assets/YAM/Interface/Themes.cs`.

## YAMIN, YAM Camera et YAM Menu

Réseau social, appareil photo et menu général : voir [docs/YAMIN.md](docs/YAMIN.md).

## YVIP, calendriers, roue, missions, lieux et liens

Règles, prix et récompenses : voir [docs/MODULES.md](docs/MODULES.md). Rôles et administration : voir [docs/ROLES.md](docs/ROLES.md).

## Son

Réglages > Accessibilité :

- **Sons** : effets sonores et jingle d'ouverture.
- **Musique** : activée ou non, avec son propre volume. Island Discovery le jour, Cozy Night Loop la nuit, fondu croisé de 5 secondes. Le même réglage vaut pour le lecteur musical.
- **Jingle d'ouverture** : volume séparé.
- **Réactions vocales** : activées ou non, avec leur propre volume. « Voix de mon avatar » suit l'avatar porté, ou se choisit : féminine ou masculine. Ce choix est aussi dans Tenue > Avatar.

Un avatar prévient devant un obstacle et sursaute quand un fauteuil roulant le frôle. Personne n'est blessé et les trajets ne changent pas. Une seule voix à la fois, au plus toutes les 5 secondes, avec un sous-titre au-dessus de la tête, même sans le son. Un habitant prévient d'un obstacle au plus toutes les 20 secondes.

Trois catégories de sons, jamais mélangées, chacune avec sa pause de 5 secondes :

| Situation | Son | Réglage |
|---|---|---|
| Fauteuil roulant qui frôle quelqu'un | réactions vocales seulement | Réactions vocales |
| Avatar à pied qui touche un meuble ou le décor | `Boom` | Sons |
| Collision de voiture | `CollisionVoiture` | Sons |

`Boom` ne sert jamais entre deux avatars : il n'y a pas de combat dans YAM World.

Le mode silencieux du téléphone coupe la musique, le jingle, les voix et les bruits de contact. Sur Android, « Ne pas déranger » aussi.

## Pas encore repris de la v0.5

Ces parties restent jouables dans la version Godot, conservée dans `../yam-world/` :

- multijoueur en ligne ;
- mode 2D historique ;
- glisser-déposer de fichiers.

## Sauvegardes

La sauvegarde et les réglages de la v0.5 sont repris au premier lancement sur ordinateur. Les originaux ne sont pas modifiés.

## Crédits

Modèles 3D, auteurs et licences : [docs/CREDITS.md](docs/CREDITS.md).
