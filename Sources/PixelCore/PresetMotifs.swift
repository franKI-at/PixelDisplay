import Foundation

/// Motive außerhalb der Weihnachtszeit. Alle Bewegungen gehen am Ende nahtlos in den Anfang über.
extension Preset {
    static let pink = RGB(255, 60, 150), orange = RGB(255, 110, 0), cyan = RGB(0, 200, 230), skin = RGB(255, 180, 140)
    static let brown = RGB(130, 70, 25), leaf = RGB(0, 170, 50)
    static let party = [red, gold, RGB(0, 220, 80), blue, RGB(255, 60, 200), cyan]

    static let silvester = [
        Preset(id: "Guten Rutsch", frames: { newYear($0) }), Preset(id: "Prosit Neujahr", frames: prosit),
        Preset(id: "Sekt", frames: toast), Preset(id: "Glücksbringer", frames: luck),
        Preset(id: "Countdown Neujahr", frames: { newYearCountdown($0) }, daily: true),
    ]
    static let winter = [
        Preset(id: "Schneefall", frames: snowfall), Preset(id: "Schneemann", frames: snowman),
        Preset(id: "Pinguine", frames: penguins), Preset(id: "Skifahrer", frames: skier),
    ]
    static let valentine = [
        Preset(id: "Herzschlag", frames: heartbeat), Preset(id: "Herzregen", frames: heartRain),
        Preset(id: "Hab dich lieb", frames: love), Preset(id: "Pfeil ins Herz", frames: arrow),
    ]
    static let carnival = [
        Preset(id: "Konfetti", frames: confettiRain), Preset(id: "Fasching", frames: carnivalText),
        Preset(id: "Luftschlangen", frames: streamers), Preset(id: "Clown", frames: clown),
    ]
    static let easter = [
        Preset(id: "Frohe Ostern", frames: easterText), Preset(id: "Ostereier", frames: eggs),
        Preset(id: "Osterhase", frames: bunny), Preset(id: "Küken", frames: chick),
    ]
    static let summer = [
        Preset(id: "Blumenwiese", frames: meadow), Preset(id: "Regenschauer", frames: rain),
        Preset(id: "Sonne und Meer", frames: sea), Preset(id: "Palmenstrand", frames: palms),
    ]
    static let autumn = [
        Preset(id: "Blätterfall", frames: leaves), Preset(id: "Kürbisse", frames: pumpkins),
        Preset(id: "Geister", frames: ghosts), Preset(id: "Fledermäuse", frames: bats),
        Preset(id: "Happy Halloween", frames: halloween),
    ]
    static let celebration = [
        Preset(id: "Alles Gute", frames: allTheBest), Preset(id: "Geburtstagstorte", frames: cake),
        Preset(id: "Luftballons", frames: balloons), Preset(id: "Disco", frames: disco), Preset(id: "Danke", frames: thanks),
    ]
    static let everyday = [
        Preset(id: "Willkommen", frames: welcome), Preset(id: "Kaffeepause", frames: coffee),
        Preset(id: "Gleich zurück", frames: backSoon), Preset(id: "Bitte Ruhe", frames: quiet),
        Preset(id: "On Air", frames: onAir), Preset(id: "Feierabend", frames: beer),
    ]
    static let effects = [
        Preset(id: "Kaminfeuer", frames: fire), Preset(id: "Aquarium", frames: aquarium),
        Preset(id: "Regenbogen", frames: rainbow), Preset(id: "Matrix", frames: matrix),
        Preset(id: "Sternenflug", frames: starflight), Preset(id: "Equalizer", frames: equalizer),
    ]

    // MARK: Helfer

    /// Farbkreis in 24 Stufen, damit die gemeinsame Palette klein bleibt.
    static func hue(_ h: Double) -> RGB {
        let q = ((h - h.rounded(.down)) * 24).rounded(.down) / 24
        func f(_ o: Double) -> UInt8 { UInt8(255 * min(1, max(0, abs((q + o).truncatingRemainder(dividingBy: 1) * 6 - 3) - 1))) }
        return RGB(f(0), f(2.0 / 3), f(1.0 / 3))
    }
    /// Sinus mit ganzer Zahl von Umläufen je Schleife.
    static func wave(_ t: Int, _ n: Int, _ cycles: Int, _ phase: Double = 0) -> Double {
        sin(Double(t * cycles) / Double(n) * 2 * .pi + phase)
    }
    static func top(_ b: PixelBuffer) -> Int { (b.height - 16) / 2 }
    static func lines(_ b: inout PixelBuffer, _ key: String, _ colors: [RGB], cx: Int, _ values: [String: Int] = [:]) {
        let l = Array(zip(say(key, values), colors))
        for (i, e) in l.enumerated() {
            b.text(e.0, x: cx - PixelFont.width(e.0) / 2, y: top(b) + (l.count == 1 ? 4 : i * 9), e.1)
        }
    }
    static func hueText(_ b: inout PixelBuffer, _ s: String, cx: Int, y: Int, shift: Double) {
        var mask = PixelBuffer(b.width, b.height)
        mask.text(s, x: cx - PixelFont.width(s) / 2, y: y, .white)
        for py in 0..<b.height { for px in 0..<b.width where mask[px, py] == .white { b.set(px, py, hue(Double(px) / 64 + shift)) } }
    }
    static func stars(_ b: inout PixelBuffer, _ t: Int, _ n: Int, per: Int = 50, maxY: Int? = nil) {
        for i in 0..<b.width * b.height / per {
            b.set(rnd(i, 5) % b.width, rnd(i, 6) % (maxY ?? b.height), RGB(200, 210, 255).scaled((t + rnd(i, 7)) % n < n / 4 ? 0.8 : 0.25))
        }
    }
    static func burst(_ b: inout PixelBuffer, _ cx: Int, _ cy: Int, age: Int, _ c: RGB) {
        guard (0..<14).contains(age) else { return }
        for a in 0..<10 {
            let w = Double(a) / 10 * 2 * .pi, r = 1 + Double(age) * 0.5
            b.set(cx + Int((cos(w) * r).rounded()), cy + Int((sin(w) * r + r * r / 40).rounded()), c.scaled(1 - Double(age / 2) / 8))
        }
    }
    /// Fällt in `2 * Höhe` Bildern einmal oder zweimal durch.
    static func confetti(_ b: inout PixelBuffer, _ t: Int, per: Int) {
        for i in 0..<b.width * b.height / per {
            let y = (rnd(i, 11) + (i % 3 == 0 ? t : t / 2)) % b.height
            b.set((rnd(i, 12) + [0, 1, 1, 0][(t / 4 + i) % 4]) % b.width, y, party[i % 6])
        }
    }
    static func disc(_ b: inout PixelBuffer, _ cx: Int, _ cy: Int, _ r: Double, _ c: RGB) {
        let k = Int(r.rounded(.up))
        for y in -k...k { for x in -k...k where Double(x * x + y * y) <= r * r + 0.5 { b.set(cx + x, cy + y, c) } }
    }
    static func fill(_ b: inout PixelBuffer, _ x: Range<Int>, _ y: Range<Int>, _ c: RGB) { for j in y { for i in x { b.set(i, j, c) } } }

    static let bigHeart = ["..rrr...rrr..", ".rrrrr.rrrrr.", "rrwwrrrrrrrrr", "rrwrrrrrrrrrr", "rrrrrrrrrrrrr", ".rrrrrrrrrrr.",
                           "..rrrrrrrrr..", "...rrrrrrr...", "....rrrrr....", ".....rrr.....", "......r......"]
    static let midHeart = [".rr...rr.", "rrrr.rrrr", "rwrrrrrrr", "rrrrrrrrr", ".rrrrrrr.", "..rrrrr..", "...rrr...", "....r...."]
    static let smallHeart = [".r.r.", "rrrrr", "rrrrr", ".rrr.", "..r.."]
    static func heart(_ b: inout PixelBuffer, _ rows: [String], cx: Int, cy: Int, _ c: RGB = red) {
        b.sprite(rows, x: cx - rows[0].count / 2, y: cy - rows.count / 2, ["r": c, "w": RGB(255, 190, 200)])
    }

    // MARK: Silvester

    static func prosit(_ s: DisplaySize) -> [Frame] {
        loop(s, 40) { b, t in
            for (i, x) in [6, 57, 14, 50].enumerated() {
                burst(&b, b.width / 2 - 32 + x, top(b) + [5, 4, 11, 12][i], age: (t + i * 10) % 40, party[i])
            }
            lines(&b, "Prosit|Neujahr!", [gold, .white], cx: b.width / 2)
        }
    }
    static func toast(_ s: DisplaySize) -> [Frame] {
        let glass = ["w...w", "wyyyw", "wyyyw", "wyyyw", ".wyw.", "..w..", "..w..", "..w..", ".www."]
        return loop(s, 24) { b, t in
            let x0 = b.width / 2 - 30, y = top(b) + 5, gap = [3, 2, 1, 0, 0, 1, 2, 3][min(7, t / 2)]
            for (k, x) in [x0 + 4 - gap, x0 + 10 + gap].enumerated() {
                b.sprite(glass, x: x, y: y, ["w": RGB(150, 180, 210), "y": gold])
                b.set(x + 1 + (t + k) % 3, y + 3 - t / 2 % 3, .white)
            }
            if (6..<14).contains(t) {
                let r = (t - 6) / 2 + 1
                for (dx, dy) in [(-1, -1), (0, -1), (1, -1)] { b.set(x0 + 9 + dx * r, y - 1 + dy * r, t % 2 == 0 ? .white : gold) }
            }
            b.text(say("Prost!")[0], x: min(x0 + 25, b.width - 1 - PixelFont.width(say("Prost!")[0])), y: top(b) + 5, t / 6 % 2 == 0 ? .white : gold)
        }
    }
    static func luck(_ s: DisplaySize) -> [Frame] {
        let pig = ["pp.......pp", "ppppppppppp", ".ppppppppp.", ".pkpppppkp.", ".ppqqqqqpp.", ".ppqkqkqpp.", ".ppqqqqqpp.", "..ppppppp..", "...ppppp..."]
        let clover = ["..gg.gg..", "..ggggg..", "gg.ggg.gg", "ggggdgggg", "gg.ggg.gg", "..ggggg..", "..gg.gg..", "....d....", "...d....."]
        return loop(s, 24) { b, t in
            let cx = b.width / 2, y = top(b) + 4
            b.sprite(pig, x: cx - 31, y: y - (t / 6 % 2), ["p": RGB(255, 130, 160), "q": RGB(255, 80, 120), "k": RGB(60, 10, 30)])
            b.sprite(clover, x: cx + 22, y: y - ((t + 6) / 6 % 2), ["g": leaf, "d": RGB(0, 90, 30)])
            lines(&b, "Viel|Glück", [.white, gold], cx: cx + 1)
        }
    }
    static func newYearCountdown(_ s: DisplaySize, today: Date = Date()) -> [Frame] {
        let cal = Calendar.current, now = cal.startOfDay(for: today), y = cal.component(.year, from: now)
        let first = cal.component(.month, from: now) == 1 && cal.component(.day, from: now) == 1
        let days = cal.dateComponents([.day], from: now, to: cal.date(from: DateComponents(year: y + 1, month: 1, day: 1))!).day!
        return loop(s, 32) { b, t in
            stars(&b, t, 32, per: 40)
            lines(&b, first ? "Prosit|{y}!" : days == 1 ? "{y} in|1 Tag" : "{y} in|{n} Tagen", [gold, .white], cx: b.width / 2, ["y": first ? y : y + 1, "n": days])
        }
    }

    // MARK: Winter

    static func snowman(_ s: DisplaySize) -> [Frame] {
        let man = ["...kkk...", "...kkk...", "..kkkkk..", "..wwwww..", "..wdwdw..", "..wwoww..", "...www...", "..rrrrr..",
                   ".wwwwwrw.", "wwwwdwwww", "wwwwwwwww", "wwwwdwwww", ".wwwwwww."]
        return loop(s, max(24, s.height * 2)) { b, t in
            let cx = b.width / 2, base = b.height - 1
            flakes(&b, t, count: b.width * b.height / 40, dim: 0.7)
            ground(&b)
            for dx in [-25, -15, 16, 26] { drawTree(&b, cx: cx + dx, base: base - 1, rows: [0, 1, 2, 1, 2, 3], t: 0, star: false, lamps: false) }
            b.sprite(man, x: cx - 4, y: base - 13, ["k": blue, "w": RGB(235, 240, 255), "d": RGB(20, 20, 40), "o": orange, "r": red])
            let up = t / 4 % 2 == 0
            for i in 1...3 { b.set(cx + 4 + i, base - 5 - (up ? i : i / 2), brown); b.set(cx - 4 - i, base - 5 - i / 2, brown) }
        }
    }
    static func penguins(_ s: DisplaySize) -> [Frame] {
        let p = ["..kkk..", ".kwkwk.", ".kkokk.", "kkwwwkk", "kwwwwwk", "kwwwwwk", ".wwwww."]
        let total = s.width + 32
        return loop(s, total / 2, delay: 0.2) { b, t in
            let base = b.height - 1
            for x in 0..<b.width { b.set(x, base, RGB(120, 200, 255)); b.set(x, base - 1, .white.scaled(0.8)) }
            for i in 0..<3 {
                let x = t * 2 - 32 + i * 12, step = (t + i) % 2, small = i == 0
                b.sprite(small ? Array(p[0...3]) + [p[6]] : p, x: x, y: base - (small ? 7 : 9) - step, ["k": RGB(50, 80, 190), "w": .white, "o": orange])
                b.set(x + 2 - step, base - 2, orange); b.set(x + 4 + step, base - 2, orange)
            }
        }
    }
    static func skier(_ s: DisplaySize) -> [Frame] {
        let man = ["...rr..", "...pp..", ".bbbb..", "b.bbbbp", "..kk...", "...kk.."]
        let total = s.width + 16
        return loop(s, total / 2, delay: 0.08) { b, t in
            func slope(_ x: Int) -> Int { top(b) + 9 + x * 6 / b.width }
            stars(&b, 0, 4, per: 70, maxY: max(1, slope(0) - 2))
            for x in 0..<b.width { for y in max(0, slope(x))..<b.height { b.set(x, y, y == slope(x) ? .white : RGB(90, 120, 170)) } }
            for x in [10, 30, 52] { drawTree(&b, cx: x * b.width / 64, base: slope(x * b.width / 64) - 1, rows: [0, 1, 1, 2], t: 0, star: false, lamps: false) }
            let x = t * 2 - 8, y = slope(x + 3)
            b.sprite(man, x: x, y: y - 7, ["r": red, "p": skin, "b": orange, "k": RGB(60, 90, 220)])
            for i in -1..<8 { b.set(x + i, slope(x + i) - 1, gold) }
            for i in 1..<6 { b.set(x - 1 - i, slope(x - i) - 1 - rnd(i, t) % 3, .white.scaled(0.7)) }
        }
    }

    // MARK: Valentinstag

    static func heartbeat(_ s: DisplaySize) -> [Frame] {
        let pulse = [0, 0, -1, 0, 0, 2, -5, 5, -1, 0, 0, -1, -1, 0]
        return loop(s, 32, delay: 0.07) { b, t in
            let cx = b.width / 2, cy = top(b) + 8
            for x in 0..<b.width {
                let p = (x + 64 - t * 2 % 64 + 64) % 32, dy = p < pulse.count ? pulse[p] : 0
                let prev = p > 0 && p <= pulse.count ? pulse[p - 1] : 0, cur = p < pulse.count ? dy : 0
                for y in min(prev, cur)...max(prev, cur) { b.set(x, cy + y, RGB(0, 190, 90)) }
            }
            fill(&b, max(0, cx - 9)..<cx + 10, max(0, cy - 7)..<cy + 8, .black)
            heart(&b, [0, 1, 2, 5, 6].contains(t % 16) ? bigHeart : midHeart, cx: cx, cy: cy)
        }
    }
    static func heartRain(_ s: DisplaySize) -> [Frame] {
        let span = s.height + 6
        return loop(s, span * 2) { b, t in
            for i in 0..<max(6, b.width * b.height / 100) {
                let y = b.height - (rnd(i, 21) + (i % 3 == 0 ? t : t / 2)) % span
                heart(&b, smallHeart, cx: (i * 11 + rnd(i, 22) % 6) % b.width, cy: y + 2, [red, pink, RGB(170, 20, 60)][i % 3])
            }
        }
    }
    static func love(_ s: DisplaySize) -> [Frame] {
        loop(s, 16) { b, t in
            let cx = b.width / 2, y = top(b)
            lines(&b, "Hab dich|lieb", [.white, pink], cx: cx)
            for side in [-1, 1] {
                if t % 8 < 3 { heart(&b, midHeart, cx: cx + side * 20, cy: y + 12) } else { heart(&b, smallHeart, cx: cx + side * 20, cy: y + 12) }
            }
        }
    }
    static func arrow(_ s: DisplaySize) -> [Frame] {
        loop(s, 40, delay: 0.07) { b, t in
            let cx = b.width / 2, cy = top(b) + 8, hit = t >= 16
            for i in 0..<6 where hit {
                let a = t - 16, up = cy - a / 2 - rnd(i, 3) % 4
                heart(&b, [".r.r.", "rrrrr", ".rrr.", "..r.."], cx: cx + (i * 2 - 5) * (3 + a / 4), cy: up, pink.scaled(max(0, 1 - Double(a / 3) / 8)))
            }
            heart(&b, bigHeart, cx: cx, cy: cy, hit && t < 20 ? RGB(255, 120, 140) : red)
            let tip = hit ? cx + 12 : cx - 32 + t * 44 / 16
            for i in 0..<22 where !(hit && abs(tip - i - cx) < 5) { b.set(tip - i, cy, RGB(230, 200, 140)) }
            for d in 1...2 { b.set(tip - d, cy - d, .white); b.set(tip - d, cy + d, .white); b.set(tip - 20 - d, cy - d, gold); b.set(tip - 20 - d, cy + d, gold) }
        }
    }

    // MARK: Fasching

    static func confettiRain(_ s: DisplaySize) -> [Frame] { loop(s, s.height * 2) { b, t in confetti(&b, t, per: 12) } }
    static func carnivalText(_ s: DisplaySize) -> [Frame] {
        loop(s, s.height * 2) { b, t in
            confetti(&b, t, per: 26)
            let w = PixelFont.width(say("Fasching!")[0]), y = top(b) + 4
            fill(&b, b.width / 2 - w / 2 - 1..<b.width / 2 + w / 2 + 2, y - 1..<y + 9, .black)
            hueText(&b, say("Fasching!")[0], cx: b.width / 2, y: y, shift: Double(t) / Double(s.height * 2))
        }
    }
    static func streamers(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            for k in 0..<max(4, b.height / 4) { for x in 0..<b.width {
                let a = Double(x) / 16 * 2 * .pi + Double(k) * 1.7, m = Double(k * 4 + 2)
                let y = Int((m + 2.6 * sin(a - Double(t) / 24 * 2 * .pi)).rounded())
                b.set(x, y, party[k % 6].scaled(cos(a - Double(t) / 24 * 2 * .pi) > 0 ? 1 : 0.45))
            } }
        }
    }
    static func clown(_ s: DisplaySize) -> [Frame] {
        let face = ["....gg.....", "...yggy....", "...gggg....", "rrwwwwwwwrr", "rrrwwwwwrrr", "rwwbwwwbwwr", "rwwbwwwbwwr", ".wwwwnwwww.",
                    ".wwwnnnwww.", ".wrwwnwwrw.", ".wwrrrrrww.", "..wwrrrww..", "...wwwww..."]
        return loop(s, s.height * 2) { b, t in
            confetti(&b, t, per: 22)
            let cx = b.width / 2, y = top(b) + 1 + (t / 4 % 2)
            fill(&b, cx - 7..<cx + 8, max(0, y - 1)..<min(b.height, y + 14), .black)
            b.sprite(face, x: cx - 5, y: y, ["g": leaf, "y": gold, "r": orange, "w": RGB(255, 225, 205), "b": t % 16 < 2 ? RGB(255, 225, 205) : blue, "n": red])
        }
    }

    // MARK: Ostern

    static func egg(_ b: inout PixelBuffer, cx: Int, base: Int, _ i: Int) {
        let half = [1, 2, 3, 3, 4, 4, 4, 4, 3, 2], c = [pink, cyan, gold, RGB(130, 90, 255), RGB(90, 220, 90)][i % 5]
        for (y, h) in half.enumerated() { for x in -h..<h {
            let mark: Bool = switch i % 5 { case 0: y == 3 || y == 6; case 1: (x + y + 40) % 4 == 0; case 2: y == 5 && x % 2 == 0 || y == 4 && x % 2 != 0; case 3: (x + 8) % 3 == 0 && y % 3 == 1; default: y == 4 || y == 5 }
            b.set(cx + x, base - 9 + y, mark ? .white : c.scaled(x >= h - 1 ? 0.6 : 1))
        } }
    }
    static func grass(_ b: inout PixelBuffer, _ t: Int = 0) {
        for x in 0..<b.width { b.set(x, b.height - 1, leaf.scaled(0.6)); if rnd(x, 31) % 3 != 0 { b.set(x, b.height - 2, leaf) } }
    }
    static func easterText(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            let cx = b.width / 2, y = top(b)
            lines(&b, "Frohe|Ostern", [gold, RGB(120, 230, 90)], cx: cx)
            for (k, dx) in [-26, 26].enumerated() { egg(&b, cx: cx + dx, base: y + 13 - [0, 1, 2, 1][(t / 3 + k * 2) % 4], k * 3) }
        }
    }
    static func eggs(_ s: DisplaySize) -> [Frame] {
        loop(s, 30) { b, t in
            for i in 0..<5 {
                let p = (t + 30 - i * 3) % 30, hop = p < 7 ? [0, 1, 2, 3, 2, 1, 0][p] : 0
                egg(&b, cx: b.width / 2 - 24 + i * 12, base: b.height - 2 - hop, i)
            }
            grass(&b)
        }
    }
    static func bunny(_ s: DisplaySize) -> [Frame] {
        let r = [".....w.w..", ".....wpwp.", ".....wpwp.", ".....wwww.", ".wwwwwkwww", "wwwwwwwwwp", "Wwwwwwwww.", ".wwwwwwww.", ".ww...ww.."]
        let total = s.width + 16
        return loop(s, total / 2) { b, t in
            for i in 0..<5 { egg(&b, cx: b.width * (2 * i + 1) / 10, base: b.height + 3, i) }
            grass(&b)
            b.sprite(r, x: t * 2 - 12, y: b.height - 11 - [0, 2, 4, 4, 2, 0][t % 6], ["w": RGB(225, 215, 205), "W": .white, "p": pink, "k": RGB(40, 20, 20)])
        }
    }
    static func chick(_ s: DisplaySize) -> [Frame] {
        let bird = ["..yyy...", ".yykyy..", ".yyyyoo.", "yyyyyy..", "yyYYyy..", ".yyyy...", "..o.o..."]
        return loop(s, 48) { b, t in
            grass(&b)
            for (k, dx) in [-20, 0, 20].enumerated() {
                let cx = b.width / 2 + dx, base = b.height - 2, p = (t + 48 - k * 5) % 48
                if p < 16 {
                    egg(&b, cx: cx + (p > 6 ? [0, 1, 0, -1][p % 4] : 0), base: base, k)
                    if p > 10 { for i in -3..<3 { b.set(cx + i, base - 5 - abs(i % 2), .black) } }
                } else {
                    b.sprite(bird, x: cx - 4, y: base - 7 - (p < 44 ? p / 3 % 2 : 0), ["y": gold, "Y": RGB(220, 150, 0), "k": .black, "o": orange])
                    for i in -4..<4 { b.set(cx + i, base, [pink, cyan, gold][k]); if i % 2 == 0 { b.set(cx + i, base - 1, [pink, cyan, gold][k]) } }
                }
            }
        }
    }

    // MARK: Frühling und Sommer

    static func meadow(_ s: DisplaySize) -> [Frame] {
        loop(s, 32) { b, t in
            for i in 0..<b.width / 9 {
                let h = 5 + rnd(i, 41) % 4, x = 4 + i * 9, sway = Int((wave(t, 32, 1, Double(i)) * 1.2).rounded()), y = b.height - 2 - h
                for k in 0..<h { b.set(x + (k > h / 2 ? sway : 0), b.height - 2 - k, leaf.scaled(0.8)) }
                b.set(x + 1, b.height - 4, leaf)
                let c = [red, .white, pink, RGB(150, 90, 255), orange][i % 5]
                b.sprite([".cc.", "cyyc", "cyyc", ".cc."], x: x + sway - 1, y: y - 2, ["c": c, "y": gold])
            }
            grass(&b)
            for k in 0..<2 {
                let a = Double(t) / 32 * 2 * .pi + Double(k) * 2.5, open = (t + k) % 4 < 2
                let x = b.width / 2 + Int(cos(a) * Double(b.width) * 0.36), y = top(b) + 3 + Int((sin(a * 2) * 2).rounded())
                b.sprite(open ? ["c.c", "ckc", "c.c"] : [".c.", ".k.", ".c."], x: x, y: y, ["c": k == 0 ? cyan : gold, "k": .white])
            }
        }
    }
    static func rain(_ s: DisplaySize) -> [Frame] {
        let cloud = ["....www.......", "..wwwwwwww....", ".wwwwwwwwwwww.", "wwwwwwwwwwwwww"]
        let umbrella = [".....r.....", "...rrrrr...", ".rrrwrwrrr.", "rrrrwrwrrrr", "r...r.r...r"]
        return loop(s, 24, delay: 0.08) { b, t in
            let cx = b.width / 2, base = b.height - 1
            for i in 0..<b.width / 3 {
                let x = i * 3 + rnd(i, 51) % 3, y = 3 + (rnd(i, 52) + t * (i % 2 == 0 ? 1 : 2)) % 24 * max(1, b.height / 16)
                if abs(x - cx) > 5 || y < base - 10 { b.set(x, y, blue); b.set(x, y - 1, blue.scaled(0.4)) }
            }
            for x in 0..<b.width { b.set(x, base, blue.scaled(rnd(x, t / 3) % 4 == 0 ? 1 : 0.35)) }
            for (i, x) in [-31, -9, 14].enumerated() { b.sprite(cloud, x: cx + x + Int((wave(t, 24, 1, Double(i)) * 1.4).rounded()), y: top(b) - 1, ["w": RGB(130, 145, 170)]) }
            b.sprite(umbrella, x: cx - 5, y: base - 10, ["r": red, "w": gold])
            for y in 5..<10 { b.set(cx, base - 10 + y, RGB(200, 200, 200)) }
            b.set(cx + 1, base - 1, RGB(200, 200, 200))
        }
    }
    static func water(_ b: inout PixelBuffer, _ t: Int, _ n: Int, from y0: Int) {
        for x in 0..<b.width {
            let y1 = y0 + Int((0.6 + 0.8 * sin(Double(x) / 16 * 2 * .pi + Double(t) / Double(n) * 2 * .pi)).rounded())
            for y in max(0, y1)..<b.height { b.set(x, y, y == y1 ? RGB(150, 220, 255) : RGB(0, 70 + UInt8(y % 2) * 20, 190)) }
        }
    }
    static func sea(_ s: DisplaySize) -> [Frame] {
        let boat = ["...w....", "...ww...", "...www..", "...wwww.", "...b....", "bbbbbbbb", ".bbbbbb."]
        return loop(s, 32) { b, t in
            let y = top(b), sx = b.width / 2 - 20
            for a in 0..<8 {
                let w = (Double(a) + Double(t / 4 % 2) / 2) / 8 * 2 * .pi
                for r in 5...6 { b.set(sx + Int((cos(w) * Double(r)).rounded()), y + 6 + Int((sin(w) * Double(r)).rounded()), orange) }
            }
            disc(&b, sx, y + 6, 3, gold)
            b.sprite(boat, x: b.width / 2 + 6 + Int((wave(t, 32, 1) * 5).rounded()), y: y + 5 + (t / 8 % 2), ["w": .white, "b": red])
            for (i, x) in [-4, 22].enumerated() { b.sprite(t / 4 % 2 == i ? ["w...w", ".w.w."] : [".....", "wwwww"], x: b.width / 2 + x, y: y + 2 + i, ["w": RGB(180, 190, 210)]) }
            water(&b, t, 32, from: y + 11)
        }
    }
    static func palms(_ s: DisplaySize) -> [Frame] {
        let crown = [[".ggg...ggg.", "gg.gg.gg.gg", "g...ggg...g", "..gggtggg..", ".g...t...g."], ["..gg..ggg..", ".gg.gggg.gg", "gg..ggg...g", "g.gggtggg..", "..g..t..g.."]]
        return loop(s, 32) { b, t in
            let y = top(b), sky = [RGB(70, 15, 70), RGB(110, 25, 65), RGB(160, 45, 45), RGB(200, 80, 20)]
            for j in 0..<max(1, y + 11) { fill(&b, 0..<b.width, j..<min(b.height, j + 3), sky[min(3, j * 4 / max(1, y + 11))]) }
            disc(&b, b.width / 2, y + 9, 5, gold)
            water(&b, t, 32, from: y + 11)
            for j in y + 13..<max(y + 14, b.height) { for x in -3...3 where (x + j + t / 4) % 2 == 0 { b.set(b.width / 2 + x, j, gold) } }
            for (k, x) in [10, 52].enumerated() {
                let px = x * b.width / 64
                fill(&b, px - 7..<px + 8, b.height - 2..<b.height, RGB(200, 160, 90))
                for j in 4..<14 { b.set(px + (j < 8 ? 0 : k == 0 ? -1 : 1), y + j, brown) }
                b.sprite(crown[(t / 8 + k) % 2], x: px - 5, y: y, ["g": RGB(0, 120, 40), "t": brown])
            }
        }
    }

    // MARK: Herbst und Halloween

    static func leaves(_ s: DisplaySize) -> [Frame] {
        let shapes = [["l..", "lll", ".ls"], [".l.", "lll", "s.."], ["..l", "lll", "sl."]]
        let span = s.height + 4, c = [RGB(230, 60, 10), gold, orange, RGB(170, 60, 10)]
        return loop(s, span * 2, delay: 0.12) { b, t in
            for i in 0..<b.width * b.height / 70 {
                let p = rnd(i, 61) + (i % 3 == 0 ? t : t / 2), y = p % span - 3
                b.sprite(shapes[i / 4 % 3], x: (i * 5 + Int((sin(Double(p % span) / Double(span) * 4 * .pi) * 2).rounded()) + b.width) % b.width, y: y, ["l": c[i % 4], "s": brown])
            }
            for x in 0..<b.width { b.set(x, b.height - 1, c[rnd(x, 62) % 4].scaled(0.7)); if rnd(x, 63) % 3 == 0 { b.set(x, b.height - 2, c[rnd(x, 64) % 4]) } }
        }
    }
    static let pumpkin = ["......g......", "......gg.....", "..oooqoqooo..", ".ooooqoqoooo.", "oooyooqooyooo", "ooyyyoqoyyyoo", "oooooqyqooooo",
                          "oyoooooooooyo", "oyyyyyoyyyyyo", ".oyyoyyyoyyo.", "..ooooooooo.."]
    static func pumpkins(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            stars(&b, t, 24, per: 60)
            for (k, dx) in [-21, 0, 21].enumerated() {
                b.sprite(pumpkin, x: b.width / 2 + dx - 6, y: b.height - 12 - (k == 1 ? 2 : 0),
                         ["g": leaf, "o": orange, "q": RGB(190, 70, 0), "y": [RGB(255, 230, 80), gold, RGB(200, 130, 0)][rnd(k, t / 2) % 3]])
            }
            fill(&b, 0..<b.width, b.height - 1..<b.height, RGB(50, 20, 70))
        }
    }
    static func ghosts(_ s: DisplaySize) -> [Frame] {
        let g = ["..wwwww..", ".wwwwwww.", "wwkkwkkww", "wwkkwkkww", "wwwwwwwww", "wwwwkwwww", "wwwwwwwww", "wwwwwwwww"]
        return loop(s, 32) { b, t in
            stars(&b, t, 32)
            for (k, dx) in [-22, 0, 22].enumerated() {
                let x = b.width / 2 + dx - 4 + Int((wave(t, 32, 1, Double(k) * 2) * 3).rounded()), y = top(b) + 3 + Int((wave(t, 32, 2, Double(k)) * 2).rounded())
                b.sprite(g + [(t / 4 + k) % 2 == 0 ? "w.ww.ww.w" : ".ww.w.ww."], x: x, y: y, ["w": [RGB(210, 220, 255), RGB(170, 255, 190), RGB(230, 190, 255)][k], "k": .black])
            }
        }
    }
    static func bats(_ s: DisplaySize) -> [Frame] {
        let up = ["p.........p", "pp..p.p..pp", "ppppppppppp", ".ppprprppp.", "....ppp...."], down = ["....p.p....", "..ppppppp..", ".ppprprppp.", "ppp.ppp.ppp", "p.........p"]
        let total = s.width + 16
        return loop(s, total / 2) { b, t in
            stars(&b, t, total / 2, per: 60)
            disc(&b, b.width / 2, top(b) + 8, 6, RGB(255, 225, 130))
            for (x, y) in [(-2, -2), (2, 1), (-1, 3), (3, -3)] { b.set(b.width / 2 + x, top(b) + 8 + y, RGB(200, 160, 70)) }
            for k in 0..<3 {
                let x = (t * 2 + k * total / 3) % total - 13, y = top(b) + [1, 7, 4][k] + Int((wave(t, total / 2, 2, Double(k)) * 2).rounded())
                b.sprite((t / 2 + k) % 2 == 0 ? up : down, x: x, y: y, ["p": RGB(130, 50, 210), "r": red])
            }
        }
    }
    static func halloween(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            let cx = b.width / 2, y = top(b), dim = rnd(3, t) % 5 == 0
            lines(&b, "Happy|Halloween", [RGB(170, 70, 255), dim ? RGB(170, 60, 0) : orange], cx: cx)
            for side in [-1, 1] {
                b.sprite(t / 3 % 2 == 0 ? ["p.....p", "ppp.ppp", ".prprp.", "...p..."] : ["..p.p..", ".prprp.", "ppppppp", "p.....p"], x: cx + side * 24 - 3, y: y + 1, ["p": RGB(130, 50, 210), "r": red])
            }
        }
    }

    // MARK: Geburtstag und Feiern

    static func balloon(_ b: inout PixelBuffer, x: Int, y: Int, _ c: RGB, sway: Int) {
        b.sprite([".ccc.", "cwccc", "ccccc", "ccccc", ".ccc.", "..c.."], x: x, y: y, ["c": c, "w": .white])
        for i in 0..<4 { b.set(x + 2 + (i > 1 ? sway : 0), y + 6 + i, RGB(110, 110, 110)) }
    }
    static func allTheBest(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            let cx = b.width / 2, y = top(b)
            lines(&b, "Alles|Gute!", [.white, gold], cx: cx)
            for (k, dx) in [-30, -23, 19, 26].enumerated() {
                balloon(&b, x: cx + dx, y: y + 2 + k % 2 * 2 + Int((wave(t, 24, 1, Double(k) * 1.5) * 1.5).rounded()), party[[0, 3, 2, 4][k]], sway: t / 6 % 2)
            }
        }
    }
    static func cake(_ s: DisplaySize) -> [Frame] {
        loop(s, s.height * 2) { b, t in
            confetti(&b, t, per: 24)
            let cx = b.width / 2, base = b.height - 1
            fill(&b, cx - 14..<cx + 15, max(0, base - 15)..<base + 1, .black)
            fill(&b, cx - 13..<cx + 14, base..<base + 1, RGB(160, 170, 190))
            fill(&b, cx - 11..<cx + 12, base - 4..<base, RGB(150, 80, 40))
            fill(&b, cx - 8..<cx + 9, base - 8..<base - 4, RGB(170, 95, 50))
            for x in -11...11 { b.set(cx + x, base - 4, pink); if rnd(x, 71) % 2 == 0 { b.set(cx + x, base - 3, pink) } }
            for x in -8...8 { b.set(cx + x, base - 8, .white); if rnd(x, 72) % 2 == 0 { b.set(cx + x, base - 7, .white) } }
            for (i, x) in [-6, -2, 2, 6].enumerated() {
                for y in 9...11 { b.set(cx + x, base - y, [blue, leaf, red, cyan][i]) }
                b.set(cx + x, base - 12, gold); b.set(cx + x + [0, 0, 1, -1][rnd(i, t / 2) % 4], base - 13, orange)
            }
        }
    }
    static func balloons(_ s: DisplaySize) -> [Frame] {
        let span = s.height + 12
        return loop(s, span) { b, t in
            for i in 0..<max(6, b.width / 9) { balloon(&b, x: 2 + i * 9, y: b.height - (rnd(i, 81) + t) % span, party[i % 6], sway: (t + i) / 4 % 2) }
        }
    }
    static func disco(_ s: DisplaySize) -> [Frame] {
        loop(s, 24, delay: 0.12) { b, t in
            let cx = b.width / 2, cy = top(b) + 5
            for x in 0..<b.width / 4 + 1 { for y in 0..<2 { fill(&b, x * 4..<x * 4 + 3, b.height - 5 + y * 3..<b.height - 3 + y * 3, party[rnd(x + y * 40, t / 3) % 6].scaled(0.8)) } }
            for k in 0..<4 {
                let w = 0.35 + Double(k) * 0.8 + wave(t, 24, 1) * 0.3
                for r in 6..<b.width / 2 { let y = cy + Int(sin(w) * Double(r) * 0.8); if y < b.height - 6 && r % 2 == 0 { b.set(cx + Int(cos(w) * Double(r)), y, party[(k + t / 6) % 6].scaled(0.6)) } }
            }
            for y in 0..<max(1, cy - 3) { b.set(cx, y, RGB(120, 120, 120)) }
            disc(&b, cx, cy, 4, RGB(150, 160, 190))
            for y in -4...4 { for x in -4...4 where x * x + y * y <= 16 && (x + y + t / 2 + 40) % 3 == 0 { b.set(cx + x, cy + y, rnd(x + 9, y + 9 + t / 3) % 3 == 0 ? .white : RGB(80, 90, 130)) } }
        }
    }
    static func thanks(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            let cx = b.width / 2, y = top(b)
            hueText(&b, say("Danke!")[0], cx: cx, y: y + 4, shift: Double(t) / 24)
            for (k, side) in [-1, 1].enumerated() { heart(&b, (t + k * 6) % 12 < 4 ? midHeart : smallHeart, cx: cx + side * 25, cy: y + 8) }
        }
    }

    // MARK: Alltag

    static func welcome(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            hueText(&b, say("Willkommen")[0], cx: b.width / 2, y: top(b) + 4, shift: Double(t) / 24)
            for x in 0..<b.width where (x + t / 2) % 4 < 2 { b.set(x, top(b), RGB(90, 90, 110)); b.set(b.width - 1 - x, top(b) + 15, RGB(90, 90, 110)) }
        }
    }
    static func coffee(_ s: DisplaySize) -> [Frame] {
        let cup = ["wwwwwwwww..", "wbbbbbbbwww", "wwwwwwwww.w", "wwwwwwwww.w", "wwwwwwwwww.", ".wwwwwww...", "..wwwww...."]
        return loop(s, 24) { b, t in
            let x0 = b.width / 2 - 30, y = top(b) + 8
            for k in 0..<3 { for j in 0..<6 {
                let a = Double(j) * 1.1 + Double(k) + Double(t) / 24 * 4 * .pi
                b.set(x0 + 2 + k * 3 + Int(sin(a).rounded()), y - 2 - j, RGB(150, 160, 180).scaled(1 - Double(j) / 7))
            } }
            b.sprite(cup, x: x0, y: y, ["w": RGB(230, 230, 240), "b": RGB(120, 60, 20)])
            lines(&b, "Kaffee|Pause", [RGB(220, 140, 60), .white], cx: b.width / 2 + 10)
        }
    }
    static func backSoon(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in
            let cx = b.width / 2 - 22, cy = top(b) + 7
            disc(&b, cx, cy, 7, cyan); disc(&b, cx, cy, 6, RGB(10, 20, 40))
            for (dx, dy) in [(0, -5), (5, 0), (0, 5), (-5, 0)] { b.set(cx + dx, cy + dy, .white) }
            for r in 0...4 { let w = Double(t) / 24 * 2 * .pi - .pi / 2; b.set(cx + Int((cos(w) * Double(r)).rounded()), cy + Int((sin(w) * Double(r)).rounded()), gold) }
            for r in 0...3 { b.set(cx + r * 2 / 3, cy + r / 2, .white) }
            lines(&b, "Gleich|zurück", [.white, cyan], cx: b.width / 2 + 10)
        }
    }
    static func quiet(_ s: DisplaySize) -> [Frame] {
        loop(s, 16) { b, t in
            let x = b.width / 2 - 28, y = top(b) + 3
            b.sprite(["....w", "...ww", "wwwww", "wwwww", "wwwww", "wwwww", "wwwww", "...ww", "....w"], x: x, y: y, ["w": RGB(200, 205, 220)])
            for i in 0..<5 { let c = t < 10 ? red : red.scaled(0.35); b.set(x + 7 + i, y + 2 + i, c); b.set(x + 11 - i, y + 2 + i, c) }
            lines(&b, "Bitte|Ruhe", [.white, RGB(255, 80, 70)], cx: b.width / 2 + 8)
        }
    }
    static func onAir(_ s: DisplaySize) -> [Frame] {
        loop(s, 16) { b, t in
            let on = t < 10, cx = b.width / 2, y = top(b), c = on ? RGB(230, 0, 0) : RGB(70, 0, 0)
            fill(&b, cx - 30..<cx + 30, y + 1..<y + 15, c)
            for (px, py) in [(-30, 1), (29, 1), (-30, 14), (29, 14)] { b.set(cx + px, y + py, .black) }
            b.sprite([".ww.", ".ww.", ".ww.", "wwww", ".ww.", "..w.", ".www"], x: cx - 25, y: y + 4, ["w": on ? .white : RGB(120, 90, 90)])
            b.text("ON AIR", x: cx - 14, y: y + 4, on ? .white : RGB(120, 90, 90))
        }
    }
    static func beer(_ s: DisplaySize) -> [Frame] {
        let mug = [".wwwwwww...", "wwwwwwwww..", "wwwwwwwwwgg", "gyyyyyyyg.g", "gyyyyyyyg.g", "gyyyyyyyg.g", "gyyyyyyyg.g", "gyyyyyyyggg", "gyyyyyyyg..", "gyyyyyyyg..", "ggggggggg.."]
        return loop(s, 24) { b, t in
            let x = b.width / 2 - 29, y = top(b) + 3
            b.sprite(mug, x: x, y: y, ["w": .white, "g": RGB(170, 190, 210), "y": RGB(255, 170, 0)])
            for i in 0..<4 { b.set(x + 1 + i * 2, y + 9 - (t / 2 + rnd(i, 91)) % 6, RGB(255, 235, 150)) }
            lines(&b, "Feier|abend", [gold, .white], cx: b.width / 2 + 9)
        }
    }

    // MARK: Effekte

    static func fire(_ s: DisplaySize) -> [Frame] {
        let c = [RGB(255, 245, 180), RGB(255, 200, 40), RGB(255, 120, 0), RGB(220, 40, 0), RGB(110, 10, 0)]
        return loop(s, 24, delay: 0.08) { b, t in
            for x in 0..<b.width {
                let h = (0.55 + 0.16 * sin(Double(x) * 0.55 + Double(t) / 12 * 2 * .pi) + 0.14 * sin(Double(x) * 0.3 - Double(t) / 8 * 2 * .pi) + Double(rnd(x / 2, t) % 5) * 0.05) * Double(b.height)
                for y in 0..<Int(h) { b.set(x, b.height - 1 - y, c[min(4, Int(Double(y) / h * 5))]) }
            }
        }
    }
    static func aquarium(_ s: DisplaySize) -> [Frame] {
        let big = ["y...oooo..", "yy.oowooo.", "yyooowoook", "yyooowoooo", "yy.oowooo.", "y...oooo.."], small = ["c..cc.", "ccccck", "c..cc."]
        let total = s.width + 14
        return loop(s, total / 2, delay: 0.15) { b, t in
            let n = total / 2
            fill(&b, 0..<b.width, 0..<b.height, RGB(0, 10, 45))
            for x in 0..<b.width { b.set(x, b.height - 1, RGB(170, 130, 60)) }
            for i in 0..<b.width / 10 { for j in 0..<4 + rnd(i, 95) % 4 { b.set(5 + i * 10 + Int((sin(Double(j) * 0.8 + Double(t) / Double(n) * 4 * .pi) * 1.1).rounded()), b.height - 2 - j, RGB(0, 140, 60)) } }
            for i in 0..<4 { b.set(9 + i * b.width / 4, b.height - 2 - (t + rnd(i, 96)) % n, RGB(120, 190, 255)) }
            let y = top(b)
            b.sprite(big, x: (t * 2 + 30) % total - 11, y: y + 2, ["y": gold, "o": orange, "w": .white, "k": .black])
            for (k, o) in [0, 9, 52].enumerated() { b.sprite(small, x: (t * 2 + o) % total - 8, y: y + [10, 7, 9][k], ["c": [cyan, pink, RGB(150, 255, 80)][k], "k": .black]) }
        }
    }
    static func rainbow(_ s: DisplaySize) -> [Frame] {
        loop(s, 24) { b, t in for y in 0..<b.height { for x in 0..<b.width { b.set(x, y, hue(Double(x + y) / 64 - Double(t) / 24)) } } }
    }
    static func matrix(_ s: DisplaySize) -> [Frame] {
        let n = s.height * 2
        return loop(s, n, delay: 0.08) { b, t in
            for x in 0..<b.width where rnd(x, 97) % 3 != 0 {
                let head = (rnd(x, 98) + t * (1 + rnd(x, 99) % 2)) % n
                for k in 0..<8 { b.set(x, head - k, k == 0 ? RGB(200, 255, 200) : RGB(0, 230, 60).scaled(1 - Double(k) / 8)) }
            }
        }
    }
    static func starflight(_ s: DisplaySize) -> [Frame] {
        loop(s, 32, delay: 0.06) { b, t in
            for i in 0..<b.width * b.height / 18 {
                let p = Double((rnd(i, 101) + t) % 32) / 32, r = p * p * Double(b.width) * 0.6, w = Double(rnd(i, 102) % 360) * .pi / 180
                b.set(b.width / 2 + Int(cos(w) * r), b.height / 2 + Int(sin(w) * r), [RGB(255, 255, 255), RGB(170, 200, 255), RGB(255, 220, 170)][i % 3].scaled(0.4 + (p * 3).rounded(.down) / 5))
            }
        }
    }
    static func equalizer(_ s: DisplaySize) -> [Frame] {
        loop(s, 32, delay: 0.08) { b, t in
            for i in 0..<(b.width + 1) / 4 {
                let v = 0.5 + 0.2 * wave(t, 32, 2 + i % 3, Double(i)) + 0.18 * wave(t, 32, 5 - i % 2, Double(i * i)) + 0.1 * wave(t, 32, 7, Double(i) * 2)
                let h = max(1, Int(v * Double(b.height)))
                for y in 0..<h { let f = Double(y) / Double(b.height); fill(&b, i * 4..<i * 4 + 3, b.height - 1 - y..<b.height - y, f > 0.72 ? red : f > 0.48 ? gold : RGB(0, 210, 70)) }
            }
        }
    }
}
