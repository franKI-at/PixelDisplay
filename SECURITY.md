# Security policy

## Supported versions

Only the [latest release](https://github.com/franKI-at/PixelDisplay/releases/latest) receives fixes. Please check that the problem still exists there.

## Reporting a vulnerability

Please do not open a public issue for security problems. Use GitHub's private form instead:
[Report a vulnerability](https://github.com/franKI-at/PixelDisplay/security/advisories/new). Only the maintainer can see it.

Helpful details:

- the version of Pixel Display and of macOS or Windows
- the steps to reproduce the problem
- what an attacker could do with it

English and German are both fine. This is a spare-time project by one person, so an answer can take a few days.
Once a fix is released, the problem is described in the release notes, with credit to you if you like.

## Good to know

- The app is neither notarized by Apple nor signed with a Windows certificate. Only download it from the [releases page](https://github.com/franKI-at/PixelDisplay/releases), or build it yourself with `bash build.sh` or `bash windows/build.sh`.
- A display without a password can be controlled by anyone within Bluetooth range. That is a property of the hardware, and the app cannot change it.
- The app installs an update only if its Ed25519 signature matches the public key built into the app (`Sources/PixelCore/Update.swift`, `windows/Core/Misc.cs`). The private key is not part of this repository.
- The app itself collects no data. Its daily update check, which can be turned off, asks GitHub for the latest release. For the optional Claude limits it runs Claude Code and never reads your credentials.
