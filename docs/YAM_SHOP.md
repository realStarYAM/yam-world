# YAM Shop : ce qui est contrôlé, et ce qui attend un serveur

Cette page décrit la partie **hors ligne**, où les règles (`Assets/YAM/Regles/Monde.cs`) tournent sur l'appareil. En ligne, les mêmes règles tournent sur le serveur (`web/serveur/src/monde.js`), prêt et essayé mais pas encore publié : voir [WEB.md](WEB.md).

## Actif aujourd'hui, sur l'appareil

| Contrôle | Fonctionnement |
| --- | --- |
| Prix | L'interface envoie le prix affiché. Les règles le comparent au catalogue et refusent toute différence. |
| Double achat | Chaque confirmation a un numéro unique. Le même numéro ne paie et ne donne qu'une fois, même après une relance. |
| Cadeau du jour | 50 YAMS par jour du calendrier. Le jour est noté : relancer le jeu ou reculer l'horloge ne redonne rien. |
| Soldes | Chaque monnaie a ses comptes, total reçu et total dépensé. Si le solde ne suit plus, il est corrigé. |
| Fichier | La sauvegarde porte un sceau. Un fichier retouché est mis de côté et la dernière sauvegarde saine est reprise. |
| Traces | `preuves.jsonl`, dans le dossier des sauvegardes. Chaque ligne contient l'empreinte de la précédente. |

Le jeu ne bannit personne. Une trace porte toujours la mention « à vérifier », car un disque abîmé peut aussi casser un sceau.

## Limites

Le code est public et tout se passe sur l'appareil du joueur. Une personne décidée peut refaire un sceau, effacer les traces ou avancer son horloge. Ces contrôles arrêtent les erreurs, les doublons et les retouches simples, pas un vrai pirate.

## Ce que fait le serveur, une fois publié

1. Le serveur garde seul les soldes, les articles et l'heure. L'application n'envoie que des demandes.
2. Une anomalie ouvre un dossier avec ses preuves. Elle ne déclenche jamais de bannissement automatique.
3. Une personne lit le dossier et décide. Le bannissement définitif demande une triche avérée.
4. Le joueur banni voit le motif et peut contester. Une autre personne réexamine alors le dossier.
5. Un bannissement injustifié est levé, et le compte retrouve ses soldes et ses articles.
