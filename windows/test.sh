#!/bin/bash
# Vergleicht den C#-Kern der Windows-App mit dem Swift-Kern der Mac-App. Mit --update entsteht golden.txt neu.
set -euo pipefail
cd "$(dirname "$0")"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
mkdir "$tmp/src"
cp ../Sources/PixelCore/*.swift "$tmp/src/"
cp Test/golden.swift "$tmp/src/main.swift"
swiftc -O -swift-version 5 "$tmp"/src/*.swift -o "$tmp/golden"
"$tmp/golden" > "$tmp/golden.txt"
[ "${1:-}" = "--update" ] && cp "$tmp/golden.txt" Test/golden.txt
cmp "$tmp/golden.txt" Test/golden.txt || { echo "golden.txt ist veraltet: ./test.sh --update"; exit 1; }
dotnet run --project Test/Test.csproj -- Test/golden.txt ../Resources "$tmp"
"$tmp/golden" check "$tmp"
