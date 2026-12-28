#!/bin/bash
# Range l'application dans Payload, crée l'IPA, puis contrôle le fichier obtenu.
set -euo pipefail
stop() { echo "::error::$1"; exit 1; }
PRODUITS="$RUNNER_TEMP/dd/Build/Products/Release-iphoneos"
apps=()
while IFS= read -r a; do apps+=("$a"); done < <(find "$PRODUITS" -maxdepth 1 -name '*.app' -type d)
[ "${#apps[@]}" -eq 1 ] || stop "${#apps[@]} application(s) trouvée(s) au lieu d'une."

rm -rf sortie ipa && mkdir -p sortie ipa/Payload
ditto "${apps[0]}" "ipa/Payload/$(basename "${apps[0]}")"
# Aucune trace de signature : Signulous ajoute la sienne.
find ipa/Payload \( -name _CodeSignature -o -name embedded.mobileprovision \) -prune -exec rm -rf {} +

lire() { /usr/libexec/PlistBuddy -c "Print :$1" "$2" 2>/dev/null || true; }
plist="ipa/Payload/$(basename "${apps[0]}")/Info.plist"
version=$(lire CFBundleShortVersionString "$plist")
propre=$(basename "${apps[0]}" .app | tr -cs 'A-Za-z0-9.\n' '-' | sed 's/^-*//;s/-*$//')
version_propre=$(echo "${version:-0}" | tr -cd 'A-Za-z0-9.')
nom="${propre:-Application}-$version_propre-non-signe.ipa"
(cd ipa && zip -qry -X "../sortie/$nom" Payload)

# Contrôle de l'IPA lui-même, une fois rouvert.
unzip -tq "sortie/$nom"
rm -rf controle && mkdir controle && ditto -x -k "sortie/$nom" controle
[ "$(ls controle)" = Payload ] || stop "L'IPA ne contient pas seulement Payload."
app=$(find controle/Payload -maxdepth 1 -name '*.app' -type d)
p="$app/Info.plist"
plutil -lint -s "$p" || stop "Info.plist invalide."
id=$(lire CFBundleIdentifier "$p"); exe=$(lire CFBundleExecutable "$p"); mini=$(lire MinimumOSVersion "$p")
[ -n "$id" ] && [ -n "$exe" ] && [ -n "$version" ] || stop "Identifiant, programme ou version absent."
[ -x "$app/$exe" ] || stop "Programme absent ou non exécutable."
familles=$(lire UIDeviceFamily "$p" | tr -cd '12')
[ "$familles" = 12 ] || stop "L'application ne vise pas à la fois iPhone et iPad."
n=0
while IFS= read -r f; do
  file -b "$f" | grep 'Mach-O' > /dev/null || continue
  archs=$(lipo -archs "$f")
  [ "$archs" = arm64 ] || stop "$(basename "$f") : architecture $archs au lieu de arm64."
  otool -l "$f" | grep -E 'platform (2|IOS)$|LC_VERSION_MIN_IPHONEOS' > /dev/null || stop "$(basename "$f") n'est pas compilé pour iOS."
  n=$((n + 1))
done < <(find "$app" -type f \( -perm -u+x -o -name '*.dylib' -o -path '*.framework/*' \))
[ "$n" -gt 0 ] || stop "Aucun programme trouvé."
[ -z "$(find controle \( -name _CodeSignature -o -name embedded.mobileprovision \))" ] || stop "Il reste une signature."

(cd sortie && shasum -a 256 "$nom" > "$nom.sha256")
taille=$(du -m "sortie/$nom" | cut -f1)
{ echo "nom=$nom"; echo "version=$version_propre"; } >> "$GITHUB_OUTPUT"
{
  echo "### IPA non signé"
  echo "| Contrôle | Résultat |"
  echo "|---|---|"
  echo "| Fichier | $nom, $taille Mo |"
  echo "| Identifiant | $id |"
  echo "| Version | $version, iOS $mini minimum |"
  echo "| Appareils | iPhone et iPad, ARM64 ($n programmes contrôlés) |"
  echo "| Empreinte SHA-256 | $(cut -d' ' -f1 "sortie/$nom.sha256") |"
} | tee -a "$GITHUB_STEP_SUMMARY"
rm -rf ipa controle
