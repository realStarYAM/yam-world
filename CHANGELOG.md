# Journal des versions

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
