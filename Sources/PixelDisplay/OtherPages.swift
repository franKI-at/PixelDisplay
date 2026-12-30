import ServiceManagement
import SwiftUI

struct ToolsPage: View {
    @EnvironmentObject var link: DisplayLink
    @AppStorage("clockStyle") private var style = 1
    @AppStorage("clockDate") private var showDate = true
    @AppStorage("clock24") private var h24 = true
    @AppStorage("scoreA") private var a = 0
    @AppStorage("scoreB") private var b = 0

    var body: some View {
        Form {
            Section(tr("Uhr")) {
                Picker(tr("Stil"), selection: $style) { ForEach(0..<9) { Text(tr("Stil {0}", $0 + 1)).tag($0) } }
                Toggle(tr("Datum anzeigen"), isOn: $showDate)
                Toggle(tr("24-Stunden-Format"), isOn: $h24)
                HStack {
                    Button(tr("Uhr anzeigen")) {
                        link.send("Uhrzeit stellen", .deviceInfo())
                        link.send("Uhr", .clock(style: style, showDate: showDate, h24: h24))
                    }.buttonStyle(.borderedProminent)
                    Button(tr("Nur Uhrzeit stellen")) { link.send("Uhrzeit stellen", .deviceInfo(), fromMode: true) }
                }
            }
            Section(tr("Stoppuhr")) {
                HStack {
                    Button(tr("Start"), systemImage: "play.fill") { link.send("Stoppuhr", .stopwatch(1)) }
                    Button(tr("Pause"), systemImage: "pause.fill") { link.send("Stoppuhr", .stopwatch(2)) }
                    Button(tr("Stopp"), systemImage: "stop.fill") { link.send("Stoppuhr", .stopwatch(0)) }
                }
            }
            Section(tr("Spielstand")) {
                Stepper(tr("Team {0}: {1}", 1, a), value: $a, in: 0...99)
                Stepper(tr("Team {0}: {1}", 2, b), value: $b, in: 0...99)
                HStack {
                    Button(tr("Spielstand anzeigen")) { link.send("Spielstand", .scores(a, b)) }
                    Button(tr("Zurücksetzen")) { a = 0; b = 0 }
                }
            }
        }
        .formStyle(.grouped).disabled(!link.isConnected)
        .overlay(alignment: .bottom) { NotConnectedHint() }
    }
}

struct SettingsPage: View {
    @EnvironmentObject var link: DisplayLink
    @AppStorage("brightness") private var brightness = 60.0
    @AppStorage("orientation") private var orientation = 0
    @ViewState private var confirmClear = false
    var body: some View {
        Form {
            LanguageSection()
            Section(tr("Display")) {
                LabeledContent(tr("Anzeige")) {
                    Button(tr("Einschalten")) { link.send("Einschalten", .power(true), fromMode: true) }
                    Button(tr("Ausschalten")) { link.send("Ausschalten", .power(false), fromMode: true) }
                }
                LabeledContent(tr("Helligkeit")) {
                    Slider(value: $brightness, in: 1...100) { editing in
                        if !editing { link.send("Helligkeit", .brightness(Int(brightness)), fromMode: true) }
                    }
                    Text("\(Int(brightness)) %").monospacedDigit().frame(width: 50)
                }
                Picker(tr("Ausrichtung"), selection: $orientation) { ForEach(0..<4) { Text(tr("Position {0}", $0 + 1)).tag($0) } }
                    .onChange(of: orientation) { link.send("Ausrichtung", .orientation(orientation), fromMode: true) }
            }.disabled(!link.isConnected)
            Section {
                Picker(tr("Displaygröße"), selection: $link.manualSize) {
                    Text(tr("Automatisch erkennen")).tag(DisplaySize?.none)
                    ForEach(DisplaySize.all, id: \.self) { Text($0.label).tag(DisplaySize?.some($0)) }
                }
                if link.isConnected {
                    LabeledContent(tr("Erkannt"), value: link.detected?.label ?? tr("unbekannt"))
                    if let t = link.deviceType { LabeledContent(tr("Gerätetyp"), value: "\(t)") }
                    if let f = link.firmware { LabeledContent(tr("Firmware"), value: f) }
                }
            } header: { Text(tr("Gerät")) } footer: {
                Text(tr("Ohne verbundenes Display nutzt die Vorschau 64 × 16."))
            }
            AutostartSection()
            Section(tr("Zurücksetzen")) {
                Button(tr("Display-Speicher löschen …"), role: .destructive) { confirmClear = true }.disabled(!link.isConnected)
            }
            UpdateSection()
            LegalSection()
        }
        .formStyle(.grouped)
        .confirmationDialog(tr("Gesamten Display-Speicher löschen?"), isPresented: $confirmClear) {
            Button(tr("Alles löschen"), role: .destructive) { (1..<11).forEach { link.occupy($0, screen: nil) }; link.send("Speicher löschen", .clearAll, fromMode: true) { Models.shared.slots.deleted(1..<11, on: $0) } }
        } message: { Text(tr("Alle gespeicherten Inhalte und Einstellungen im Display gehen verloren. Das lässt sich nicht rückgängig machen.")) }
    }
}

struct NotConnectedHint: View {
    @EnvironmentObject var link: DisplayLink
    var body: some View {
        if !link.isConnected {
            Text(tr("Verbinde zuerst oben rechts ein Display.")).padding(10).background(.regularMaterial, in: .capsule).padding()
        }
    }
}

/// Anmeldeobjekt über den Systemdienst. macOS führt den Zustand, darum wird er hier nur gelesen, nicht selbst gespeichert.
struct AutostartSection: View {
    @EnvironmentObject var link: DisplayLink
    @ViewState private var status = SMAppService.mainApp.status
    private var inApplications: Bool { Bundle.main.bundlePath.contains("/Applications/") }

    var body: some View {
        Section(tr("Autostart")) {
            Toggle(isOn: Binding { status == .enabled || status == .requiresApproval } set: { set($0) }) {
                Text(tr("Beim Anmelden automatisch starten"))
                if !inApplications {
                    Text(tr("Ziehe die App zuerst in den Ordner „Programme“ und öffne sie dort. Sonst findet macOS sie später eventuell nicht mehr."))
                }
            }
            if status == .requiresApproval {
                LabeledContent(tr("macOS wartet noch auf deine Erlaubnis.")) {
                    Button(tr("Systemeinstellungen öffnen")) { SMAppService.openSystemSettingsLoginItems() }
                }
            }
        }
        .onAppear { status = SMAppService.mainApp.status }
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            status = SMAppService.mainApp.status
        }
    }
    private func set(_ on: Bool) {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch {
            link.message = (tr("Autostart") + ": \(error.localizedDescription)", true)
        }
        status = SMAppService.mainApp.status
    }
}
