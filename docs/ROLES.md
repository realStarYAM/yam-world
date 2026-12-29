# Rôles : ADMIN, YVIP et NORMAL

| | ADMIN | YVIP | NORMAL |
|---|---|---|---|
| Qui | Un seul compte, celui de `COMPTE_ADMIN` | Membre dont la durée YVIP n'est pas finie | Tout le monde |
| Badge | Écu vert et or | Médaillon doré à couronne | Aucun |
| Tchat public | Nom or, texte vert | Or | Blanc |
| YAMS et IAMS | Illimités, symbole ∞ | Limités | Limités |
| Avantages YVIP | Permanents | Pendant la durée | Aperçu des thèmes seulement |
| Panneau d'administration | Oui | Non | Non |

Priorité : ADMIN, puis YVIP, puis NORMAL.

## Comment c'est vérifié

- Le serveur calcule le rôle à chaque demande, à partir de l'identifiant du compte ouvert par son jeton secret. Un pseudonyme n'est jamais regardé.
- Le rôle n'est écrit dans aucun profil. Une partie importée, un champ ajouté ou une page modifiée ne changent rien.
- Couleurs et badges viennent du rôle envoyé par le serveur avec chaque message. Aucun champ de couleur n'existe dans une demande, et les balises de texte ne sont pas interprétées.
- Les noms contenant « admin », « modérateur », « staff » ou « officiel » sont refusés.
- Une demande d'administration venue d'un autre compte est refusée et laisse une trace. Aucune sanction n'est automatique.
- Les achats de l'ADMIN ne touchent pas à ses soldes : si le rôle est retiré, il retrouve les soldes d'avant.
- Hors ligne, personne n'est ADMIN, car une sauvegarde d'appareil se modifie.

## Panneau d'administration

Il s'ouvre depuis le YAM Menu, sous le nom **YAM Administration**. Une pastille y compte les dossiers à lire.

- **Joueurs** : recherche par nom ou identifiant, fiche, récompenses (YAMS, IAMS, jours YVIP, objet), avertissement, tchat coupé, renvoi sur la place, bannissement.
- **Signalements** : contestations, signalements avec leurs preuves, traces techniques.
- **Bannis** : personnes bannies, avec le motif, la date de fin et le bouton Débannir.
- **Historique** : sanctions et signalements passés.
- **Événements** : lancer un événement de 30 minutes à 24 heures, publier une annonce.
- **Journal** : toutes les actions, avec la date, la personne visée et la raison.

### Bannissement

- Le motif est obligatoire et montré à la personne. La durée se choisit en heures, en jours (dix ans au plus) ou à vie.
- La preuve est jointe quand la décision part d'un signalement. Elle est facultative depuis un profil.
- Le compte est déconnecté tout de suite et refusé jusqu'à la fin, dans toutes les villes et sur toutes les plateformes. Le jeu hors ligne reste possible.
- La personne peut contester depuis l'écran de bannissement. Une personne accepte ou refuse, avec une réponse.
- Aucun bannissement n'est automatique. Un contenu signalé par trois personnes est seulement masqué, en attendant la décision.
- Le jeu ne suit pas les appareils : une personne bannie peut créer un autre compte, à bannir à son tour.

### Garanties

Une récompense porte un numéro : la même demande n'est jamais payée deux fois. Une action qui ne peut pas être inscrite au journal n'a pas lieu. Le programme ne modifie et n'efface aucune ligne du journal ; le propriétaire du compte Cloudflare garde, lui, l'accès direct à la base. Les lignes restent même si la personne supprime son compte.

Essais : `web/serveur/essais/roles.test.mjs` contre l'usurpation, `web/serveur/essais/moderation.test.mjs` pour les signalements et les bannissements.
