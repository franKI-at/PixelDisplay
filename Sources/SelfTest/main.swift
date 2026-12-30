import AppKit
import ImageIO

var failed = 0
func check(_ name: String, _ ok: Bool) { print(ok ? "ok    " : "FEHLER", name); if !ok { failed += 1 } }
func bytes(_ c: Command) -> [UInt8] { c.windows.flatMap { [UInt8]($0) } }
func decode(_ d: Data) -> [CGImage] {
    let s = CGImageSourceCreateWithData(d as CFData, nil)!
    return (0..<CGImageSourceGetCount(s)).compactMap { CGImageSourceCreateImageAtIndex(s, $0, nil) }
}
func maxError(_ a: PixelBuffer, _ b: PixelBuffer) -> Int {
    zip(a.pixels, b.pixels).map { max(abs(Int($0.r) - Int($1.r)), abs(Int($0.g) - Int($1.g)), abs(Int($0.b) - Int($1.b))) }.max()!
}
func reread(_ img: CGImage) -> PixelBuffer { PixelBuffer(img, size: .init(img.width, img.height), mode: .stretch, smooth: false) }

// Mitschnitte von echter Hardware (aus den pypixelcolor-Tests)
check("Geräteinfo 64x16", Reply.parse(Data([0x0b, 0, 1, 0x80, 0x83, 0, 0, 0, 0, 1, 0])) == .info(type: 131, size: .init(64, 16)))
check("Firmware", Reply.parse(Data([8, 0, 5, 0x80, 0x0e, 2, 7, 4])) == .firmware(mcu: "14.02", radio: "7.04"))
check("ACK", Reply.parse(Data([5, 0, 2, 0, 1])) == .ack(final: false) && Reply.parse(Data([5, 0, 2, 0, 3])) == .ack(final: true))
check("Pixel", bytes(.pixel(x: 1, y: 2, RGB(255, 0, 0))) == [10, 0, 5, 1, 0, 255, 0, 0, 1, 2])
let date = Calendar.current.date(from: DateComponents(year: 2026, month: 12, day: 23, hour: 9, minute: 8, second: 7))!
check("Uhr (Mittwoch = 3)", bytes(.clock(style: 1, showDate: true, h24: true, date: date)) == [11, 0, 6, 1, 1, 1, 1, 26, 12, 23, 3])
check("Zeit", bytes(.deviceInfo(date)) == [8, 0, 1, 0x80, 9, 8, 7, 0])
check("CRC32", crc32(Array("123456789".utf8)) == 0xCBF43926)

let big = Data((0..<30000).map { UInt8($0 % 251) })
let up = Command.gif(big, slot: 4)
check("Upload-Fenster", up.windows.count == 3 && up.windows.allSatisfy { Int($0[0]) | Int($0[1]) << 8 == $0.count })
check("Upload-Kopf", [UInt8](up.windows[1].prefix(15)) == le(12288 + 15, 2) + [3, 0, 2] + le(30000, 4) + le(crc32([UInt8](big)), 4) + [2, 4])
check("Umzug auf anderen Platz", Command(content: up.windows, slot: 2)?.windows == Command.gif(big, slot: 2).windows && Command(content: [], slot: 2) == nil)
func gaps(_ s: String) -> String {   // x = belegt, - = leer, ? = unbekannt
    var o = s.map { $0 == "?" ? nil : $0 == "x" }
    while let m = SlotGaps.nextMove(o) { o[m.to - 1] = true; o[m.from - 1] = false }
    return String(o.map { $0 == nil ? "?" : $0! ? "x" : "-" })
}
check("Aufrücken", gaps("x-x-??????") == "xx--??????" && gaps("--x-x---xx") == "xxxx------" && gaps("xxx-------") == "xxx-------")
check("Aufrücken lässt Unbekanntes stehen", gaps("x-?x") == "x-?x" && gaps("-x?-x") == "x-?-x" && gaps("???") == "???")
check("Upload-Nutzdaten", up.windows.reduce(Data()) { $0 + $1.dropFirst(15) } == big)

var photo = PixelBuffer(64, 64)
for y in 0..<64 { for x in 0..<64 { photo[x, y] = RGB(UInt8(x * 4), UInt8(y * 4), UInt8((x * y) & 255)) } }
var noise = PixelBuffer(64, 64); var seed: UInt32 = 7
for i in noise.pixels.indices { seed = seed &* 1664525 &+ 1013904223; noise.pixels[i] = RGB(UInt8(seed >> 27) << 5, UInt8(seed >> 27) & 0x18, 0) }
check("PNG verlustfrei", maxError(reread(decode(photo.png)[0]), photo) == 0)
let anim = decode(GIF.encode([Frame(noise, delay: 0.1), Frame(photo, delay: 0.2), Frame(PixelBuffer(64, 64, fill: .white), delay: 0.1)]))
check("GIF Bildanzahl", anim.count == 3)
check("GIF exakt bis 256 Farben", maxError(reread(anim[0]), noise) == 0)
check("GIF Foto (Abweichung \(maxError(reread(anim[1]), photo)))", maxError(reread(anim[1]), photo) < 48)
check("GIF einfarbig", maxError(reread(anim[2]), PixelBuffer(64, 64, fill: .white)) == 0)
var lzwOK = true   // Codebreiten-Grenzen des LZW über viele Bildgrößen
for w in stride(from: 1, to: 460, by: 7) {
    var p = PixelBuffer(w, 32)
    for i in p.pixels.indices { seed = seed &* 1664525 &+ 1013904223; p.pixels[i] = RGB(UInt8(seed >> 24), 0, 0) }
    let d = decode(GIF.encode([Frame(p, delay: 0.1)]))
    if d.count != 1 || maxError(reread(d[0]), p) != 0 { lzwOK = false }
}
check("GIF alle Breiten", lzwOK)

for h in [16, 24, 32, 64] {
    let t = RenderedText("Grüße 👋🏽!", style: TextStyle(), height: h, color: RGB(255, 0, 0), background: nil)
    let glyph = t.items.filter { $0[0] < 8 }, emoji = t.items.filter { $0[0] >= 8 }
    let chunk = h <= 20 ? 8 : 16
    check("Text \(h)px Blockgröße", glyph.allSatisfy { $0.count == 4 + h * chunk / 8 } && !glyph.isEmpty)
    // Bits zurücklesen und mit dem Vorschaustreifen vergleichen
    let g = [UInt8](glyph[0]); var same = true
    for y in 0..<h { for x in 0..<chunk {
        let on = g[4 + y * chunk / 8 + x / 8] >> UInt8(x % 8) & 1 == 1
        if on != (t.strip[x, y] == RGB(255, 0, 0)) { same = false }
    } }
    check("Text \(h)px Bitreihenfolge", same)
    let j = Data([UInt8](emoji[0]).dropFirst(4))
    check("Emoji \(h)px als JPEG", emoji.count == 1 && decode(j).first?.width == h && [UInt8](j)[2...3] == [0xFF, 0xDB])
}
let t = RenderedText("Hi", style: TextStyle(), height: 16, color: .white, background: nil)
let tb = bytes(.text(t, animation: 1, speed: 80, rainbow: 0, color: .white, background: RGB(1, 2, 3)))
check("Textkopf", Array(tb[2..<5]) == [0, 1, 0] && Array(tb[15..<29]) == [UInt8(t.items.count), 0, 1, 1, 1, 80, 0, 255, 255, 255, 1, 1, 2, 3])
let sc = TextGraphic.scroll(t.strip, size: .init(64, 16), background: .black, speed: 80, toRight: false)
check("Laufschrift-GIF (\(sc.count) Bilder, \(GIF.encode(sc).count / 1024) KB)", sc.count > 50 && sc[0].image == PixelBuffer(64, 16))

let rep = "You are currently using your subscription\n\nCurrent session: 18% used · resets 11:50pm (Europe/Vienna)\nCurrent week (all models): 16.4% used · resets Dec 29, 6am\nCurrent week (Sonnet only): 3% used"
let u = ClaudeUsage(report: rep)
check("Claude-Limits", u?.session == 18 && u?.week == 16.4 && u?.sessionReset == "11:50pm (Europe/Vienna)")
check("Claude-Limits mehrzeilig", ClaudeUsage(report: "Current session\n█▌ 7% used\nResets 3pm\n\nCurrent week (all models)\n██ 40% used")?.week == 40)
check("Claude-Limits: fehlender Wert rutscht nicht weiter", ClaudeUsage(report: "Current session\nCurrent week: 9% used").map { $0.session == nil && $0.week == 9 } == true)
check("Claude-Limits: Rücksetzzeit endet am Zeilenende", ClaudeUsage(report: "Current week (all models): 17% used · resets Dec 29 at 7am (Europe/Vienna)\n\nWhat's contributing to your usage?")?.weekReset == "Dec 29 at 7am (Europe/Vienna)")
check("Claude-Limits: abgemeldet", ClaudeUsage(report: "Estimated cost: $0.0000\nUsage: 0 input") == nil)
for size in DisplaySize.all { for p in Preset.groups.flatMap(\.presets) {
    let f = p.frames(size)
    if f.isEmpty || f.contains(where: { $0.image.width != size.width || $0.image.height != size.height }) { check("\(p.id) auf \(size.label)", false) }
} ; _ = u!.image(size: size) }
check("Presets und Limits auf allen Displaygrößen", true)
for p in Preset.groups.flatMap(\.presets) {
    let f = p.frames(DisplaySize(64, 16)), back = SourceMedia(data: GIF.encode(f))?.frames ?? []
    check("Speicherplatz-Vorschau: \(p.id) unverändert", back.count == f.count && zip(back, f).allSatisfy {
        PixelBuffer($0.image, size: DisplaySize(64, 16), mode: .stretch, smooth: false) == $1.image && abs($0.delay - $1.delay) < 0.011
    })
}
let presets = Preset.groups.flatMap(\.presets)
check("\(presets.count) Presets mit eindeutigen Namen", Set(presets.map(\.id)).count == presets.count)
let large = presets.filter { GIF.encode($0.frames(DisplaySize(64, 16))).count > 12 * 1024 }.map(\.id)
check("Presets passen in ein Datenfenster \(large)", large.isEmpty)
func day(_ m: Int, _ d: Int) -> [String] {
    let date = Calendar.current.date(from: DateComponents(year: 2026, month: m, day: d, hour: 12))!
    return Preset.groups.filter { $0.isInSeason(date) }.map(\.id)
}
check("Saison-Kategorien", day(12, 26) == ["Weihnachten"] && day(12, 27) == ["Silvester & Neujahr"] && day(1, 1) == ["Silvester & Neujahr"] && day(2, 20) == ["Fasching"])
func noon(_ y: Int, _ m: Int, _ d: Int) -> Date { Calendar.current.date(from: DateComponents(year: y, month: m, day: d, hour: 12))! }
let ny = [noon(2026, 12, 30), noon(2026, 12, 31), noon(2027, 1, 1), noon(2027, 1, 2)].map { Preset.newYearCountdown(DisplaySize(64, 16), today: $0)[0].image }
check("Neujahrs-Countdown wechselt täglich", Set(ny.map(\.pixels)).count == 4)
for k in [16, 24, 32, 64] { check("Pixelschrift \(k)px", RenderedText("Größe", style: TextStyle(), height: k, color: .white, background: nil).strip.pixels.contains(.white)) }

// Eigene Countdowns
var own = CustomCountdown(date: noon(1980, 3, 5)); own.name = "Mama"
check("Eigener Countdown jährlich", own.days(from: noon(2026, 12, 30)) == 65 && own.days(from: noon(2027, 3, 5)) == 0 && own.days(from: noon(2027, 3, 6)) == 365)
var trip = own; trip.yearly = false; trip.date = noon(2027, 7, 10)
check("Eigener Countdown einmalig", trip.days(from: noon(2027, 7, 1)) == 9 && trip.days(from: noon(2027, 7, 11)) == -1 && trip.days(from: noon(2027, 3, 1)) == 131)
var leap = own; leap.date = noon(2024, 2, 29)
check("Eigener Countdown am 29. Februar", leap.days(from: noon(2027, 2, 28)) == 1 && leap.days(from: noon(2028, 2, 28)) == 1)
check("Eigener Countdown gespeichert", try! JSONDecoder().decode(CustomCountdown.self, from: JSONEncoder().encode(trip)) == trip)
var longest = 0
for icon in CustomCountdown.Icon.allCases { for name in ["Mama", "Hochzeit Anna & Maximilian 1.", "", "🎂 Ö"] { for size in DisplaySize.all { for d in [noon(2027, 3, 5), noon(2027, 3, 4), noon(2026, 12, 30)] {
    var c = own; c.icon = icon; c.name = name
    let f = c.frames(size, today: d); if size == DisplaySize(64, 16) { longest = max(longest, GIF.encode(f).count) }
} } } }
check("Eigene Countdowns auf allen Größen, höchstens \(longest) Bytes", longest < 24 * 1024)

// Übersetzungen: Jeder Text im Code braucht in jeder Sprache einen Eintrag mit denselben Platzhaltern.
func matches(_ pattern: String, _ s: String) -> [String] {
    try! NSRegularExpression(pattern: pattern, options: .anchorsMatchLines).matches(in: s, range: NSRange(s.startIndex..., in: s)).map { String(s[Range($0.range(at: 1), in: s)!]) }
}
func holes(_ s: String) -> [String] { matches(#"(\{\w+\}|\|)"#, s).sorted() }
let appDir = "Sources/PixelDisplay/", appCode = try! FileManager.default.contentsOfDirectory(atPath: appDir).filter { $0.hasSuffix(".swift") && !$0.hasPrefix(".") }
    .map { try! String(contentsOfFile: appDir + $0, encoding: .utf8) }.joined(separator: "\n")
let cases = matches(#"^    (case \w+ = "[A-Z].*)$"#, appCode).flatMap { matches(#""([^"]+)""#, $0) }
var uiKeys = Set(matches(#"\btr\("([^"]+)""#, appCode) + matches(#"\.off\("([^"]+)""#, appCode) + matches(#"link\.send\("([^"]+)""#, appCode) + matches(#"note\("([^"]+)""#, appCode) + matches(#"note\("[^"]+", "([^"]+)""#, appCode))
uiKeys.formUnion(cases + ["Eigene Countdowns", "Animation", "Bild", PixelFont.large, PixelFont.small] + presets.map(\.id) + Preset.groups.map(\.id))
let coreCode = ["Presets", "PresetMotifs", "CustomCountdown"].map { try! String(contentsOfFile: "Sources/PixelCore/\($0).swift", encoding: .utf8) }.joined(separator: "\n")
let sayLines = coreCode.components(separatedBy: "\n").filter { $0.contains("say(\"") || $0.contains("say(days") || $0.contains("lines(&b, ") }
let displayKeys = Set(sayLines.flatMap { matches(#""([^" ][^"]+[^" ])""#, $0) }.filter { !$0.contains("?") })
let languages = try! FileManager.default.contentsOfDirectory(atPath: "Resources").filter { $0.hasSuffix(".lproj") && !$0.hasPrefix(".") && $0 != "de.lproj" }
check("Übersetzungen: \(uiKeys.count) Texte, \(displayKeys.count) Display-Texte, \(cases.count) Menüpunkte", uiKeys.count > 200 && displayKeys.count == 26 && cases.count == 12)
let german = presets.map { $0.frames(DisplaySize(64, 16)) }
for l in languages {
    for (file, keys) in [("Localizable", uiKeys), ("Display", displayKeys)] {
        let table = Localization.table(URL(fileURLWithPath: "Resources/\(l)/\(file).strings"))
        let missing = keys.subtracting(table.keys).sorted(), unused = Set(table.keys).subtracting(keys).sorted()
        check("\(l) \(file) vollständig \(missing)", missing.isEmpty)
        check("\(l) \(file) ohne überflüssige Einträge \(unused)", unused.isEmpty)
        let wrong = table.filter { holes($0.key) != holes($0.value) }.map(\.key)
        check("\(l) \(file) mit richtigen Platzhaltern \(wrong)", wrong.isEmpty)
        if file == "Display" {
            Localization.display = table
            // Von „in {n} Tagen|{n} Tage“ muss nur die kurze Fassung passen, sie ersetzt die lange.
            let shortOnly = table.map { $0.key.contains(" {n} Tagen|") ? String($0.value.split(separator: "|").last!) : $0.value }
            let wide = shortOnly.flatMap { $0.replacingOccurrences(of: "{n}", with: "358").replacingOccurrences(of: "{y}", with: "2028").components(separatedBy: "|") }.filter { PixelFont.width($0) > 64 }
            check("\(l) Display-Texte passen auf 64 Pixel \(wide)", wide.isEmpty)
            let big = presets.filter { GIF.encode($0.frames(DisplaySize(64, 16))).count > 12 * 1024 }.map(\.id)
            check("\(l) Presets passen in ein Datenfenster \(big)", big.isEmpty)
            let changed = zip(presets, german).filter { $0.frames(DisplaySize(64, 16)).map(\.image) != $1.map(\.image) }.count
            check("\(l) \(changed) Presets mit übersetztem Text", (16...17).contains(changed))
            Localization.display = [:]
        }
    }
}
check("Akzente der Pixelschrift", "áàâãéèêëíìîïóòôõúùûñç¡¿".allSatisfy(PixelFont.hasOwnGlyph))
check("Sprachwahl", Localization.match(["de-AT", "en-US"], available: ["de", "en"]) == "de" && Localization.match(["fr-FR", "de"], available: ["de", "en"]) == "de"
    && Localization.match(["ja-JP"], available: ["de", "en"]) == "en" && Localization.match([], available: ["de", "en"]) == "en")

// Updates
import CryptoKit
func answer(_ tag: String, _ names: [String], pre: Bool = false) -> Data {
    let assets = names.map { "{\"name\":\"\($0)\",\"browser_download_url\":\"https://example.com/\($0)\"}" }.joined(separator: ",")
    return Data("{\"tag_name\":\"\(tag)\",\"html_url\":\"https://example.com\",\"draft\":false,\"prerelease\":\(pre),\"assets\":[\(assets)]}".utf8)
}
check("Update erkannt", Release(json: answer("v0.807", ["x.zip", "P.dmg", "P.dmg.sig"])).map { $0.version == "0.807" && $0.image.lastPathComponent == "P.dmg" && $0.signature.lastPathComponent == "P.dmg.sig" } == true)
check("Kein Update ohne Unterschrift, als Vorabversion oder mit unlesbarer Version", Release(json: answer("v0.807", ["P.dmg"])) == nil && Release(json: answer("v0.807", ["P.dmg", "P.dmg.sig"], pre: true)) == nil
    && Release(json: answer("neu", ["P.dmg", "P.dmg.sig"])) == nil && Release(json: Data("Unsinn".utf8)) == nil)
check("Versionen vergleichen", Release.isNewer("0.807", than: "0.806") && Release.isNewer("1.0", than: "0.999") && Release.isNewer("1.0.1", than: "1.0")
    && !Release.isNewer("0.806", than: "0.806") && !Release.isNewer("1.0", than: "1.0.0") && !Release.isNewer("0.805", than: "0.806") && !Release.isNewer("x", than: "0.806"))
let testKey = Curve25519.Signing.PrivateKey(), testPublic = testKey.publicKey.rawRepresentation.base64EncodedString(), payload = Data("Update".utf8)
let mark = Data((try! testKey.signature(for: payload).base64EncodedString() + "\n").utf8)
check("Unterschrift", Release.isGenuine(payload, signature: mark, key: testPublic) && !Release.isGenuine(payload + [0], signature: mark, key: testPublic)
    && !Release.isGenuine(payload, signature: mark) && !Release.isGenuine(payload, signature: Data(), key: testPublic))

// Sichtprobe in der Konsole
for y in 0..<16 { print((0..<t.strip.width).map { t.strip[$0, y] == .black ? "·" : "█" }.joined()) }
print(failed == 0 ? "Alle Tests bestanden" : "\(failed) Tests fehlgeschlagen")
exit(failed == 0 ? 0 : 1)
