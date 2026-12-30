# Pixel Display

[English](README.md) · **Deutsch**

App für macOS und Windows, die Bluetooth-LED-Displays steuert. Sonst braucht man dafür die Handy-App „iPixel Color“.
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
- **Updates** sucht, lädt und installiert die App selbst, sobald du zustimmst
- Läuft in der Menüleiste weiter (Windows: neben der Uhr) und startet auf Wunsch bei der Anmeldung
- **Sechs Sprachen**: Deutsch, Englisch, Spanisch, Französisch, Italienisch und Portugiesisch, wie im System oder von Hand gewählt

Einige der mitgelieferten Presets:

![Animierte Beispiele der mitgelieferten Presets](docs/de/presets.gif)

| Presets | Text |
|---|---|
| ![Seite Presets mit eigenen Countdowns](docs/de/app-presets.png) | ![Seite Text mit Vorschau](docs/de/app-text.gif) |

Die Windows-App, hier mit einem simulierten Display:

![Seite Presets in der Windows-App](docs/de/app-windows.png)

## Voraussetzungen

- **Mac:** macOS 14 oder neuer. Der Download ist für Macs mit Apple-Chip, benutzt wurde er bisher nur mit macOS 27.
- **Windows:** Windows 10 ab Version 2004 oder Windows 11, mit Intel- oder AMD-Prozessor (64 Bit) und Bluetooth LE.
- Ein kompatibles Display. **Am Gerät erprobt ist nur 64 × 16 (Gerätetyp 131).** Andere Größen sind im Code vorgesehen, aber
  ungetestet. Wenn du eine ausprobierst, [berichte bitte, wie es lief](../../issues/new/choose).
- Nicht unterstützt: Displays mit Passwort und der Musik-Rhythmus-Modus.

## Installation am Mac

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

## Installation unter Windows

1. Lade die EXE-Datei von der [Release-Seite](../../releases) und öffne sie.
2. Wähle **Installieren**. Die App wird nur für dein Benutzerkonto eingerichtet und braucht keine Administratorrechte. Mit
   **Nur hier öffnen** läuft sie ohne Installation.
3. Klicke oben rechts auf **Display verbinden**. In den Windows-Einstellungen musst du das Display nicht koppeln.

Eventuell meldet Windows: „Der Computer wurde durch Windows geschützt“, denn die App ist nicht mit einem bezahlten Zertifikat
signiert. Fahre nur fort, wenn du der Quelle vertraust: Klicke auf **Weitere Informationen** und dann auf **Trotzdem ausführen**.

Entfernen kannst du die App in Windows unter **Einstellungen › Apps › Installierte Apps**. Deine Einstellungen bleiben in
`%APPDATA%\Pixel Display`.

Unterschiede zur Mac-App:

- Emoji sehen aus wie unter Windows üblich, und HEIC-Fotos lassen sich nicht öffnen.
- **Die Claude-Limits sind unter Windows noch nicht getestet.** Wenn du sie ausprobierst, [berichte bitte](../../issues/new/choose).
- Klappt die Verbindung nicht, steht in `%APPDATA%\Pixel Display\Protokoll.txt`, was seit dem letzten Start passiert ist. Hänge die
  Datei am besten an deine Meldung an.

## Updates

Ab Version 0.807 fragt die App einmal am Tag bei GitHub nach einer neuen Version und zeigt sie im Fenster und in der Menüleiste oder neben der Uhr an.
Installiert wird erst nach einem Klick und nur, wenn die Datei die Unterschrift des Entwicklers trägt. Am Mac kommt die bisherige
Version in den Papierkorb. Unter **Einstellungen › Updates** kannst du die Suche abschalten oder selbst starten. Wer Version 0.806 oder älter hat,
installiert die neue einmal von Hand.

Klappt ein Update nicht, bleibt die installierte Version unverändert. Die vollständige Meldung steht unter **Einstellungen › Updates**:

| Meldung | Bedeutung und Abhilfe |
|---|---|
| Das Update ist beschädigt oder stammt nicht vom Entwickler. | Der Download war unvollständig, oder die Datei passt nicht zu Unterschrift oder Version. Versuche es noch einmal. Bleibt es dabei, installiere die Datei nicht von Hand und [melde es](SECURITY.md). |
| GitHub antwortet mit Fehler … | GitHub ist nicht erreichbar oder begrenzt die Zahl der Anfragen, meist für höchstens eine Stunde. Versuche es später noch einmal. |
| Die Antwort von GitHub enthält kein Update, das die App selbst installieren kann. | Zum neuesten Release fehlt eine unterschriebene Datei. Lade es von der [Release-Seite](../../releases). |
| Version … läuft nicht auf diesem Mac. | Die neue Version braucht ein neueres macOS oder einen anderen Prozessor. Bleib bei der jetzigen Version oder baue die App selbst. |
| Andere Meldungen, etwa zu fehlenden Rechten oder fehlendem Internet | Sie kommen von macOS oder Windows. Prüfe die Verbindung und am Mac, ob dein Konto den Ordner „Programme“ ändern darf. Sonst installiere die heruntergeladene Datei von Hand. |

## Gut zu wissen

- **Menüleiste:** Das Schließen des Fensters beendet die App nicht. Ein Klick auf das Symbol in der Menüleiste öffnet das Fenster,
  ein Rechtsklick das Menü mit „Pixel Display beenden“. Fehlt das Symbol, blendet es vielleicht ein Menüleisten-Manager aus.
  Unter Windows sitzt es neben der Uhr, eventuell hinter dem kleinen Pfeil.
- **Countdowns** sendet die App nach Mitternacht neu. Auf einem Speicherplatz läuft einer auch weiter, wenn du etwas auf andere
  Plätze sendest. Mit „Nur anzeigen“ endet er mit dem nächsten Inhalt. Die App muss dafür laufen. War der Computer im Ruhezustand
  oder das Display getrennt, holt sie es nach.
- **Wechsel:** Das Display zeigt alle belegten Plätze nacheinander. An einer Lücke bricht es ab, deshalb rücken nach dem Löschen
  die folgenden Inhalte auf.
- **Speicherplätze:** Das Display lässt sich nicht auslesen. Die App merkt sich, was sie selbst gesendet hat, Änderungen vom
  Handy fehlen also.
- **Claude-Limits** brauchen Claude Code und eine einmalige Anmeldung. Die App ruft `claude -p "/usage"` auf und liest nie deine
  Zugangsdaten.

## Selbst bauen

### Mac

Es genügen die Xcode Command Line Tools (`xcode-select --install`), Xcode ist nicht nötig:

```bash
bash build.sh
```

Das erzeugt `build/Pixel Display.app`. Dazu gibt es zwei weitere Skripte:

- `bash test.sh` führt die Tests aus, ganz ohne Display
- `bash make-dmg.sh` baut die App und die Installationsdatei für den Prozessortyp deines Macs

### Windows

Die Windows-App ist in C# mit Avalonia geschrieben. Du brauchst das [.NET SDK 10](https://dotnet.microsoft.com/download) und Python 3,
bauen lässt sie sich auch auf einem Mac:

```bash
bash windows/build.sh
```

Das erzeugt die EXE im Ordner `build`. Auf einem Mac prüft `bash windows/test.sh`, ob beide Apps dieselben Bilder und Befehle erzeugen.

### Ordner

| Ordner | Inhalt |
|---|---|
| `Sources/PixelCore` | Protokoll, PNG-, GIF- und Textkodierung, Presets |
| `Sources/PixelDisplay` | Bluetooth und Oberfläche |
| `Sources/SelfTest` | Tests |
| `Resources` | Übersetzungen für beide Apps |
| `installer` | Anleitung und Fensteraufbau der DMG-Datei |
| `windows` | Windows-App: `Core` entspricht `PixelCore`, `App` enthält Bluetooth und Oberfläche |

## Feedback

[Anregungen sind willkommen :-)](../../issues/new/choose) Auf Deutsch oder Englisch, egal ob Idee, Wunsch oder Fehler.

Auch Übersetzungen, neue Presets und Berichte über andere Displaygrößen helfen weiter, siehe [CONTRIBUTING.md](CONTRIBUTING.md) (englisch).

## Lizenz und Quellen

[MIT](LICENSE). Das Bluetooth-Protokoll beruht auf [pypixelcolor](https://github.com/lucagoc/pypixelcolor) (MIT, © 2025 Lucas Balmès),
die Pixelschrift stammt großteils aus [Adafruit GFX](https://github.com/adafruit/Adafruit-GFX-Library) (BSD, © 2012 Adafruit Industries).
Die vollständigen Texte stehen in [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt),
die der Windows-App in [windows/THIRD_PARTY_LICENSES.txt](windows/THIRD_PARTY_LICENSES.txt).

Unabhängiges Projekt, weder mit dem Hersteller der Displays oder von „iPixel Color“ noch mit Anthropic verbunden.
