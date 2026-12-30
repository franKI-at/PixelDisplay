# Pixel Display

**English** · [Deutsch](README.de.md)

A native macOS app for Bluetooth LED matrix displays that are normally controlled with the “iPixel Color” phone app.
No account, no cloud, no tracking: the app talks directly to your display.

![The display cycling through a countdown, penguins, Halloween and the Claude limits](docs/display.gif)

## Features

- **Text** with emoji, colors and scrolling, in a pixel font made for 16 rows
- **Images and GIFs** by drag and drop
- **Drawing**, optionally live on the display
- **53 presets** for the seasons, parties and everyday life, sorted into collapsible categories
- **Your own countdowns** for birthdays, vacations and more, updated every day
- **Clock, stopwatch and scoreboard**, brightness and orientation
- **Slots 1 to 10** with a preview of what you stored
- **Claude limits**: shows your 5-hour and weekly usage, in turn with the other slots (optional)
- Keeps running in the menu bar and can start at login
- **Six languages**: English, German, Spanish, French, Italian and Portuguese, following macOS or chosen by hand

Some of the built-in presets:

![Animated samples of the built-in presets](docs/en/presets.gif)

| Presets | Text |
|---|---|
| ![Presets page with custom countdowns](docs/en/app-presets.png) | ![Text page with preview](docs/en/app-text.gif) |

## Requirements

- macOS 14 or later. So far built and used only on a Mac with Apple silicon running macOS 27.
- A compatible display. **Only 64 × 16 (device type 131) has been tested on real hardware.** Other sizes are supported in
  the code but untested. If you try one, please [report how it went](../../issues/new/choose).
- Not supported: displays with a password, and the music rhythm mode.

## Installation

1. Download the DMG file from the [releases page](../../releases) and open it.
2. Double-click **Pixel Display** and choose **Install**. This also replaces an older version.
3. Allow Bluetooth access, then click **Connect display** at the top right.

The display accepts only one connection, so close the app on your phone first.

### macOS says the app cannot be verified

The app is not notarized by Apple, because that requires a paid developer account. Only open it if you trust the source, or
build it yourself:

1. Close the message with **Done**.
2. Open **System Settings › Privacy & Security**.
3. Next to “Pixel Display” at the bottom, click **Open Anyway** and confirm.

This is needed once per version. macOS may also ask for Bluetooth access again after an update.

## Good to know

- **Menu bar:** Closing the window does not quit the app. Click the menu bar icon to open the window, right-click it for the
  menu with “Quit Pixel Display”. If the icon is missing, a menu bar manager may be hiding it.
- **Countdowns** are sent again after midnight. One stored in a slot keeps updating even if you send something to other slots;
  with “Show only” it ends as soon as you send something else. The app has to be running. If the Mac was asleep or the display
  was disconnected, it catches up later.
- **Rotation:** The display shows all filled slots one after another. It stops at a gap, so the app moves contents up when you
  delete one.
- **Slots:** The display cannot be read. The app remembers what it sent itself, so changes made on a phone do not appear.
- **Claude limits** need Claude Code and a one-time sign-in. The app runs `claude -p "/usage"` and never reads your credentials.

## Building from source

You only need the Xcode Command Line Tools (`xcode-select --install`), not Xcode:

```bash
bash build.sh
```

This creates `build/Pixel Display.app`. Two more scripts:

- `bash test.sh` runs the tests, no display required
- `bash make-dmg.sh` builds the app and the installer DMG for the processor type of your Mac

| Folder | Contents |
|---|---|
| `Sources/PixelCore` | Protocol, PNG, GIF and text encoding, presets |
| `Sources/PixelDisplay` | Bluetooth and user interface |
| `Sources/SelfTest` | Tests |
| `Resources` | Translations |
| `installer` | Instructions and window layout of the DMG |

## Feedback

[Suggestions are welcome :-)](../../issues/new/choose) In English or German, whether it is an idea, a wish or a bug.

Translations, new presets and reports about other display sizes help too, see [CONTRIBUTING.md](CONTRIBUTING.md).

## License and credits

[MIT](LICENSE). The Bluetooth protocol is based on [pypixelcolor](https://github.com/lucagoc/pypixelcolor) (MIT, © 2025 Lucas Balmès),
most of the pixel font comes from [Adafruit GFX](https://github.com/adafruit/Adafruit-GFX-Library) (BSD, © 2012 Adafruit Industries).
The full texts are in [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt).

This is an independent project. It is not affiliated with the maker of the displays or of “iPixel Color”, nor with Anthropic.
