# Âge et interactions entre joueurs

## Inscription

Le jeu demande un pseudo, « garçon, fille ou autre » et la date de naissance. La date est relue une fois : la personne ne peut plus la changer ensuite.

- La date et le genre sont dans une table à part (`ages`). Aucun autre joueur ne les reçoit, ni la tranche d'âge.
- Le genre ne change rien dans le jeu.
- Le serveur recalcule l'âge à chaque demande. Un anniversaire ouvre donc les droits tout seul.
- Un compte créé avant cette protection répond une fois, à sa prochaine connexion. D'ici là, il a les règles les plus protectrices.

## Droits

| | Moins de 10 ans | 10 à 15 ans | 16 à 17 ans | 18 ans et plus |
|---|---|---|---|---|
| Compte en ligne | Refusé | Oui | Oui | Oui |
| Tchat public | | Ni envoyé, ni reçu | Modéré | Modéré |
| Messages privés entre amis | | Fermés | Entre 16 et 17 ans | Entre adultes |
| Textes dans YAMIN | | Fermés, photos sans texte | Modérés | Modérés |
| Nom de sa maison | | Dans une liste | Libre, modéré | Libre, modéré |
| Saluer, serrer la main, danser | | Avec tous | Avec tous | Avec tous |
| Câlin | | Entre mineurs | Entre mineurs | Entre adultes |
| Bisou, embrasser, déclarer son amour | | Cachés | Cachés | Entre adultes |
| Lien « Couple virtuel » | | Caché | Caché | Entre adultes |

Moins de 10 ans : rien n'est gardé. La même connexion est refusée pendant une heure, et l'appareil pendant une journée. Un compte existant dans ce cas est fermé, mais la personne peut encore le supprimer.

## Interactions à deux

1. On touche une personne, puis on choisit l'interaction.
2. L'autre voit l'invitation : accepter, « Non merci », ne plus recevoir d'invitations, bloquer ou signaler.
3. Le geste ne se fait que si les deux ont dit oui pour la même interaction, sur deux cases voisines.

- Après un refus, la même personne ne peut plus inviter pendant 5 minutes.
- **Réglages > Sécurité > Invitations des autres joueurs** : aucune, amicales ou toutes.
- Âge, réglage et refus donnent la même réponse : « Cette personne n'accepte pas cette invitation ». On ne peut donc pas deviner l'âge de quelqu'un.
- Un geste romantique n'est envoyé qu'aux adultes présents. L'appareil d'un mineur ne le reçoit jamais.
- Hors ligne, les habitants acceptent la main, le câlin et la danse. Les interactions romantiques n'existent pas.
- Tous les gestes marchent en fauteuil roulant, d'un côté ou des deux.

## Corriger un âge

Dans **YAM Administration > Joueurs**, la fiche montre la tranche d'âge. « Corriger l'âge » demande une date et une raison. Le changement vaut tout de suite. Le journal garde les tranches, jamais la date.

## Limites

- L'âge est déclaré, pas vérifié. Une personne peut mentir, ou créer un autre compte avec une autre date.
- En France, le consentement d'un parent est nécessaire avant 15 ans pour certains traitements de données. Le jeu ne le demande pas encore.
