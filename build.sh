#!/bin/bash
# Baut "build/Pixel Display.app". Braucht nur die Xcode Command Line Tools.
set -euo pipefail
cd "$(dirname "$0")"
# Auf der internen Platte bauen: Auf exFAT-Laufwerken lässt sich eine App nicht signieren.
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
app="$tmp/Pixel Display.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$tmp/AppIcon.iconset"
# App und Symbol hängen nicht voneinander ab, darum gleichzeitig.
swiftc -O -swift-version 5 -parse-as-library -target "$(uname -m)-apple-macosx14.0" \
  Sources/PixelCore/*.swift Sources/PixelDisplay/*.swift -o "$app/Contents/MacOS/PixelDisplay" &
compile=$!
swiftc icon.swift -o "$tmp/icon"
for s in 16 32 128 256 512; do
  "$tmp/icon" $s "$tmp/AppIcon.iconset/icon_${s}x${s}.png"
  "$tmp/icon" $((s * 2)) "$tmp/AppIcon.iconset/icon_${s}x${s}@2x.png"
done
wait $compile
iconutil -c icns "$tmp/AppIcon.iconset" -o "$app/Contents/Resources/AppIcon.icns"
cp Info.plist "$app/Contents/Info.plist"
cp LICENSE THIRD_PARTY_LICENSES.txt "$app/Contents/Resources/"
cp -R Resources/*.lproj "$app/Contents/Resources/"
find "$app" -name '._*' -delete
codesign --force --sign - "$app"
mkdir -p build
rm -rf "build/Pixel Display.app"
cp -R "$app" build/
codesign --verify --strict "build/Pixel Display.app"
echo "Fertig: build/Pixel Display.app"
