// Schreibt Prüfsummen aus dem Swift-Code der Mac-App. Der C#-Code muss dieselben liefern (siehe Program.cs).
// golden            Prüfsummen ausgeben
// golden check DIR  Bilder prüfen, die der C#-Code geschrieben hat
import AppKit

func fnv(_ bytes: [UInt8]) -> String {
    var h: UInt64 = 0xcbf29ce484222325
    for b in bytes { h = (h ^ UInt64(b)) &* 0x100000001b3 }
    return String(format: "%016llx", h)
}
func hash(_ b: PixelBuffer) -> String { hash([Frame(b, delay: 1)]) }
func hash(_ f: [Frame]) -> String {
    fnv(f.flatMap { f in le(UInt32(f.image.width), 2) + le(UInt32(f.image.height), 2) + le(UInt32((f.delay * 1000).rounded()), 2) + f.image.pixels.flatMap { [$0.r, $0.g, $0.b] } })
}
func hash(_ c: Command) -> String { fnv(c.windows.flatMap { [UInt8]($0) }) + " \(c.windows.count) \(c.ack)" }
func day(_ y: Int, _ m: Int, _ d: Int, _ h: Int = 9, _ min: Int = 5, _ s: Int = 7) -> Date {
    Calendar.current.date(from: DateComponents(year: y, month: m, day: d, hour: h, minute: min, second: s))!
}

if CommandLine.arguments.count == 3 {
    let dir = CommandLine.arguments[2]
    var bad = 0
    for line in try String(contentsOfFile: dir + "/list.txt", encoding: .utf8).split(separator: "\n") {
        let p = line.split(separator: " ").map(String.init)
        let media = SourceMedia(data: try Data(contentsOf: URL(fileURLWithPath: dir + "/" + p[0])))
        let f = media?.frames.map { Frame(PixelBuffer($0.image, size: DisplaySize($0.image.width, $0.image.height), mode: .stretch, smooth: false), delay: $0.delay) } ?? []
        let ok = p[0].hasSuffix("jpg") ? f.count == 1 && f[0].image.width == 16 : hash(f) == p[1]
        if !ok { print("FALSCH", p[0]); bad += 1 }
    }
    print(bad == 0 ? "ok Bilder aus C# sind für macOS lesbar und gleich" : "\(bad) Bilder falsch")
    exit(bad == 0 ? 0 : 1)
}

let sizes = [DisplaySize(64, 16), DisplaySize(32, 16), DisplaySize(32, 32), DisplaySize(64, 20), DisplaySize(144, 16), DisplaySize(128, 32), DisplaySize(320, 32)]
let days = [day(2026, 12, 30), day(2026, 12, 31), day(2027, 1, 1), day(2027, 2, 28), day(2028, 2, 29), day(2026, 12, 23), day(2026, 12, 24), day(2026, 12, 25), day(2026, 12, 27)]
for lang in ["de", "en", "es", "fr", "it", "pt"] {
    Localization.display = Localization.table(URL(fileURLWithPath: "../Resources/\(lang).lproj/Display.strings"))
    for s in lang == "de" ? sizes : [sizes[0]] {
        for p in Preset.groups.flatMap(\.presets) where !p.daily && p.id != "Guten Rutsch" { print("motiv", lang, s.label, p.id, hash(p.frames(s))) }
        for d in days {
            let c = Calendar.current.dateComponents([.year, .month, .day], from: d), n = "\(c.year!)-\(c.month!)-\(c.day!)"
            print("tag", lang, s.label, n, hash(Preset.newYear(s, today: d)), hash(Preset.newYearCountdown(s, today: d)), hash(Preset.countdown(s, today: d)))
            for (i, icon) in CustomCountdown.Icon.allCases.enumerated() {
                var e = CustomCountdown(date: i % 2 == 0 ? day(2024, 2, 29) : day(2026, 12, 31))
                e.name = i % 3 == 0 ? "Åsa & Zoë – Ünal" : "Oma"; e.icon = icon; e.yearly = i != 3
                print("eigen", lang, s.label, n, i, e.days(from: d), hash(e.frames(s, today: d)))
            }
        }
    }
}
Localization.display = [:]
let text = "Hallo Welt! ÄÖÜäöüß éèêëáàâãíìîïóòôõúùûñçÉÑ¡¿ „Zitat“ ‚x‘ – … · œŒæÆªº €5 20° ÅåØøŁłŠšČčŽžŐőİıŸÿ 漢 {|}~^_`\\@#$%&*()[]<>"
for h in [16, 20, 24, 32, 64] {
    for font in [PixelFont.large, PixelFont.small] {
        for (i, y) in [0, -3, 4].enumerated() {
            var st = TextStyle(); st.fontName = font; st.yOffset = y
            let r = RenderedText(text, style: st, height: h, color: RGB(255, 90, 31), background: i == 1 ? RGB(1, 2, 3) : nil)
            print("text", h, font == PixelFont.large ? "gross" : "klein", y, r.items.count, hash(r.strip), hash(Command.text(r, animation: i, speed: 80, rainbow: i, color: RGB(255, 90, 31), background: i == 1 ? RGB(1, 2, 3) : nil, slot: i)))
            print("lauf", h, i, hash(TextGraphic.scroll(r.strip, size: DisplaySize(64, h), background: .black, speed: 40, toRight: i == 1)))
        }
    }
}
let c: [Command] = [.deviceInfo(day(2026, 12, 30, 23, 59, 58)), .firmwareInfo, .power(true), .power(false), .brightness(61), .brightness(300), .orientation(2), .clearAll, .showSlot(7), .deleteSlot(10),
                    .stopwatch(1), .scores(12, 140), .drawMode(true), .pixel(x: 63, y: 15, RGB(9, 8, 7)), .clock(style: 3, showDate: true, h24: false, date: day(2026, 12, 27)), .clock(style: 8, showDate: false, h24: true, date: day(2027, 1, 4)),
                    .png(Data((0..<30000).map { UInt8($0 * 7 & 255) }), slot: 3), .gif(Data((0..<12288).map { UInt8($0 * 3 & 255) }), slot: 11), Command(content: Command.gif(Data(count: 20000), slot: 1).windows, slot: 9)!]
for (i, x) in c.enumerated() { print("befehl", i, hash(x)) }
let reports = ["Current session: 18% used · resets 11:50pm\nCurrent week (all models): 61.5% used · resets Jan 2\nCurrent week (Opus): 99% used", "Current session\n  7% used\nResets 3pm\nCurrent week\n 90 % used", "Current session: 0% used", "nichts"]
for (i, r) in reports.enumerated() {
    let u = ClaudeUsage(report: r)
    print("limits", i, u?.session ?? -1, u?.week ?? -1, u?.sessionReset ?? "-", u?.weekReset ?? "-", sizes.map { hash((u ?? .empty).image(size: $0)) }.joined(separator: " "))
}
for o in [[true, false, true], [false, true], [true, true], [true, nil, false, true], [false, false], [true, false, nil, true]] as [[Bool?]] {
    let m = SlotGaps.nextMove(o); print("luecke", m?.from ?? 0, m?.to ?? 0)
}
for (a, b) in [("0.807", "0.806"), ("0.810", "0.807"), ("1.0", "0.999"), ("0.807", "0.807"), ("0.807", "0.807.0"), ("x", "0.1"), ("0.9", "0.10")] { print("neuer", a, b, Release.isNewer(a, than: b)) }
