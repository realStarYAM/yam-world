#!/bin/bash
# Compile en Release pour iPhone et iPad, ARM64, sans signature Apple.
set -uo pipefail
LOG="$RUNNER_TEMP/xcodebuild.log"
debut=$SECONDS
xcodebuild "$DRAPEAU" "$CHEMIN" -scheme "$SCHEME" \
  -configuration Release -sdk iphoneos -destination 'generic/platform=iOS' \
  -derivedDataPath "$RUNNER_TEMP/dd" -clonedSourcePackagesDirPath "$RUNNER_TEMP/paquets" \
  -skipPackagePluginValidation -skipMacroValidation \
  ARCHS=arm64 ONLY_ACTIVE_ARCH=NO TARGETED_DEVICE_FAMILY=1,2 \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY= DEVELOPMENT_TEAM= PROVISIONING_PROFILE_SPECIFIER= \
  COMPILATION_CACHE_ENABLE_CACHING=YES COMPILER_INDEX_STORE_ENABLE=NO DEBUG_INFORMATION_FORMAT=dwarf \
  build > "$LOG" 2>&1 &
pid=$!
while kill -0 $pid 2>/dev/null; do
  sleep 20
  echo "$((SECONDS - debut)) s : $(tail -n 1 "$LOG" | cut -c1-160)"
done
wait $pid
code=$?
duree=$((SECONDS - debut))
erreurs=$(grep -E '(^|[[:space:]:])(fatal )?error: |^Undefined symbols|^ld: |^\*\* BUILD FAILED' "$LOG" | sort -u | head -n 20)
{
  echo "### Compilation"
  if [ $code -eq 0 ] && grep -q '\*\* BUILD SUCCEEDED \*\*' "$LOG"; then
    echo "Réussie en $duree s, avec $(grep -cE 'warning: ' "$LOG") avertissement(s)."
  else
    echo "**Échec** après $duree s."
    printf '\n```\n%s\n```\n' "$erreurs"
  fi
} >> "$GITHUB_STEP_SUMMARY"
if [ $code -ne 0 ] || ! grep -q '\*\* BUILD SUCCEEDED \*\*' "$LOG"; then
  echo "$erreurs" | while IFS= read -r l; do [ -n "$l" ] && echo "::error::$l"; done
  tail -n 60 "$LOG"
  exit 1
fi
echo "Compilation réussie en $duree s."
