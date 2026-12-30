import Foundation

/// Selbst angelegter Countdown, z. B. für Geburtstage oder den Urlaub.
public struct CustomCountdown: Codable, Identifiable, Equatable {
    public enum Icon: String, Codable, CaseIterable { case cake, gift, heart, star, palm, plane, none }

    public static let maxName = 30
    public var id = UUID()
    public var name = ""
    /// Als Kalendertag gespeichert, damit ein Wechsel der Zeitzone nichts verschiebt.
    public var year: Int, month: Int, day: Int
    public var yearly = true
    public var icon = Icon.cake

    public init(date: Date) {
        let c = Calendar.current.dateComponents([.year, .month, .day], from: date)
        year = c.year!; month = c.month!; day = c.day!
    }
    public var date: Date {
        get { Self.date(year, month, day) }
        set { let c = Self(date: newValue); year = c.year; month = c.month; day = c.day }
    }
    private static func date(_ y: Int, _ m: Int, _ d: Int) -> Date { Calendar.current.date(from: DateComponents(year: y, month: m, day: d))! }

    /// Tage bis zum Datum, bei jährlichen bis zur nächsten Wiederkehr. Negativ: schon vorbei.
    public func days(from today: Date = Date()) -> Int {
        let cal = Calendar.current, now = cal.startOfDay(for: today), y = cal.component(.year, from: now)
        var target = date
        if yearly { target = Self.date(y, month, day); if target < now { target = Self.date(y + 1, month, day) } }
        return cal.dateComponents([.day], from: now, to: cal.startOfDay(for: target)).day!
    }
    public var presetID: String { "countdown-\(id.uuidString)" }
    public var preset: Preset { Preset(id: presetID, frames: { frames($0) }, daily: true, title: name) }

    private static let colors: [Character: RGB] = ["r": Preset.red, "g": Preset.leaf, "b": Preset.brown, "y": Preset.gold, "p": Preset.pink, "w": RGB(235, 235, 245), "o": Preset.orange, "c": RGB(150, 180, 210)]
    private static let sprites: [Icon: [String]] = [
        .cake: [".....y.....", ".....o.....", ".....w.....", "..wwwwwww..", "..wpwpwpw..", "..bbbbbbb..", "wwwwwwwwwww", "wpwwpwpwwpw", "bbbbbbbbbbb", "bbbbbbbbbbb", "ccccccccccc"],
        .gift: ["..yy...yy..", ".y..y.y..y.", "..yyyyyyy..", "rrrrryrrrrr", "rrrrryrrrrr", "yyyyyyyyyyy", ".rrrryrrrr.", ".rrrryrrrr.", ".rrrryrrrr.", ".rrrryrrrr."],
        .heart: ["..rr...rr..", ".rrrr.rrrr.", "rrwrrrrrrrr", "rrrrrrrrrrr", "rrrrrrrrrrr", ".rrrrrrrrr.", "..rrrrrrr..", "...rrrrr...", "....rrr....", ".....r....."],
        .star: [".....y.....", ".....y.....", "....yyy....", "....yyy....", "yyyyyyyyyyy", ".yyyyyyyyy.", "..yyyyyyy..", "...yyyyy...", "..yyyyyyy..", "..yyy.yyy..", ".yy.....yy."],
        .palm: ["..ggg.ggg..", ".ggggggggg.", "gg..gbg..gg", "g...gb.g..g", "....b......", "....b......", "....b......", "...bb......", "...b.......", ".yyyyyyyyy.", "yyyyyyyyyyy"],
        .plane: ["....ww.....", "....www....", ".....www...", "w....www...", "ww...www...", "wwwwwwwwwww", "ww...www...", "w....www...", ".....www...", "....www....", "....ww....."],
    ]

    /// Oben der Name, der bei Überlänge durchläuft, darunter die Tage. Am Tag selbst regnet es Konfetti.
    public func frames(_ s: DisplaySize, today: Date = Date()) -> [Frame] {
        let n = days(from: today), sprite = Self.sprites[icon], block = min(64, s.width)
        let left = (s.width - block) / 2 + (sprite == nil ? 0 : 13), room = (s.width - block) / 2 + block - left
        let wording: [String]
        switch n {
        case 0: wording = Preset.say("heute!")
        case 1: wording = Preset.say("morgen")
        case 2...: wording = Preset.say("in {n} Tagen|{n} Tage", ["n": n])
        case -1: wording = Preset.say("gestern")
        default: wording = Preset.say("vor {n} Tagen|+{n} Tage", ["n": -n])
        }
        let line = wording.first { PixelFont.width($0) <= room } ?? wording.last!
        let nameWidth = PixelFont.width(name), scrolls = nameWidth > room
        // Zwei Pixel je Bild, das spart Daten. Der Umlauf ist ein Vielfaches von acht, damit auch das Symbol nahtlos wippt.
        let count = scrolls ? (nameWidth + 16 + 15) / 16 * 8 : n == 0 ? s.height * 2 : 32
        return Preset.loop(s, count) { b, t in
            let y = Preset.top(b)
            if n == 0 && !scrolls { Preset.confetti(&b, t, per: 40) }
            let color = n == 0 && t / 4 % 2 == 0 ? Preset.gold : .white
            if scrolls {
                for k in 0...1 { b.text(name, x: left - t * 2 + k * count * 2, y: y, color) }
                Preset.fill(&b, 0..<left, 0..<b.height, .black)
                Preset.fill(&b, left + room..<b.width, 0..<b.height, .black)
            } else { b.text(name, x: left + (room - nameWidth) / 2, y: y, color) }
            b.text(line, x: left + (room - PixelFont.width(line)) / 2, y: y + 9, n == 0 ? Preset.pink : Preset.gold)
            if let sprite { b.sprite(sprite, x: left - 13, y: y + 3 + [0, 0, 1, 1][t / 2 % 4], Self.colors) }
        }
    }
}
