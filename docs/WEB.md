# YAM World Web : Cloudflare Workers, offre gratuite

Le jeu est compilé en WebGL sur le PC, car Unity n'a pas de licence chez GitHub. Le site est envoyé dans la branche `web-site`, puis GitHub Actions le vérifie et le publie chez Cloudflare.

| Élément | Où | Rôle |
|---|---|---|
| Page et application installable (PWA) | `web/page/` | Accueil, installation, copie hors connexion |
| Serveur | `web/serveur/src/` | Workers et un objet durable : comptes, lieux, chat, monnaies |
| Base D1 | `web/serveur/migrations/` | Comptes, profils, reçus, preuves, signalements, sanctions |
| Configuration | `web/serveur/wrangler.jsonc` | Aucun secret, aucun numéro de compte |
| Publication | `.github/workflows/web.yml` | Contrôle des tailles, essais, puis déploiement |

## À faire une seule fois

### 1. Dans Cloudflare

1. Créer un compte gratuit, puis ouvrir **Workers & Pages**. Cloudflare demande de choisir un nom : il donne l'adresse `https://yam-world.<nom>.workers.dev`.
2. Copier l'**Account ID**, affiché sur cette page.
3. **Manage account > API Tokens > Create Token**, modèle **Edit Cloudflare Workers**. Ajouter la permission **Account, D1, Edit**, absente du modèle. Limiter le jeton à ce compte.

Il n'y a **aucune commande de compilation à renseigner dans Cloudflare**, et le dépôt n'a pas à y être relié : GitHub Actions fait tout.

### 2. Dans GitHub

**Settings > Secrets and variables > Actions > New repository secret** :

| Nom | Valeur |
|---|---|
| `CLOUDFLARE_API_TOKEN` | le jeton créé à l'étape 1 |
| `CLOUDFLARE_ACCOUNT_ID` | l'Account ID |

### 3. Clé de modération, après la première publication

Dans Cloudflare : **Workers & Pages > yam-world > Settings > Variables and Secrets > Add**, type **Secret**, nom `CLE_MODERATION`, valeur d'au moins 24 caractères au hasard. Sans elle, la modération reste fermée.

### 4. Compte ADMIN du fondateur

1. Dans le jeu publié, créer son compte en ligne et garder sa clé de secours en lieu sûr.
2. **Réglages > Compte > Copier l'identifiant** : 16 caractères, par exemple `0123456789abcdef`.
3. Dans Cloudflare, au même endroit que l'étape 3 : type **Secret**, nom `COMPTE_ADMIN`, valeur : cet identifiant.
4. Se reconnecter au jeu. Le badge ADMIN apparaît, avec **YAM Menu > Mon compte > Administration**.

Sans cette variable, personne n'est ADMIN. Elle ne se règle que dans Cloudflare : ni le jeu, ni le dépôt, ni une autre personne ne peuvent donner ce rôle. Connaître l'identifiant ne permet pas d'ouvrir le compte. La clé de secours, elle, le permet : ne jamais la partager. Voir [ROLES.md](ROLES.md).

## Publier

Dans Unity : **YAM World > Construire pour le Web**. Puis, dans Git Bash :

```
bash Outils/web/envoyer.sh           # prépare et vérifie, n'envoie rien
bash Outils/web/envoyer.sh --envoi   # publie
```

La base D1 est créée à la première publication. Les suivantes gardent les comptes.

Pour ouvrir le même jeu en ligne sur Android, iPhone et iPad, écrire l'adresse publiée dans `Assets/YAM/Resources/Serveur.txt`, puis reconstruire les applications. Sans ce fichier, elles jouent hors ligne.

### Autre possibilité : relier Cloudflare au dépôt

À choisir **à la place** de GitHub Actions, jamais avec. Dans **Workers & Pages > Create > Import a repository** :

| Champ | Valeur |
|---|---|
| Project name | `yam-world` |
| Production branch | `web-site` |
| Build command | `node Outils/web/controler.mjs` |
| Deploy command | `node Outils/web/deployer.mjs` |
| Root directory | `/` |
| Builds for non-production branches | désactivé |

Le jeton créé par Cloudflare doit lui aussi avoir la permission **D1, Edit**.

## Essayer sur le PC

```
node Outils/web/local.mjs                                          # http://localhost:8787
node --test --test-force-exit web/serveur/essais/*.test.mjs  # essais du serveur
```

Ce serveur local imite Cloudflare. Il ne remplace pas un essai de l'adresse publiée.

## Après une publication

La page change tout de suite, mais Cloudflare garde l'ancien programme du serveur jusqu'à 5 minutes quand quelqu'un joue. Pendant ce temps, les nouveautés du serveur sont refusées, puis les liaisons sont coupées une fois et le jeu se reconnecte. Attendre 5 minutes avant de contrôler le site.

## Limites de l'offre gratuite

| Limite | Valeur | YAM World |
|---|---|---|
| Taille d'un fichier | 25 Mio | 7,2 Mio au plus |
| Nombre de fichiers | 20 000 | 74 |
| Demandes au programme | 100 000 par jour | environ 25 pour une première visite, puis une pour 20 messages du jeu |
| Objet durable | 13 000 Go-s par jour | 11 059 s'il tourne sans arrêt |
| Écritures D1 | 100 000 par jour | regroupées, une par joueur toutes les 30 secondes au plus, et à chaque achat |
| Photos YAMIN | 5 Go par compte Cloudflare | 800 Mo au plus, puis refus des nouvelles photos |

Au-delà, Cloudflare refuse les demandes jusqu'à minuit UTC. Rien n'est facturé sans passer à l'offre payante. `node Outils/web/controler.mjs` refuse un site qui dépasse les deux premières limites.

## Sécurité

- Le navigateur envoie des intentions. Prix, soldes, récompenses, places et vitesse sont décidés par le serveur.
- Ni e-mail, ni mot de passe. Un jeton secret par appareil, un code de liaison valable 10 minutes, une clé de secours. La base n'en garde que l'empreinte.
- Une action impossible est refusée et notée. Aucun bannissement automatique : une personne décide, avec un motif obligatoire. La personne bannie peut contester depuis le jeu.
- Les adresses IP servent à limiter les demandes, en mémoire, une journée au plus. Elles ne sont pas enregistrées.
- Une partie hors ligne se reprend une seule fois, sans YVIP ni objet YVIP ou de saison, avec 1 000 YAMS et 10 000 IAMS au plus.
- Signalements et traces sont effacés après 90 jours, sauf ceux qui ont conduit à un bannissement.

## Modération

Tout se fait dans le jeu, avec YAM Administration : voir [ROLES.md](ROLES.md). Les adresses ci-dessous servent de secours. Toutes les demandes sont en `POST`, avec l'en-tête `Authorization: Bearer <CLE_MODERATION>` :

| Adresse | Corps |
|---|---|
| `/api/moderation/liste` | `{}` |
| `/api/moderation/dossier` | `{"compte": "…"}` |
| `/api/moderation/bannir` | `{"compte": "…", "raison": "…", "jours": 7, "genre": "signalement", "preuve": 12}` ; `jours` à 0 : sans fin ; `genre` : `signalement` ou `trace` |
| `/api/moderation/lever` | `{"compte": "…"}` |
| `/api/moderation/refuser` | `{"id": 3, "reponse": "…"}` |
| `/api/moderation/vu` | `{"id": 3}` : signalement traité |
| `/api/moderation/contenu` | `{"genre": "publication", "id": 8, "masquer": true}` ; `genre` : `publication` ou `commentaire` ; `masquer` à `false` le remet |
| `/api/moderation/annonce` | `{"texte": "…"}` : annonce officielle dans YAMIN |

Trois signalements de personnes différentes masquent une publication ou un commentaire, en attendant cette décision. Une photo signalée se lit avec la même clé, en `GET`, sur `/api/photo/<numéro>`.

Fonctionnement de YAMIN et de YAM Camera : [YAMIN.md](YAMIN.md).

## VRoid Hub

Le serveur garde le secret et interroge VRoid Hub ; le navigateur télécharge le modèle chez pixiv. La connexion reste réservée au compte fondateur jusqu'à l'accord de pixiv : voir [VROID_HUB.md](VROID_HUB.md). L'importation d'un fichier VRM 0.x ou 1.0 est ouverte à tous.
