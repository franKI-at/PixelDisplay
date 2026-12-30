import Foundation

/// Übersetzungen. Schlüssel ist immer der deutsche Text aus dem Code, fehlt einer, erscheint er auf Deutsch.
public enum Localization {
    /// Oberfläche, aus `Resources/<Sprache>.lproj/Localizable.strings`.
    public static var interface: [String: String] = [:]
    /// Texte der Presets, aus `Display.strings`. „|“ trennt die Zeilen auf dem Display.
    public static var display: [String: String] = [:]

    public static func table(_ url: URL?) -> [String: String] {
        url.flatMap { try? Data(contentsOf: $0) }
            .flatMap { try? PropertyListSerialization.propertyList(from: $0, format: nil) } as? [String: String] ?? [:]
    }
    /// Erste gewünschte Sprache, die es gibt, sonst Englisch. „de-AT“ passt auch auf „de“.
    public static func match(_ wanted: [String], available: [String]) -> String {
        for w in wanted {
            if let exact = available.first(where: { $0.caseInsensitiveCompare(w) == .orderedSame }) { return exact }
            let base = w.split(whereSeparator: { $0 == "-" || $0 == "_" }).first.map { $0.lowercased() }
            if let a = available.first(where: { $0.lowercased() == base }) { return a }
        }
        return "en"
    }
}

/// Übersetzt einen Text der Oberfläche. {0}, {1} … stehen für die Werte.
public func tr(_ key: String, _ values: Any...) -> String {
    var s = Localization.interface[key] ?? key
    for (i, v) in values.enumerated() { s = s.replacingOccurrences(of: "{\(i)}", with: "\(v)") }
    return s
}

extension Preset {
    /// Text eines Motivs in der Sprache des Displays, je Zeile ein Eintrag.
    static func say(_ key: String, _ values: [String: Int] = [:]) -> [String] {
        var s = Localization.display[key] ?? key
        for (k, v) in values { s = s.replacingOccurrences(of: "{\(k)}", with: "\(v)") }
        return s.components(separatedBy: "|")
    }
}
