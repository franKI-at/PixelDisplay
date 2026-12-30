# Pixel Display

[English](README.md) · **Deutsch**

Mac-App für Bluetooth-LED-Displays, die sonst mit der Handy-App „iPixel Color“ gesteuert werden.
Ohne Konto, ohne Cloud, ohne Tracking: Die App spricht direkt mit deinem Display.

![Das Display zeigt im Wechsel einen Countdown, Pinguine, Halloween und die Claude-Limits](docs/display.gif)

## Funktionen

- **Text** mit Emoji, Farben und Laufschrift, in einer Pixelschrift für 16 Zeilen
- **Bilder und GIFs** per Drag-and-drop
- **Zeichnen**, auf Wunsch live auf dem Display
- **53 Presets** für Jahreszeiten, Feiern und Alltag, in aufklappbaren Kategorien
- **Eigene Countdowns** für Geburtstage, Urlaub und mehr, täglich aktualisiert
- **Uhr, Stoppuhr und Spielstand**, Helligkeit und Ausrichtung
- **Speicherplätze 1 bis 10** mit Vorschau des Gespeicherten
- **Claude-Limits**: zeigt deinen Verbrauch für 5 Stunden und Woche, im Wechsel mit den anderen Plätzen (optional)
- Läuft in der Menüleiste weiter und startet auf Wunsch bei der Anmeldung
- **Sechs Sprachen**: Deutsch, Englisch, Spanisch, Französisch, Italienisch und Portugiesisch, nach macOS oder von Hand gewählt

Einige der mitgelieferten Presets:

![Animierte Beispiele der mitgelieferten Presets](docs/de/presets.gif)

| Presets | Text |
|---|---|
| ![Seite Presets mit eigenen Countdowns](docs/de/app-presets.png) | ![Seite Text mit Vorschau](docs/de/app-text.gif) |

## Voraussetzungen

- macOS 14 oder neuer. Gebaut und benutzt bisher nur auf einem Mac mit Apple-Chip und macOS 27.
- Ein kompatibles Display. **Am Gerät erprobt ist nur 64 × 16 (Gerätetyp 131).** Andere Größen sind im Code vorgesehen, aber
  ungetestet. Wenn du eine ausprobierst, [berichte bitte, wie es lief](../../issues/new/choose).
- Nicht unterstützt: Displays mit Passwort und der Musik-Rhythmus-Modus.

## Installation

1. Lade die DMG-Datei von der [Release-Seite](../../releases) und öffne sie.
2. Doppelklicke auf **Pixel Display** und wähle **Installieren**. Das ersetzt auch eine ältere Fassung.
3. Erlaube den Zugriff auf Bluetooth und klicke oben rechts auf **Display verbinden**.

Das Display lässt nur eine Verbindung zu. Schließe deshalb vorher die App auf dem Handy.

### macOS meldet, dass die App nicht überprüft werden kann

Die App ist nicht von Apple notarisiert, denn dafür braucht man einen bezahlten Entwicklerzugang. Öffne sie nur, wenn du der
Quelle vertraust, oder baue sie selbst:

1. Schließe die Meldung mit **Fertig**.
2. Öffne **Systemeinstellungen › Datenschutz & Sicherheit**.
3. Klicke unten bei „Pixel Display“ auf **Dennoch öffnen** und bestätige.

Das ist einmal je Version nötig. Nach einer Aktualisierung fragt macOS eventuell auch noch einmal nach Bluetooth.

## Gut zu wissen

- **Menüleiste:** Das Schließen des Fensters beendet die App nicht. Ein Klick auf das Symbol in der Menüleiste öffnet das Fenster,
  ein Rechtsklick das Menü mit „Pixel Display beenden“. Fehlt das Symbol, blendet es vielleicht ein Menüleisten-Manager aus.
- **Countdowns** sendet die App nach Mitternacht neu. Auf einem Speicherplatz läuft einer auch weiter, wenn du etwas auf andere
  Plätze sendest. Mit „Nur anzeigen“ endet er mit dem nächsten Inhalt. Die App muss dafür laufen. War der Mac im Ruhezustand
  oder das Display getrennt, holt sie es nach.
- **Wechsel:** Das Display zeigt alle belegten Plätze nacheinander. An einer Lücke bricht es ab, deshalb rücken nach dem Löschen
  die folgenden Inhalte auf.
- **Speicherplätze:** Das Display lässt sich nicht auslesen. Die App merkt sich, was sie selbst gesendet hat, Änderungen vom
  Handy fehlen also.
- **Claude-Limits** brauchen Claude Code und eine einmalige Anmeldung. Die App ruft `claude -p "/usage"` auf und liest nie deine
  Zugangsdaten.

## Selbst bauen

Es genügen die Xcode Command Line Tools (`xcode-select --install`), Xcode ist nicht nötig:

```bash
bash build.sh
```

Das erzeugt `build/Pixel Display.app`. Dazu gibt es zwei weitere Skripte:

- `bash test.sh` führt die Tests aus, ganz ohne Display
- `bash make-dmg.sh` baut die App und die Installationsdatei für den Prozessortyp deines Macs

| Ordner | Inhalt |
|---|---|
| `Sources/PixelCore` | Protokoll, PNG-, GIF- und Textkodierung, Presets |
| `Sources/PixelDisplay` | Bluetooth und Oberfläche |
| `Sources/SelfTest` | Tests |
| `Resources` | Übersetzungen |
| `installer` | Anleitung und Fensteraufbau der DMG-Datei |

## Feedback

[Anregungen sind willkommen :-)](../../issues/new/choose) Auf Deutsch oder Englisch, egal ob Idee, Wunsch oder Fehler.

Auch Übersetzungen, neue Presets und Berichte über andere Displaygrößen helfen weiter, siehe [CONTRIBUTING.md](CONTRIBUTING.md) (englisch).

## Lizenz und Quellen

[MIT](LICENSE). Das Bluetooth-Protokoll beruht auf [pypixelcolor](https://github.com/lucagoc/pypixelcolor) (MIT, © 2025 Lucas Balmès),
die Pixelschrift stammt großteils aus [Adafruit GFX](https://github.com/adafruit/Adafruit-GFX-Library) (BSD, © 2012 Adafruit Industries).
Die vollständigen Texte stehen in [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt).

Unabhängiges Projekt, weder mit dem Hersteller der Displays oder von „iPixel Color“ noch mit Anthropic verbunden.
