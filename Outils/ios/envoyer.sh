#!/bin/bash
# Sur le PC, après « Préparer le projet Xcode » dans Unity : envoie l'export vers la branche ios-xcode.
# Le code reste léger : l'export vit seul dans sa branche, en morceaux de moins de 100 Mo.
set -euo pipefail
cd "$(dirname "$0")/../.."
[ -d Builds/iOS/Unity-iPhone.xcodeproj ] || { echo "Préparez d'abord le projet Xcode dans Unity."; exit 1; }
# Le SDK de pixiv et ses identifiants ne vont jamais dans une branche publique.
if [ -n "$(find Builds/iOS -ipath '*vroidsdk*' -print -quit)" ] || grep -rqs 'Pixiv.VroidSdk' Builds/iOS/Il2CppOutputProject/Source/il2cppOutput --include='*.cpp' -l; then echo "Cet export contient le SDK VRoid Hub : envoi refusé."; exit 1; fi
T=Builds/envoi-ios
rm -rf "$T"; mkdir -p "$T"
python Outils/ios/archiver.py Builds/iOS | xz -T0 -6 > "$T/tout"
sha=$(sha256sum "$T/tout" | cut -d' ' -f1)
split -b 90m -d "$T/tout" "$T/xcode.tar.xz."
rm "$T/tout"
export GIT_INDEX_FILE="$PWD/$T/index"
for f in "$T"/xcode.tar.xz.*; do
  git update-index --add --cacheinfo "100644,$(git hash-object -w "$f"),$(basename "$f")"
done
commit=$(git commit-tree "$(git write-tree)" -m "Export Xcode ${sha:0:12}")
unset GIT_INDEX_FILE
# Cette branche ne garde que le dernier export.
git push --force origin "$commit:refs/heads/ios-xcode"
version=$(sed -n 's/^  bundleVersion: //p' ProjectSettings/ProjectSettings.asset | tr -d '\r')
printf '{\n  "version": "%s",\n  "commit": "%s",\n  "sha256": "%s"\n}\n' "$version" "$commit" "$sha" > Outils/ios/export.json
rm -rf "$T"
echo "Export envoyé. Enregistrez et envoyez Outils/ios/export.json pour lancer la compilation."
