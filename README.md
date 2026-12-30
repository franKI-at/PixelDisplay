# Pixel Display

**English** · [Deutsch](README.de.md)

An app for macOS and Windows that controls Bluetooth LED matrix displays, which normally need the “iPixel Color” phone app.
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
- **Updates** found, downloaded and installed by the app, once you agree
- Keeps running in the menu bar (Windows: next to the clock) and can start at login
- **Six languages**: English, German, Spanish, French, Italian and Portuguese, following your system or chosen by hand

Some of the built-in presets:

![Animated samples of the built-in presets](docs/en/presets.gif)

| Presets | Text |
|---|---|
| ![Presets page with custom countdowns](docs/en/app-presets.png) | ![Text page with preview](docs/en/app-text.gif) |

The Windows app, here with a simulated display:

![Presets page of the Windows app](docs/en/app-windows.png)

## Requirements

- **Mac:** macOS 14 or later. The download is for Apple silicon; so far it has been used only with macOS 27.
- **Windows:** Windows 10 version 2004 or later, or Windows 11, with an Intel or AMD processor (64-bit) and Bluetooth LE.
- A compatible display. **Only 64 × 16 (device type 131) has been tested on real hardware.** Other sizes are supported in
  the code but untested. If you try one, please [report how it went](../../issues/new/choose).
- Not supported: displays with a password, and the music rhythm mode.

## Installation on a Mac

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

This is needed once per version that you download yourself. macOS may also ask for Bluetooth access again after an update.

## Installation on Windows

1. Download the EXE file from the [releases page](../../releases) and open it.
2. Choose **Install**. The app is set up for your user account only and needs no administrator rights. **Just open here** runs it
   without installing.
3. Click **Connect display** at the top right. The display does not have to be paired in the Windows settings.

Windows may say that it protected your PC, because the app is not signed with a paid certificate. Only continue if you trust the
source: click **More info**, then **Run anyway**.

To remove the app, use **Settings › Apps › Installed apps** in Windows. Your settings stay in `%APPDATA%\Pixel Display`.

Differences from the Mac app:

- Emoji look like those of Windows, and HEIC photos cannot be opened.
- **The Claude limits have not been tested on Windows yet.** [Please report](../../issues/new/choose) if you try them.
- If the connection fails, `%APPDATA%\Pixel Display\Protokoll.txt` shows what happened since the last start. It helps to add it to a report.

## Updates

From version 0.807 on, the app asks GitHub for a new version once a day and shows it in the window and in the menu bar or next to the clock. It installs one
only when you click, and only if the file carries the developer's signature. On a Mac, the previous version goes to the Trash. You can turn the
search off or start it yourself under **Settings › Updates**. If you have version 0.806 or older, install the new one by hand once.

If an update fails, the installed version stays as it is. The full message is under **Settings › Updates**:

| Message | What it means and what to do |
|---|---|
| The update is damaged or does not come from the developer. | The download was incomplete, or the file does not match its signature or version. Try again. If it keeps happening, do not install the file by hand, and [report it](SECURITY.md). |
| GitHub answered with error … | GitHub is unavailable or limits the number of requests, usually for an hour at most. Try again later. |
| GitHub’s answer contains no update that the app can install by itself. | The newest release has no signed file. Get it from the [releases page](../../releases). |
| Version … does not run on this Mac. | The new version needs a newer macOS or another processor. Keep the current version, or build the app from source. |
| Another message, for example about missing permission or no internet connection | It comes from macOS or Windows. Check the connection and, on a Mac, whether your account may change the Applications folder. Otherwise install the downloaded file by hand. |

## Good to know

- **Menu bar:** Closing the window does not quit the app. Click the menu bar icon to open the window, right-click it for the
  menu with “Quit Pixel Display”. If the icon is missing, a menu bar manager may be hiding it. On Windows the icon is next to the
  clock, possibly behind the small arrow.
- **Countdowns** are sent again after midnight. One stored in a slot keeps updating even if you send something to other slots;
  with “Show only” it ends as soon as you send something else. The app has to be running. If the computer was asleep or the display
  was disconnected, it catches up later.
- **Rotation:** The display shows all filled slots one after another. It stops at a gap, so the app moves contents up when you
  delete one.
- **Slots:** The display cannot be read. The app remembers what it sent itself, so changes made on a phone do not appear.
- **Claude limits** need Claude Code and a one-time sign-in. The app runs `claude -p "/usage"` and never reads your credentials.

## Building from source

### Mac

You only need the Xcode Command Line Tools (`xcode-select --install`), not Xcode:

```bash
bash build.sh
```

This creates `build/Pixel Display.app`. Two more scripts:

- `bash test.sh` runs the tests, no display required
- `bash make-dmg.sh` builds the app and the installer DMG for the processor type of your Mac

### Windows

The Windows app is written in C# with Avalonia. You need the [.NET SDK 10](https://dotnet.microsoft.com/download) and Python 3;
it can be built on a Mac too:

```bash
bash windows/build.sh
```

This creates the EXE in `build`. On a Mac, `bash windows/test.sh` checks that both apps produce the same pictures and commands.

### Folders

| Folder | Contents |
|---|---|
| `Sources/PixelCore` | Protocol, PNG, GIF and text encoding, presets |
| `Sources/PixelDisplay` | Bluetooth and user interface |
| `Sources/SelfTest` | Tests |
| `Resources` | Translations for both apps |
| `installer` | Instructions and window layout of the DMG |
| `windows` | Windows app: `Core` corresponds to `PixelCore`, `App` holds Bluetooth and user interface |

## Feedback

[Suggestions are welcome :-)](../../issues/new/choose) In English or German, whether it is an idea, a wish or a bug.

Translations, new presets and reports about other display sizes help too, see [CONTRIBUTING.md](CONTRIBUTING.md).

## License and credits

[MIT](LICENSE). The Bluetooth protocol is based on [pypixelcolor](https://github.com/lucagoc/pypixelcolor) (MIT, © 2025 Lucas Balmès),
most of the pixel font comes from [Adafruit GFX](https://github.com/adafruit/Adafruit-GFX-Library) (BSD, © 2012 Adafruit Industries).
The full texts are in [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt),
those of the Windows app in [windows/THIRD_PARTY_LICENSES.txt](windows/THIRD_PARTY_LICENSES.txt).

This is an independent project. It is not affiliated with the maker of the displays or of “iPixel Color”, nor with Anthropic.
