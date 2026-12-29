#!/bin/bash
# Sur le PC, après « Construire pour le Web » dans Unity : prépare le site, l'essaie, puis l'envoie dans la branche web-site.
# GitHub Actions publie ensuite chez Cloudflare. Unity n'a pas de licence chez GitHub : la compilation se fait donc ici.
#   bash Outils/web/envoyer.sh          prépare et vérifie sans rien envoyer
#   bash Outils/web/envoyer.sh --envoi  envoie aussi
set -euo pipefail
cd "$(dirname "$0")/../.."
node Outils/web/preparer.mjs
node Outils/web/controler.mjs
node --test --test-timeout=15000 --test-force-exit web/serveur/essais/*.test.mjs
[ "${1:-}" = "--envoi" ] || { echo "Tout est prêt. Ajoutez --envoi pour publier."; exit 0; }
T=Builds/envoi-web
rm -rf "$T"; mkdir -p "$T"
export GIT_INDEX_FILE="$PWD/$T/index"
# Mêmes chemins que le projet, avec seulement le site, le serveur et ses données.
git add -f Builds/Web/site web/serveur Outils/web Assets/StreamingAssets/yam/{catalogue,modules,textes,vehicules,ville}.json Assets/StreamingAssets/yam/langues/*.json .github/workflows/web.yml
commit=$(git commit-tree "$(git write-tree)" -m "Site Web $(sed -n 's/^  bundleVersion: //p' ProjectSettings/ProjectSettings.asset | tr -d '\r')")
unset GIT_INDEX_FILE
rm -rf "$T"
# Cette branche ne garde que le dernier site.
git push --force origin "$commit:refs/heads/web-site"
echo "Site envoyé. GitHub Actions le publie chez Cloudflare."
