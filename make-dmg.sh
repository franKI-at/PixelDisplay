#!/bin/bash
# Baut die Installationsdatei "build/Pixel Display <Version>.dmg".
set -euo pipefail
cd "$(dirname "$0")"
bash build.sh
version="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' Info.plist)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
stage="$tmp/stage"
mkdir "$stage"
ditto --norsrc "build/Pixel Display.app" "$stage/Pixel Display.app"
find "$stage" -name '._*' -delete
codesign --verify --strict "$stage/Pixel Display.app"
ln -s /Applications "$stage/Applications"
cp installer/*.txt "$stage/"
# Fenstergröße und Lage der Symbole
if [ -f installer/DS_Store ]; then cp installer/DS_Store "$stage/.DS_Store"; fi
out="build/Pixel Display $version.dmg"
# Auf der internen Platte erzeugen und erst fertig ablegen.
hdiutil create -quiet -volname "Pixel Display" -srcfolder "$stage" -fs HFS+ -format UDZO "$tmp/out.dmg"
hdiutil verify -quiet "$tmp/out.dmg"
cp "$tmp/out.dmg" "$out"
echo "Fertig: $out"
