# VRoid Hub dans YAM World

YAM World peut porter un avatar directement depuis VRoid Hub, avec le SDK officiel de pixiv (0.5.2, vérifié avec Unity 6000.7.1f1).
Sans le SDK, tout le reste du jeu fonctionne, et l'onglet VRoid Hub propose l'importation d'un fichier VRM.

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
| Adresses de retour | `http://127.0.0.1` (Windows, macOS), `yamworld://vroidhub` (Android, iOS), `urn:ietf:wg:oauth:2.0:oob` (Linux, code à recopier) |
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
- Aucun avatar du Hub n'est modifié, copié dans la bibliothèque ni envoyé ailleurs. Le jeu ne l'écrit jamais : seul le cache chiffré du SDK le garde, 6 avatars sur ordinateur et 3 sur téléphone.
- Les droits sont relus à chaque lancement. Se déconnecter efface le cache.

## Limite à connaître

Un secret placé dans une application distribuée peut en être extrait. Le garder hors de GitHub évite sa publication, pas son extraction d'un jeu diffusé. La solution complète est un petit serveur qui garde le secret, et pixiv demande son accord avant tout usage de l'API par un serveur.
