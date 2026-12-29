# Accessibilité et handicap

## Avatar

À la création de l'avatar, puis à tout moment dans **YAM Fashion Studio > Accessibilité** : sans handicap, avec handicap, ou préfère ne pas préciser.

- Le choix concerne seulement l'avatar. Aucune information médicale n'est demandée.
- La réponse n'est jamais envoyée aux autres joueurs. Ils voient seulement l'équipement porté.
- Équipements gratuits : neuf fauteuils roulants, béquilles, déambulateur, canne de marche, canne blanche et appareils auditifs.
- Toutes les activités restent ouvertes, danse comprise.

## Les neuf fauteuils

| Fauteuil | Catégorie | Comment il avance |
|---|---|---|
| Fauteuil de ville | Manuel | Mains sur les cerceaux |
| Fauteuil sport | Manuel | Mains sur les cerceaux |
| YAM Royal Comfort | Manuel | Mains sur les cerceaux |
| YAM Cloud Comfort | Manuel | Mains sur les cerceaux |
| YAM iChair Pro Max | Manuel | Mains sur les cerceaux |
| Fauteuil électrique | Électrique | Commande |
| Électrique six roues | Électrique | Commande d'origine du modèle |
| YAM Q4 e-tron RS | Électrique | Commande d'origine du modèle |
| Manuel et e-pilot | Hybride | Assistance électrique, et peut être poussé |

La catégorie est dans `catalogue.json` (`power`). Les mesures de chaque modèle (cerceaux, poignées, commande) sont dans son fichier `vehicules/*.json` : aucun réglage n'est commun à tous.

La commande d'un fauteuil électrique se place à droite ou à gauche dans le studio.

## Aider

On touche une personne, puis **Aider**. L'une est debout, l'autre en fauteuil. Rien ne commence sans l'accord des deux, et chacune arrête quand elle veut.

- **Fauteuil manuel ou hybride** : l'accompagnateur pousse et marche derrière.
- **Fauteuil électrique** : il marche à côté.

L'aide est amicale : elle est ouverte à tous les âges. Bloquer quelqu'un ou fermer ses invitations l'empêche aussi.

### Conduite d'un fauteuil électrique

| | Qui conduit | Main de la personne assise | Accompagnateur |
|---|---|---|---|
| Autonome | La personne assise | Sur la commande | À côté |
| Assistée | L'accompagnateur | Sur la cuisse ou l'accoudoir | Voir ci-dessous |

- L'aide commence toujours en conduite autonome.
- Seule la personne assise peut laisser conduire. L'accompagnateur peut le proposer ; après un refus, il attend une minute.
- La personne assise reprend le contrôle avec le bouton, ou simplement en se déplaçant.

Aucun des modèles n'a de joystick à l'arrière. Le « Fauteuil électrique » et le Q4 ont de vraies poignées : l'accompagnateur les tient. Le six roues n'en a pas : il reste à côté. Aucune pièce n'a été inventée.

## Limites

- Essayé sous Windows et dans Edge, jamais sur un vrai téléphone.
- Les trois modèles YAM Royal, Cloud et iChair gardent des retouches antérieures, comme les rayons refaits du Royal. Seuls les faux joysticks ont été retirés.
