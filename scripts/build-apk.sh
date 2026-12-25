#!/usr/bin/env bash
# Buduje podpisany APK. Zawsze od zera: build przyrostowy potrafi dać niepełny APK, który pada przy starcie.
# Wymaga: ANDROID_HOME, KEYSTORE (plik klucza), KEYSTORE_PASS_FILE (plik z hasłem). Argumenty: plik wynikowy, opcjonalnie RID.
set -euo pipefail
wynik=$(realpath -m "${1:?podaj plik wynikowy}")
rid=${2:-android-arm64}
cd "$(dirname "$0")/.."
app=src/FitnesAppka
rm -rf $app/bin $app/obj src/FitnesAppka.Core/bin src/FitnesAppka.Core/obj
dotnet publish $app -c Release -p:FitnesRid="$rid" -p:AndroidSdkDirectory="$ANDROID_HOME"

narzedzia=$(ls -d "$ANDROID_HOME"/build-tools/* | sort -V | tail -1)
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
"$narzedzia/zipalign" -f -P 16 4 $app/bin/Release/net10.0-android/com.example.fitnesappka.apk "$tmp/a.apk"
"$narzedzia/apksigner" sign --ks "$KEYSTORE" --ks-key-alias fitnesappka --ks-pass "file:$KEYSTORE_PASS_FILE" --out "$wynik" "$tmp/a.apk"
"$narzedzia/apksigner" verify "$wynik"

# Kontrola kompletności: brak tych plików oznacza zepsuty build.
unzip -l "$wynik" > "$tmp/lista"
grep -q "META-INF/services/kotlinx.coroutines.internal.MainDispatcherFactory" "$tmp/lista" || { echo "APK niepełny" >&2; exit 1; }
echo "OK: $wynik ($(tail -1 "$tmp/lista" | awk '{print $2}') plików)"
