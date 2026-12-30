import SwiftUI

/// Rechtliche Angaben. Die Lizenztexte legt build.sh in die App.
struct LegalSection: View {
    @ViewState private var showLicenses = false

    var body: some View {
        Section(tr("Info und Rechtliches")) {
            LabeledContent(tr("Version"), value: Self.info("CFBundleShortVersionString"))
            LabeledContent(tr("Urheber"), value: Self.info("NSHumanReadableCopyright"))
            LabeledContent(tr("GitHub")) {
                Link("github.com/franKI-at", destination: URL(string: "https://github.com/franKI-at")!)
            }
            LabeledContent {
                Button(tr("Lizenztexte anzeigen")) { showLicenses = true }
            } label: {
                Text(tr("Lizenzen"))
                Text(tr("Pixel Display steht unter der MIT-Lizenz und wird ohne Gewähr bereitgestellt. Enthalten sind Teile von pypixelcolor (MIT, © 2025 Lucas Balmès) und Adafruit GFX (BSD, © 2012 Adafruit Industries)."))
            }
            note("Unabhängiges Projekt", "Pixel Display ist weder mit dem Hersteller der Displays oder von „iPixel Color“ noch mit Anthropic verbunden. Genannte Namen und Marken gehören ihren Inhabern und dienen nur der Beschreibung.")
            note("Datenschutz", "Die App sammelt keine Daten. Inhalte gehen per Bluetooth direkt an das Display, Einstellungen und Vorschauen bleiben auf diesem Mac. Das Internet brauchen nur zwei Funktionen: Die Suche nach Updates fragt GitHub, das dabei wie jede Website deine IP-Adresse sieht. Für die Claude-Limits startet die App Claude Code, das sie bei Anthropic abfragt.")
        }
        .sheet(isPresented: $showLicenses) { LicensesView() }
    }
    private func note(_ title: String, _ text: String) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(tr(title))
            Text(tr(text)).font(.subheadline).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
    }
    private static func info(_ key: String) -> String { Bundle.main.object(forInfoDictionaryKey: key) as? String ?? "–" }
}

struct LicensesView: View {
    @Environment(\.dismiss) private var dismiss
    private static let text = [("LICENSE", ""), ("THIRD_PARTY_LICENSES", "txt")].map { name, ext in
        Bundle.main.url(forResource: name, withExtension: ext).flatMap { try? String(contentsOf: $0, encoding: .utf8) } ?? "\(name): –"
    }.joined(separator: "\n\n")

    var body: some View {
        VStack(spacing: 0) {
            ScrollView {
                Text(Self.text).font(.system(.callout, design: .monospaced)).textSelection(.enabled)
                    .frame(maxWidth: .infinity, alignment: .leading).padding(20)
            }
            Divider()
            HStack { Spacer(); Button(tr("Fertig")) { dismiss() }.keyboardShortcut(.defaultAction) }.padding()
        }
        .frame(width: 680, height: 520)
    }
}
