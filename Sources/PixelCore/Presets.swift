import Foundation

/// Eine Saison oder ein Anlass. Neue Gruppen in `Preset.groups` erscheinen von selbst auf der Seite „Presets“.
public struct PresetGroup: Identifiable {
    public let id: String
    public let icon: String
    /// Zeiträume als Monat * 100 + Tag, in denen die Kategorie von selbst aufgeklappt ist. Leer: für jeden Tag.
    public let season: [ClosedRange<Int>]
    public let presets: [Preset]

    public func isInSeason(_ date: Date = Date()) -> Bool {
        let c = Calendar.current.dateComponents([.month, .day], from: date)
        return season.contains { $0.contains(c.month! * 100 + c.day!) }
    }
}

/// Fertige Motive, entworfen für 64 × 16. Auf anderen Größen steht das Motiv mittig, Schnee und Sterne füllen den Rest.
public struct Preset: Identifiable {
    public let id: String
    public let frames: (DisplaySize) -> [Frame]
    /// Zeigt jeden Tag etwas anderes und wird darum nach Mitternacht neu gesendet.
    public var daily = false
    /// Selbst gewählter Name, sonst gilt die übersetzte Kennung.
    public var title: String?
    public var displayName: String { title ?? tr(id) }

    /// Im Jahreslauf, danach die Kategorien für jeden Tag.
    public static let groups = [
        PresetGroup(id: "Silvester & Neujahr", icon: "party.popper", season: [1227...1231, 101...106], presets: silvester),
        PresetGroup(id: "Winter", icon: "snowflake", season: [107...131], presets: winter),
        PresetGroup(id: "Valentinstag & Liebe", icon: "heart", season: [201...214], presets: valentine),
        PresetGroup(id: "Fasching", icon: "theatermasks", season: [201...228], presets: carnival),
        PresetGroup(id: "Ostern", icon: "hare", season: [301...430], presets: easter),
        PresetGroup(id: "Frühling & Sommer", icon: "sun.max", season: [501...831], presets: summer),
        PresetGroup(id: "Herbst & Halloween", icon: "leaf", season: [901...1124], presets: autumn),
        PresetGroup(id: "Weihnachten", icon: "gift", season: [1125...1226], presets: christmas),
        PresetGroup(id: "Geburtstag & Feiern", icon: "birthday.cake", season: [], presets: celebration),
        PresetGroup(id: "Alltag", icon: "cup.and.saucer", season: [], presets: everyday),
        PresetGroup(id: "Effekte", icon: "wand.and.stars", season: [], presets: effects),
    ]
    static let christmas: [Preset] = [
        Preset(id: "Christbaum", frames: tree),
        Preset(id: "Frohe Weihnachten", frames: greeting), Preset(id: "Schlitten", frames: sleigh),
        Preset(id: "Adventkerzen", frames: candles), Preset(id: "Lichterkette", frames: lights),
        Preset(id: "Countdown", frames: { countdown($0) }, daily: true),
    ]

    static let red = RGB(255, 30, 30), green = RGB(0, 150, 45), gold = RGB(255, 200, 40), blue = RGB(50, 120, 255)
    static let snow = RGB(170, 190, 220), night = RGB(0, 0, 0)

    /// Pseudozufall ohne Zustand, damit jede Animation exakt gleich aussieht und nahtlos wiederholt.
    static func rnd(_ a: Int, _ b: Int) -> Int {
        var v = UInt32(truncatingIfNeeded: a &* 374761393 &+ b &* 668265263)
        v = (v ^ (v >> 13)) &* 1274126177
        return Int((v ^ (v >> 16)) & 0x7FFFFFFF)
    }
    /// Schnee, der nach `2 * Höhe` Bildern wieder am Anfang steht.
    static func flakes(_ b: inout PixelBuffer, _ t: Int, count: Int, dim: Double = 1) {
        for i in 0..<count {
            let fast = i % 3 == 0
            let y = (rnd(i, 1) + (fast ? t : t / 2)) % b.height
            let sway = [0, 0, 1, 1][(t / 4 + i) % 4]
            b.set((rnd(i, 2) + sway) % b.width, y, snow.scaled((fast ? 1 : 0.5) * dim))
        }
    }
    static func loop(_ s: DisplaySize, _ n: Int, delay: Double = 0.1, _ draw: (inout PixelBuffer, Int) -> Void) -> [Frame] {
        (0..<n).map { t in var b = PixelBuffer(size: s); draw(&b, t); return Frame(b, delay: delay) }
    }
    static func ground(_ b: inout PixelBuffer) { for x in 0..<b.width { b.set(x, b.height - 1, snow) } }

    static func drawTree(_ b: inout PixelBuffer, cx: Int, base: Int, rows: [Int], t: Int, star: Bool, lamps: Bool = true) {
        let top = base - rows.count - 1
        for dy in 0..<2 { for dx in -1...1 where rows.count > 6 || dx == 0 { b.set(cx + dx, base - 1 + dy, RGB(120, 60, 20)) } }
        for (i, half) in rows.enumerated() {
            for dx in -half...half {
                let lamp = lamps && rnd(dx + 50, i) % 5 == 0 && half > 0
                let lit = (rnd(dx, i + 9) + t / 4) % 3 != 0
                b.set(cx + dx, top + i, lamp && lit ? [red, gold, blue, RGB(255, 80, 200)][rnd(i, dx + 7) % 4] : green.scaled(dx == half ? 0.65 : 1))
            }
        }
        if star { b.set(cx, top - 1, t / 4 % 2 == 0 ? .white : gold); b.set(cx - 1, top, gold); b.set(cx + 1, top, gold); b.set(cx, top, gold) }
    }
    static func gift(_ b: inout PixelBuffer, x: Int, base: Int, _ box: RGB, _ ribbon: RGB) {
        b.sprite(["r.r", "...", "..."], x: x + 1, y: base - 5, ["r": ribbon])
        b.sprite(["bbrbb", "rrrrr", "bbrbb", "bbrbb"], x: x, y: base - 4, ["b": box, "r": ribbon])
    }

    static func tree(_ s: DisplaySize) -> [Frame] {
        loop(s, max(24, s.height * 2)) { b, t in
            let cx = b.width / 2, base = b.height - 2
            flakes(&b, t, count: b.width * b.height / 45, dim: 0.7)
            ground(&b)
            for (dx, r) in [(-24, [0, 1, 2, 1, 2, 3]), (24, [0, 1, 2, 1, 2, 3])] {
                drawTree(&b, cx: cx + dx, base: base, rows: r, t: t, star: false)
            }
            gift(&b, x: cx - 15, base: base + 1, red, gold); gift(&b, x: cx + 11, base: base + 1, blue, .white)
            drawTree(&b, cx: cx, base: base, rows: [0, 1, 2, 1, 2, 3, 2, 3, 4, 5], t: t, star: true)
        }
    }

    static func snowfall(_ s: DisplaySize) -> [Frame] {
        loop(s, s.height * 2) { b, t in
            flakes(&b, t, count: b.width * b.height / 18)
            for x in 0..<b.width {
                let h = 1 + (sin(Double(x) / 5) + sin(Double(x) / 11 + 2) > 0.4 ? 1 : 0)
                for y in 0..<h { b.set(x, b.height - 1 - y, snow) }
            }
        }
    }

    static func greeting(_ s: DisplaySize) -> [Frame] {
        loop(s, s.height * 2) { b, t in
            flakes(&b, t, count: b.width * b.height / 40, dim: 0.35)
            let y = (b.height - 16) / 2
            for (i, line) in say("Frohe|Weihnachten").enumerated() {
                let w = PixelFont.width(line), x = (b.width - w) / 2
                b.text(line, x: x, y: y + i * 9, i == 0 ? gold : RGB(255, 50, 40))
            }
            for side in [-1, 1] { drawTree(&b, cx: b.width / 2 + side * 24, base: y + 6, rows: [0, 1, 2, 3], t: t, star: false) }
        }
    }

    static func sleigh(_ s: DisplaySize) -> [Frame] {
        let deer = [".........a.a", ".........aaa", "..........bb", "b........bbr", ".bbbbbbbbbb.", ".bbbbbbbb..."]
        let legs = [[".b.b...b.b..", "b..b...b..b."], ["..bb...bb...", "..b.b.b.b..."]]
        let santa = ["....rr......", "...rrrr.....", "..wwwwww....", ".gg.ppp.....", "ggggwwwr....", "ggggrwrrr..s", "rrrrrrrrrrrr", ".rrrrrrrrrr.", "..y.....y...", "yyyyyyyyyyyy"]
        let colors: [Character: RGB] = ["a": RGB(200, 150, 90), "b": RGB(150, 85, 35), "r": red, "w": .white, "g": RGB(150, 100, 30), "p": RGB(255, 180, 140), "s": gold, "y": gold]
        let total = s.width + 46
        return loop(s, total / 2, delay: 0.09) { b, t in
            for i in 0..<b.width * b.height / 50 {
                b.set(rnd(i, 5) % b.width, rnd(i, 6) % b.height, RGB(200, 210, 255).scaled((t + rnd(i, 7)) % 12 < 3 ? 0.9 : 0.3))
            }
            let x = t * 2 - 46, y = (b.height - 12) / 2 + [0, 0, 1, 1][t / 3 % 4]
            b.sprite(santa, x: x, y: y, colors)
            for i in 12..<18 { b.set(x + i, y + 5, gold.scaled(0.6)) }
            for (k, dx) in [18, 33].enumerated() {
                var c = colors; if k == 0 { c["r"] = RGB(40, 20, 10) }   // nur Rudolph vorne hat die rote Nase
                b.sprite(deer + legs[(t / 2 + k) % 2], x: x + dx, y: y + 1, c)
            }
        }
    }

    static func candles(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            let cx = b.width / 2, base = (b.height + 16) / 2 - 1
            for dx in -26...26 { for dy in 0..<3 {
                if dy == 2 && abs(dx) > 24 { continue }
                let berry = rnd(dx + 60, dy) % 9 == 0
                b.set(cx + dx, base - 2 + dy, berry ? red : green.scaled(rnd(dx, dy + 3) % 2 == 0 ? 1 : 0.55))
            } }
            for i in 0..<4 {
                let x = cx - 21 + i * 13
                for dx in 0..<4 { for y in 0..<6 { b.set(x + dx, base - 3 - y, red.scaled(dx == 3 ? 0.55 : 0.85)) } }
                let f = rnd(i, t / 2) % 3
                b.set(x + 1, base - 9, RGB(255, 120, 0)); b.set(x + 2, base - 9, RGB(255, 120, 0))
                b.set(x + 1, base - 10, gold); b.set(x + 2, base - 10, gold)
                b.set(x + 1, base - 11, f == 0 ? RGB(255, 120, 0) : RGB(255, 235, 150)); b.set(x + 2, base - 11, f == 1 ? RGB(255, 120, 0) : gold)
                b.set(x + (f == 2 ? 2 : 1), base - 12, RGB(255, 140, 20))
            }
        }
    }

    static func lights(_ s: DisplaySize) -> [Frame] {
        let colors = [red, gold, RGB(0, 220, 70), blue, RGB(255, 60, 200)]
        return loop(s, 30, delay: 0.15) { b, t in
            for (k, y0) in stride(from: 1, to: b.height - 5, by: 8).enumerated() {
                func wire(_ x: Int) -> Int { y0 + Int((1.5 + 1.5 * sin(Double(x + k * 8) / 16 * 2 * .pi)).rounded()) }
                for x in 0..<b.width { b.set(x, wire(x), RGB(0, 60, 20)) }
                for (i, x) in stride(from: 2 + k % 2 * 3, to: b.width - 1, by: 6).enumerated() {
                    let on = (i + t / 3) % 5 != 0 && (t < 24 || t % 2 == 0)
                    let c = colors[(i + k) % 5].scaled(on ? 1 : 0.15)
                    for dy in 1...3 { b.set(x, wire(x) + dy, c); if dy < 3 { b.set(x + 1, wire(x) + dy, c) } }
                }
            }
        }
    }

    static func countdown(_ s: DisplaySize, today: Date = Date()) -> [Frame] {
        let cal = Calendar.current, now = cal.startOfDay(for: today)
        let y = cal.component(.year, from: now), md = cal.component(.month, from: now) * 100 + cal.component(.day, from: now)
        let eve = cal.date(from: DateComponents(year: md > 1226 ? y + 1 : y, month: 12, day: 24))!
        let days = cal.dateComponents([.day], from: now, to: eve).day!
        let lines = say(days <= 0 ? "Heute ist|Weihnacht" : days == 1 ? "Noch 1|Tag" : "Noch {n}|Tage", ["n": days])
        return loop(s, s.height * 2) { b, t in
            flakes(&b, t, count: b.width * b.height / 40, dim: 0.35)
            let y = (b.height - 16) / 2, wide = lines.map { PixelFont.width($0) }.max()!
            let x0 = (b.width - wide - 14) / 2
            drawTree(&b, cx: x0 + 5, base: y + 14, rows: [0, 1, 2, 1, 2, 3, 2, 3, 4, 5], t: t, star: true)
            for (i, l) in lines.enumerated() { b.text(l, x: x0 + 14, y: y + i * 9, i == 0 ? .white : gold) }
        }
    }

    static func newYear(_ s: DisplaySize, today: Date = Date()) -> [Frame] {
        let c = Calendar.current.dateComponents([.year, .month], from: today)
        let year = String(c.year! + (c.month! > 1 ? 1 : 0))
        return loop(s, 40, delay: 0.08) { b, t in
            for i in 0..<5 {
                let age = (t + i * 8) % 40, cx = b.width * (2 * i + 1) / 10, cy = 3 + rnd(i, 3) % max(1, b.height / 2)
                let color = [red, gold, blue, RGB(0, 230, 90), RGB(255, 60, 220)][i]
                if age < 8 { b.set(cx, b.height - 1 - (b.height - 1 - cy) * age / 8, gold.scaled(0.7)) }
                else if age < 24 {
                    let r = 1 + Double(age - 8) * 0.5
                    for a in 0..<12 {
                        let w = Double(a) / 12 * 2 * .pi
                        b.set(cx + Int((cos(w) * r).rounded()), cy + Int((sin(w) * r + r * r / 40).rounded()), color.scaled(1 - Double(age - 8) / 17))
                    }
                }
            }
            let w = PixelFont.width(year, scale: 2)
            b.text(year, x: (b.width - w) / 2, y: (b.height - 14) / 2, scale: 2, .white)
        }
    }
}
