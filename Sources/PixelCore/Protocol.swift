// iPixel-Bluetooth-Protokoll.
// Byte-Formate nach pypixelcolor (MIT, (c) 2025 Lucas Balmès),
// https://github.com/lucagoc/pypixelcolor
import Foundation

public struct DisplaySize: Hashable, Sendable {
    public let width: Int, height: Int
    public init(_ w: Int, _ h: Int) { width = w; height = h }
    public var label: String { "\(width) × \(height)" }
    /// Texthöhe, die das Display für seine eigene Textfunktion erwartet.
    public var charHeight: Int { height <= 20 ? 16 : height }

    public static let all: [DisplaySize] = Array(Set(byDeviceType.values))
        .sorted { ($0.height, $0.width) < ($1.height, $1.width) }

    static let byDeviceType: [UInt8: DisplaySize] = [
        128: .init(64, 64), 129: .init(32, 32), 130: .init(32, 16), 131: .init(64, 16),
        132: .init(96, 16), 133: .init(64, 20), 134: .init(128, 32), 135: .init(144, 16),
        136: .init(192, 16), 137: .init(48, 24), 138: .init(64, 32), 139: .init(96, 32),
        140: .init(128, 32), 141: .init(96, 32), 142: .init(160, 32), 143: .init(192, 32),
        144: .init(256, 32), 145: .init(320, 32), 146: .init(384, 32), 147: .init(448, 32),
    ]
}

/// Antworten, die das Display über den Notify-Kanal schickt.
public enum Reply: Equatable {
    case ack(final: Bool)
    /// size ist nil, wenn der Gerätetyp unbekannt ist.
    case info(type: UInt8, size: DisplaySize?)
    case firmware(mcu: String, radio: String)
    case other

    public static func parse(_ data: Data) -> Reply {
        let b = [UInt8](data)
        guard b.count >= 5 else { return .other }
        if b[0] == 5 {
            switch b[4] {
            case 0, 1: return .ack(final: false)
            case 3: return .ack(final: true)
            default: return .other
            }
        }
        if b[2] == 1, b[3] == 0x80 { return .info(type: b[4], size: DisplaySize.byDeviceType[b[4]]) }
        if b.count >= 8, b[2] == 5, b[3] == 0x80 {
            return .firmware(mcu: String(format: "%d.%02d", b[4], b[5]),
                             radio: String(format: "%d.%02d", b[6], b[7]))
        }
        return .other
    }
}

public struct Command {
    public enum Ack { case none, each, eachAndFinal }
    public let windows: [Data]
    public let ack: Ack
    init(_ bytes: [UInt8], ack: Ack = .each) { windows = [Data(bytes)]; self.ack = ack }
    init(windows: [Data]) { self.windows = windows; ack = .eachAndFinal }

    /// Derselbe Inhalt für einen anderen Speicherplatz. Die Platznummer steht in jedem Fenster an Stelle 14, die Prüfsumme gilt nur den Nutzdaten.
    public init?(content windows: [Data], slot: Int) {
        guard !windows.isEmpty, windows.allSatisfy({ $0.count > 15 }) else { return nil }
        self.init(windows: windows.map { var b = [UInt8]($0); b[14] = clamp(slot, 0, 255); return Data(b) })
    }

    public static func deviceInfo(_ date: Date = Date()) -> Command {
        let c = Calendar.current.dateComponents([.hour, .minute, .second], from: date)
        return Command([8, 0, 1, 0x80, UInt8(c.hour!), UInt8(c.minute!), UInt8(min(c.second!, 59)), 0], ack: .none)
    }
    public static let firmwareInfo = Command([4, 0, 5, 0x80], ack: .none)
    public static func power(_ on: Bool) -> Command { Command([5, 0, 7, 1, on ? 1 : 0]) }
    public static func brightness(_ v: Int) -> Command { Command([5, 0, 4, 0x80, clamp(v, 0, 100)]) }
    public static func orientation(_ v: Int) -> Command { Command([5, 0, 6, 0x80, clamp(v, 0, 3)]) }
    public static let clearAll = Command([4, 0, 3, 0x80])
    public static func showSlot(_ n: Int) -> Command { Command([7, 0, 8, 0x80, 1, 0, clamp(n, 0, 255)]) }
    public static func deleteSlot(_ n: Int) -> Command { Command([7, 0, 2, 1, 1, 0, clamp(n, 0, 255)]) }
    /// 0 = Stopp, 1 = Start, 2 = Pause
    public static func stopwatch(_ action: Int) -> Command { Command([5, 0, 9, 0x80, clamp(action, 0, 2)]) }
    public static func scores(_ a: Int, _ b: Int) -> Command {
        Command([8, 0, 0x0A, 0x80, clamp(a, 0, 99), 0, clamp(b, 0, 99), 0])
    }
    public static func drawMode(_ on: Bool) -> Command { Command([5, 0, 4, 1, on ? 1 : 0], ack: .none) }
    /// Koordinaten sind je ein Byte, darum nur für Displays bis 256 Pixel Breite.
    public static func pixel(x: Int, y: Int, _ c: RGB) -> Command {
        Command([10, 0, 5, 1, 0, c.r, c.g, c.b, clamp(x, 0, 255), clamp(y, 0, 255)], ack: .none)
    }
    public static func clock(style: Int, showDate: Bool, h24: Bool, date: Date = Date()) -> Command {
        let c = Calendar(identifier: .gregorian).dateComponents([.year, .month, .day, .weekday], from: date)
        let weekday = (c.weekday! + 5) % 7 + 1   // Montag = 1
        return Command([11, 0, 6, 1, clamp(style, 0, 8), h24 ? 1 : 0, showDate ? 1 : 0,
                        UInt8(c.year! % 100), UInt8(c.month!), UInt8(c.day!), UInt8(weekday)])
    }

    public static func png(_ file: Data, slot: Int = 0) -> Command { upload([2, 0], file, tail: [0, clamp(slot, 0, 255)]) }
    public static func gif(_ file: Data, slot: Int = 0) -> Command { upload([3, 0], file, tail: [2, clamp(slot, 0, 255)]) }

    public static func text(_ t: RenderedText, animation: Int, speed: Int, rainbow: Int,
                            color: RGB, background: RGB?, slot: Int = 0) -> Command {
        let items = animation == 2 ? t.items.reversed() : t.items
        var d = Data([UInt8(min(t.items.count, 255)), 0, 1, 1,
                      clamp(animation, 0, 8), clamp(speed, 0, 100), clamp(rainbow, 0, 9), color.r, color.g, color.b])
        if let b = background { d.append(contentsOf: [1, b.r, b.g, b.b]) } else { d.append(contentsOf: [0, 0, 0, 0]) }
        items.forEach { d.append($0) }
        return upload([0, 1], d, tail: [0, clamp(slot, 0, 255)])
    }

    /// Teilt Daten in 12-KB-Fenster: Länge, Typ, Folge-Flag, Gesamtgröße, CRC32, Ziel, Nutzdaten.
    static func upload(_ type: [UInt8], _ payload: Data, tail: [UInt8]) -> Command {
        let bytes = [UInt8](payload), size = 12 * 1024
        let total = le(UInt32(bytes.count), 4), crc = le(crc32(bytes), 4)
        return Command(windows: stride(from: 0, to: bytes.count, by: size).map { pos in
            let part = bytes[pos..<min(pos + size, bytes.count)]
            let frame = type + [pos == 0 ? 0 : 2] + total + crc + tail + part
            return Data(le(UInt32(frame.count + 2), 2) + frame)
        })
    }
}

func clamp(_ v: Int, _ lo: Int, _ hi: Int) -> UInt8 { UInt8(max(lo, min(hi, v))) }
func le(_ v: UInt32, _ n: Int) -> [UInt8] { (0..<n).map { UInt8(truncatingIfNeeded: v >> (8 * UInt32($0))) } }

private let crcTable: [UInt32] = (0..<256).map { i in
    (0..<8).reduce(UInt32(i)) { c, _ in c & 1 == 1 ? 0xEDB88320 ^ (c >> 1) : c >> 1 }
}
public func crc32(_ bytes: [UInt8]) -> UInt32 {
    ~bytes.reduce(0xFFFFFFFF) { crcTable[Int(($0 ^ UInt32($1)) & 0xFF)] ^ ($0 >> 8) }
}
