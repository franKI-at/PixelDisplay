#!/bin/bash
# Prüft Protokoll und Bildkodierung ohne Display.
set -euo pipefail
cd "$(dirname "$0")"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
swiftc -O -swift-version 5 Sources/PixelCore/*.swift Sources/SelfTest/main.swift -o "$tmp/selftest"
"$tmp/selftest"
