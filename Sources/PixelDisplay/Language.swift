import SwiftUI

/// Sprache der Oberfläche und, davon unabhängig, der Texte in den Presets.
@MainActor
final class Language: ObservableObject {
    static let shared = Language()
    /// Deutsch steckt im Code, alle anderen Sprachen bringt ein Ordner `<Sprache>.lproj` mit.
    let available: [String]
    /// Leer: wie macOS.
    @Published var choice = UserDefaults.standard.string(forKey: "language") ?? "" {
        didSet {
            UserDefaults.standard.set(choice, forKey: "language")
            // Danach richten sich beim nächsten Start auch die Menüs und Dialoge von macOS.
            if choice.isEmpty { UserDefaults.standard.removeObject(forKey: "AppleLanguages") }
            else { UserDefaults.standard.set([choice], forKey: "AppleLanguages") }
            apply()
        }
    }
    /// Leer: wie die App.
    @Published var displayChoice = UserDefaults.standard.string(forKey: "displayLanguage") ?? "" {
        didSet { UserDefaults.standard.set(displayChoice, forKey: "displayLanguage"); apply() }
    }
    @Published private(set) var code = "de"
    private var displayCode: String?

    private init() {
        available = Set(["de"] + Bundle.main.localizations.filter {
            Bundle.main.url(forResource: "Localizable", withExtension: "strings", subdirectory: nil, localization: $0) != nil
        }).sorted()
        apply()
    }
    /// Mit der Region des Macs, damit Datum und Uhrzeit ihr gewohntes Format behalten.
    var locale: Locale { Locale(identifier: Locale.current.region.map { "\(code)_\($0.identifier)" } ?? code) }
    static func name(_ code: String) -> String {
        Locale(identifier: code).localizedString(forIdentifier: code).map { $0.prefix(1).uppercased() + $0.dropFirst() } ?? code
    }

    private func apply() {
        let new = available.contains(choice) ? choice : Localization.match(Self.system, available: available)
        Localization.interface = Self.table("Localizable", new)
        code = new
        let display = available.contains(displayChoice) ? displayChoice : new
        Localization.display = Self.table("Display", display)
        defer { displayCode = display }
        if let displayCode, display != displayCode {
            // Ein laufender Countdown soll nicht bis Mitternacht in der alten Sprache bleiben.
            DispatchQueue.main.async { Models.shared.countdown.redraw() }
        }
    }
    /// Eine in macOS nur für diese App gewählte Sprache geht der allgemeinen vor.
    private static var system: [String] {
        let d = UserDefaults.standard
        for domain in [Bundle.main.bundleIdentifier ?? "", UserDefaults.globalDomain] {
            if let l = d.persistentDomain(forName: domain)?["AppleLanguages"] as? [String], !l.isEmpty { return l }
        }
        return Locale.preferredLanguages
    }
    private static func table(_ name: String, _ code: String) -> [String: String] {
        Localization.table(Bundle.main.url(forResource: name, withExtension: "strings", subdirectory: nil, localization: code))
    }
}

struct LanguageSection: View {
    @ObservedObject private var language = Language.shared
    var body: some View {
        Section {
            Picker(tr("App"), selection: $language.choice) {
                Text(tr("Automatisch (wie macOS)")).tag("")
                Divider()
                names
            }
            Picker(tr("Texte der Presets"), selection: $language.displayChoice) {
                Text(tr("Wie die App")).tag("")
                Divider()
                names
            }
        } header: { Text(tr("Sprache")) } footer: {
            Text(tr("Menüs und Dialoge, die von macOS stammen, wechseln erst nach einem Neustart der App."))
        }
    }
    private var names: some View { ForEach(language.available, id: \.self) { Text(verbatim: Language.name($0)).tag($0) } }
}
