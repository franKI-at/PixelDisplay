# Contributing

Issues and pull requests are welcome in English or German. Code comments are in German, and the German interface texts
double as translation keys, so please do not change them just to translate them.

Before opening a pull request, run:

```bash
bash test.sh
```

No display is needed for the tests. If you could try your change on a real display, mention its size.

## Reporting a display

Only 64 × 16 has been tested on real hardware. Reports about other sizes help a lot, also when everything works. In the app,
**Settings › Device** shows the detected size, the device type and the firmware.

## Correcting a translation

The Spanish, French, Italian and Portuguese texts have not been checked by native speakers yet. Corrections are very welcome: edit the
right-hand side in `Resources/<language>.lproj`, or simply open an issue.

## Adding a language

1. Copy `Resources/en.lproj` to a folder named after the language code, for example `Resources/nl.lproj`.
2. Translate the right-hand side of each entry. Keep placeholders such as `{0}` and the `|` that separates two lines.
3. Keep the texts in `Display.strings` short: a character takes about 6 of the 64 pixels.
4. Run `bash test.sh`. It reports missing entries, wrong placeholders and texts wider than the display.

The app finds the new language by itself.

## Adding a preset

1. Write a drawing function in `Sources/PixelCore/PresetMotifs.swift`. It returns the frames of a loop, designed for 64 × 16.
2. Add it to the list of its category in the same file.
3. Add its name to `Localizable.strings`, and any text it draws to `Display.strings`, in every language folder.
4. Run `bash test.sh`. A preset has to stay below 12 KB so that it transfers in one block.
