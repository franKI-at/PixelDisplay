import Foundation

/// Auslastung der Claude-Limits in Prozent.
public struct ClaudeUsage: Equatable, Sendable {
    public var session: Double?, week: Double?
    public var sessionReset: String?, weekReset: String?

    /// Liest die Textausgabe von `claude -p "/usage"`, z. B. „Current session: 18% used · resets 11:50pm“.
    public init?(report: String) {
        let lines = report.components(separatedBy: .newlines).map { $0.trimmingCharacters(in: .whitespaces) }
        func find(_ label: String) -> (Double, String?)? {
            guard let i = lines.firstIndex(where: { $0.lowercased().hasPrefix(label) }) else { return nil }
            // Der Wert steht in derselben oder einer der nächsten zwei Zeilen, aber nie hinter dem nächsten Limit.
            var block = lines[i]
            for l in lines[(i + 1)...].prefix(2) { if l.lowercased().hasPrefix("current ") { break }; block += "\n" + l }
            guard let r = block.range(of: #"[0-9]+(\.[0-9]+)?(?=\s?% used)"#, options: .regularExpression),
                  let v = Double(block[r]) else { return nil }
            let reset = block.range(of: "resets ", options: .caseInsensitive).map { String(block[$0.upperBound...].prefix { $0 != "\n" }) }
            return (min(100, v), reset)
        }
        let s = find("current session"), w = find("current week (all models)") ?? find("current week")
        if s == nil && w == nil { return nil }
        session = s?.0; week = w?.0; sessionReset = s?.1; weekReset = w?.1
    }

    public static let empty = ClaudeUsage()
    private init() {}

    public static func color(_ percent: Double) -> RGB {
        percent >= 85 ? RGB(255, 30, 20) : percent >= 60 ? RGB(255, 170, 0) : RGB(0, 210, 80)
    }

    /// Zwei Zeilen: Kürzel, Balken, Prozent. Entworfen für 64 × 16, größere Displays skalieren ganzzahlig.
    public func image(size: DisplaySize) -> PixelBuffer {
        let k = max(1, min(size.width / 64, size.height / 16)), w = size.width / k
        var out = PixelBuffer(size: size)
        let top = (size.height - 16 * k) / 2
        for (i, row) in [("5h", session), ("1w", week)].enumerated() {
            let y = top + i * 9 * k, value = row.1
            out.text(row.0, x: 0, y: y, scale: k, RGB(217, 119, 87))
            let label = value.map { "\(Int($0.rounded()))%" } ?? "--"
            // Unter 64 Pixel Breite bleibt kein Platz für den Balken.
            out.text(label, x: size.width - PixelFont.width(label, scale: k), y: y, scale: k, value.map { _ in .white } ?? RGB(120, 120, 120))
            let x0 = 13, len = w - x0 - 25
            guard len >= 8 else { continue }
            let filled = value.map { $0 > 0 ? max(1, Int((Double(len) * $0 / 100).rounded())) : 0 } ?? 0
            for x in 0..<len { for dy in 1..<6 {
                let c = x < filled ? Self.color(value ?? 0) : RGB(28, 28, 34)
                for a in 0..<k { for b in 0..<k { out.set((x0 + x) * k + a, y + dy * k + b, c) } }
            } }
        }
        return out
    }
}
