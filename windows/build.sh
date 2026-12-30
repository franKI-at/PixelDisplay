#!/bin/bash
# Baut die Windows-App als einzelne EXE nach ../build. Läuft mit dem .NET SDK 10 auf macOS, Linux oder Windows (Git Bash).
set -euo pipefail
cd "$(dirname "$0")"
python3 strings-check.py
out="$(mktemp -d)"
trap 'rm -rf "$out"' EXIT
dotnet publish App/App.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 -o "$out" "$@"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)"
mkdir -p ../build
cp "$out/PixelDisplay.exe" "../build/Pixel Display $version.exe"
# Persönliche Pfade dürfen nicht in die Datei.
for f in PixelDisplay PixelDisplay.Core; do find "${PIXELDISPLAY_OUT:-.}" -path "*elease*" -name "$f.dll" -not -name "._*"; done | while read -r f; do if strings -a "$f" | grep -q "$HOME"; then echo "Pfad in $f"; exit 1; fi; done
rm -f "../build/Pixel Display $version.exe.sig"
# Ohne Unterschrift nimmt die App die Datei nicht als Update an, siehe make-dmg.sh.
key="${PIXELDISPLAY_KEY:-$HOME/Git/PixelDisplay-Updateschluessel.txt}"
if [ -f "$key" ] && command -v swiftc >/dev/null; then
  swiftc ../sign-update.swift -o "$out/sign"
  "$out/sign" sign "$key" "../build/Pixel Display $version.exe" > "../build/Pixel Display $version.exe.sig"
  echo "Unterschrieben: build/Pixel Display $version.exe.sig"
else
  echo "Hinweis: Kein Schlüssel gefunden, die Datei taugt nicht als Update."
fi
ls -lh "../build/Pixel Display $version.exe"
