# VRoid Hub dans YAM World

Depuis la v0.7.1, YAM World porte un avatar directement depuis VRoid Hub sur le Web, Android, iPhone et iPad, par l'[API officielle](https://developer.vroid.com/en/api/). Sans connexion, l'onglet VRoid Hub propose l'importation d'un fichier VRM.

## Comment ça marche

1. Le jeu demande une connexion au serveur, qui prépare un état et un vérificateur PKCE liés au compte YAM World, valables dix minutes et une seule fois.
2. La personne se connecte chez pixiv, dans son navigateur. pixiv renvoie vers `/api/vroid/callback`, qui remet le code au jeu (onglet voisin sur le Web, lien `yamworld://vroidhub` sur téléphone, code à copier en secours).
3. Le serveur échange le code contre des jetons. Ils sont chiffrés (AES-GCM, clé tirée du secret, liée au compte) et ne quittent jamais le serveur.
4. Pour chaque avatar, le serveur relit les droits, demande une licence de téléchargement et donne au jeu l'adresse temporaire de pixiv. **Le modèle 3D ne passe jamais par notre serveur** et n'est pas enregistré sur l'appareil.

Se déconnecter, ou supprimer son compte YAM World, révoque le jeton chez pixiv et efface tout.

## Ouvrir la connexion

1. Fiche de l'application chez VRoid Hub, adresse de retour : `https://yam-world.yam-world.workers.dev/api/vroid/callback`.
2. Cloudflare, Workers et Pages, yam-world, Paramètres, Variables et secrets : ajouter `VROID_CLIENT_ID` et `VROID_CLIENT_SECRET`, tous deux de type **Secret**. Ne jamais les écrire ailleurs.
3. Seul le compte désigné par `COMPTE_ADMIN` voit alors la connexion, pour les essais.
4. **Accord de pixiv.** Ses conditions (article 10) et ses règles interdisent de proposer sans accord une application dont le serveur utilise l'API. Demande : <https://developer.vroid.com/en/api/recognize.html>.
5. Après cet accord écrit seulement : ajouter `VROID_OUVERT` = `oui`, de type Secret aussi (une variable simple serait effacée à la publication suivante). La connexion s'ouvre à tous les comptes.

Changer le secret déconnecte tout le monde de VRoid Hub, sans autre effet.

## Multijoueur

Les autres joueurs voient l'avatar YAM. Montrer un avatar VRoid Hub à d'autres personnes demande un accord séparé de pixiv (licences « multiplay »). Rien n'est envoyé aux autres joueurs en attendant.

## Essayer sans compte pixiv

`Outils/web/fauxhub.mjs` imite VRoid Hub sur cet ordinateur. `node --test web/serveur/essais/vroid.test.mjs` vérifie la connexion, les licences et l'isolement des comptes.

# Version privée avec le SDK

Le SDK officiel de pixiv (0.5.2, vérifié avec Unity 6000.7.1f1) reste utilisable pour des essais privés. Les versions publiques ne le contiennent pas.

## Ce qui n'est jamais dans ce dépôt

- **Le SDK de pixiv** : ses conditions interdisent de le redistribuer. Chacun le télécharge avec son propre compte développeur.
- **Les identifiants OAuth** (`credential.json.bytes`) : ils contiennent un secret.
- **Les jeux construits avec** : ils vont dans `Builds/Prive`, à part des versions publiques. L'envoi de l'export iOS vers GitHub refuse tout export qui contient le SDK.

`.gitignore` écarte `Prive/`, `Assets/VRoidSDK/`, `Assets/csc.rsp` et tout fichier d'identifiants.

## Installer

1. Dans Unity : **YAM World > VRoid Hub > Installer le SDK (ZIP officiel)…**, puis choisir le ZIP téléchargé chez pixiv.
2. Placer `credential.json.bytes` dans un dossier `Prive`, à la racine du projet.
3. **YAM World > VRoid Hub > Vérifier les identifiants** : dit ce qui manque, sans afficher le secret.
4. Construire le jeu comme d'habitude. La version privée arrive dans `Builds/Prive`.

**Retirer le SDK** remet le projet en version publique. À faire avant de préparer une version à publier.

Seules les parties utiles du SDK sont installées : connexion, téléchargement, cache chiffré, navigateur iOS. UniVRM, ancien et incompatible avec Unity 6000.7 (deux fichiers refusés), reste dehors : YAM World lit les VRM avec son propre lecteur, qui gère les expressions, les gestes et le fauteuil roulant. Sur Android, le lien de retour est reçu par Unity, sans l'activité Java du SDK ni la bibliothèque qu'elle demande.

## Fiche de l'application chez VRoid Hub

Inscription : <https://hub.vroid.com/en/developer/registration>, puis <https://hub.vroid.com/oauth/applications>.

| Rubrique | Valeur pour YAM World |
|---|---|
| Nom | YAM World |
| Adresses de retour | `https://yam-world.yam-world.workers.dev/api/vroid/callback` (versions publiques). Version privée avec le SDK : `http://127.0.0.1` (Windows, macOS), `yamworld://vroidhub` (Android, iOS), `urn:ietf:wg:oauth:2.0:oob` (Linux, code à recopier) |
| Accès (scope) | `default` seulement |
| Adresse du service | <https://github.com/realStarYAM/yam-world> |
| Systèmes | Windows, Linux, Android, iOS |
| Formats | VRM 0.0 et VRM 1.0 |
| Utilisation comme avatar | Oui |
| Modification | Non : un avatar VRoid Hub est porté tel quel |
| Redistribution | Non |
| Violence, contenu sexuel | Non, non |
| Mention de l'auteur | Oui : affichée avant le chargement et dans la fiche |
| Type | Individuel |
| Usage commercial | Non, tant que le jeu n'a ni achat réel, ni don, ni publicité |

Le SDK ajoute lui-même un port libre à `http://127.0.0.1`.

## Règles appliquées par le jeu

- Les conditions de l'auteur sont affichées avant tout téléchargement.
- Un avatar d'une autre personne n'est proposé que si elle permet son utilisation comme avatar et le partage aux applications. Les modèles limités par l'âge sont écartés.
- Aucun avatar du Hub n'est modifié, copié dans la bibliothèque ni envoyé ailleurs. Le jeu ne l'écrit jamais. Avec le SDK seulement, son cache chiffré garde 6 avatars sur ordinateur et 3 sur téléphone.
- Les droits sont relus à chaque lancement. Se déconnecter efface le cache.

## Limite de la version avec le SDK

Un secret placé dans une application distribuée peut en être extrait. C'est pourquoi les versions publiques passent par le serveur, qui garde le secret.
