import SwiftUI

/// Fragt die Limits über Anthropics eigenen Befehl `claude -p "/usage"` ab. Das verbraucht keine Tokens,
/// und die Anmeldung bleibt bei Claude Code: Diese App liest keine Zugangsdaten.
enum ClaudeCLI {
    static func find() -> String? {
        let fm = FileManager.default, home = NSHomeDirectory()
        for p in ["\(home)/.local/bin/claude", "/opt/homebrew/bin/claude", "/usr/local/bin/claude"] where fm.isExecutableFile(atPath: p) { return p }
        // Die Claude-Desktop-App bringt den Befehl mit: claude-code/<Version>/<Prüfsumme>/claude.app
        let root = "\(home)/Library/Application Support/Claude/claude-code"
        func list(_ p: String) -> [String] { (try? fm.contentsOfDirectory(atPath: p)) ?? [] }
        for v in list(root).sorted(by: { $0.compare($1, options: .numeric) == .orderedDescending }) {
            for h in [""] + list("\(root)/\(v)") {
                let p = "\(root)/\(v)/\(h)/claude.app/Contents/MacOS/claude"
                if fm.isExecutableFile(atPath: p) { return p }
            }
        }
        return nil
    }

    static func run(_ path: String, _ args: [String]) async -> String {
        await withCheckedContinuation { k in
            DispatchQueue.global(qos: .utility).async {
                let p = Process(), out = Pipe()
                p.executableURL = URL(fileURLWithPath: path)
                p.arguments = args
                p.currentDirectoryURL = FileManager.default.temporaryDirectory
                p.environment = ["HOME": NSHomeDirectory(), "USER": NSUserName(), "PATH": "/usr/bin:/bin:/usr/sbin:/sbin", "LANG": "en_US.UTF-8"]
                p.standardInput = FileHandle.nullDevice
                p.standardOutput = out
                p.standardError = FileHandle.nullDevice
                guard (try? p.run()) != nil else { k.resume(returning: ""); return }
                let kill = DispatchWorkItem { p.terminate() }
                DispatchQueue.global().asyncAfter(deadline: .now() + 45, execute: kill)
                let data = out.fileHandleForReading.readDataToEndOfFile()
                p.waitUntilExit(); kill.cancel()
                k.resume(returning: String(decoding: data, as: UTF8.self))
            }
        }
    }
}

@MainActor
final class ClaudeModel: ObservableObject {
    enum Status: Equatable { case unknown, loading, ok, missing, loggedOut, failed }
    @Published private(set) var usage: ClaudeUsage?
    @Published private(set) var status = Status.unknown
    @Published private(set) var updated: Date?
    @Published private(set) var active = false
    @Published var minutes = UserDefaults.standard.object(forKey: "claudeMinutes") as? Int ?? 5 {
        didSet { UserDefaults.standard.set(minutes, forKey: "claudeMinutes"); if active { schedule() } }
    }
    /// Der belegte Speicherplatz, 0 für „allein anzeigen“.
    @Published private(set) var slot = UserDefaults.standard.integer(forKey: "claudeSlot") {
        didSet { UserDefaults.standard.set(slot, forKey: "claudeSlot") }
    }
    /// Ob die Limits mit den Speicherplätzen wechseln oder allein stehen. Lief die Anzeige schon vor 0.805, bleibt sie allein.
    @Published private(set) var rotates = UserDefaults.standard.object(forKey: "claudeRotates") as? Bool ?? !UserDefaults.standard.bool(forKey: "claudeActive") {
        didSet { UserDefaults.standard.set(rotates, forKey: "claudeRotates") }
    }
    private var slots: SlotStore { Models.shared.slots }
    private var isSending = false
    private var resumesRotation = false
    private weak var link: DisplayLink?
    private var loop: Task<Void, Never>?
    private var activity: NSObjectProtocol?
    private var shown: PixelBuffer?

    func attach(_ link: DisplayLink) {
        self.link = link
        if UserDefaults.standard.bool(forKey: "claudeActive") { setActive(true) }
    }
    func setActive(_ on: Bool) {
        guard on != active else { return }
        active = on; shown = nil
        UserDefaults.standard.set(on, forKey: "claudeActive")
        link?.keepConnected(for: "claude", on)
        if on {
            // Ohne das würde macOS die Aktualisierung im Hintergrund drosseln.
            activity = ProcessInfo.processInfo.beginActivity(options: .userInitiatedAllowingIdleSystemSleep, reason: "Claude-Anzeige")
            show(); schedule()
        } else {
            loop?.cancel(); loop = nil
            if let a = activity { ProcessInfo.processInfo.endActivity(a); activity = nil }
        }
    }
    /// Ob beim Einschalten ein Platz belegt würde, dessen Inhalt die App nicht kennt.
    var overwritesUnknown: Bool { rotates && slots.nextFree.map { slots[$0] == nil } ?? false }
    func turnOn() {
        guard !active, let link else { return }
        var n = 0
        if rotates {
            guard let free = slots.nextFree else { link.message = (tr("Alle 10 Speicherplätze sind belegt. Lösche zuerst einen."), true); return }
            n = free
        }
        rotates = rotates // festhalten, damit die Wahl einen Neustart übersteht
        resumesRotation = n > 0
        link.occupy(n, screen: n > 0 ? nil : 0)
        slot = n
        setActive(true)
    }
    /// Nimmt die Limits auch vom Display.
    func turnOff() {
        guard active, let link else { return }
        setActive(false)
        guard link.isConnected else { link.message = (tr("Das Display ist nicht verbunden und zeigt die Limits noch an."), true); return }
        if slot > 0 { slots.remove(slot) } else { link.showAll() }
    }
    func setRotates(_ on: Bool) {
        let wasActive = active
        if wasActive { turnOff() }
        rotates = on
        if wasActive, !overwritesUnknown { turnOn() }
    }
    func moved(from: Int, to: Int) { if active, slot == from { slot = to } }

    private func schedule() {
        loop?.cancel()
        loop = Task {
            while !Task.isCancelled {
                await refresh()
                // Direkt nach dem Anmelden fehlt oft noch das Netz, dann bald erneut versuchen.
                try? await Task.sleep(for: .seconds(status == .ok ? minutes * 60 : 60))
            }
        }
    }
    func refresh() async {
        guard status != .loading else { return }
        guard let cli = ClaudeCLI.find() else { status = .missing; return }
        status = .loading
        let json = await ClaudeCLI.run(cli, ["-p", "/usage", "--output-format", "json", "--no-session-persistence", "--strict-mcp-config"])
        let result = (try? JSONSerialization.jsonObject(with: Data(json.utf8))) as? [String: Any]
        if let u = ClaudeUsage(report: result?["result"] as? String ?? "") {
            usage = u; updated = Date(); status = .ok
            show()
        } else {
            let auth = await ClaudeCLI.run(cli, ["auth", "status"])
            let info = (try? JSONSerialization.jsonObject(with: Data(auth.utf8))) as? [String: Any]
            status = info?["loggedIn"] as? Bool == false ? .loggedOut : .failed
        }
    }
    /// Überträgt nur, wenn sich das Bild geändert hat.
    func show() {
        guard active, !isSending, let link, link.isConnected, link.mayUpdate(slot: slot), let u = usage, !slots.isMoving else { return }
        let image = u.image(size: link.size), n = slot, command = Command.png(image.png, slot: n)
        guard image != shown else { return }
        isSending = true
        Task {
            defer { isSending = false }
            do {
                let id = try await link.deliver("Claude-Limits", command)
                slots.stored(n, title: "Claude-Limits", frames: [Frame(image, delay: 1)], windows: command.windows, on: id)
                guard active, slot == n else { return }
                shown = image
                if resumesRotation { resumesRotation = false; link.showAll() }
            } catch { link.message = ("\(tr("Claude-Limits")): \(error.localizedDescription)", true) }
        }
    }
    /// Auf einem Platz bleibt das Bild auch ohne Verbindung gespeichert und muss nicht neu übertragen werden.
    func connectionChanged() {
        if slot == 0 || slots[slot]?.title != "Claude-Limits" { shown = nil }
        show()
    }

    /// Die Anmeldung läuft im Terminal, weil Claude Code dabei Rückfragen stellen kann.
    func login() {
        guard let cli = ClaudeCLI.find() else { status = .missing; return }
        let file = FileManager.default.temporaryDirectory.appendingPathComponent(tr("Claude anmelden") + ".command")
        let quoted = "'" + cli.replacingOccurrences(of: "'", with: "'\\''") + "'"
        do {
            try "#!/bin/zsh\ncd /tmp\n\(quoted) auth login --claudeai\necho\necho '\(tr("Fertig. Du kannst dieses Fenster schließen."))'\n".write(to: file, atomically: true, encoding: .utf8)
            try FileManager.default.setAttributes([.posixPermissions: 0o700], ofItemAtPath: file.path)
            NSWorkspace.shared.open(file)
        } catch { link?.message = (error.localizedDescription, true) }
    }
}

struct ClaudePage: View {
    @EnvironmentObject var link: DisplayLink
    @EnvironmentObject var model: ClaudeModel
    @ObservedObject private var slots = Models.shared.slots
    @ViewState private var confirming = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                MatrixView(buffer: (model.usage ?? .empty).image(size: link.size))
                switch model.status {
                case .loggedOut:
                    notice(tr("Einmalig bei Claude anmelden, damit die App deine Limits abfragen kann. Es öffnet sich ein Terminalfenster und danach dein Browser.")) {
                        Button(tr("Anmelden …")) { model.login() }.buttonStyle(.borderedProminent)
                        Button(tr("Ich bin angemeldet")) { Task { await model.refresh() } }
                    }
                case .missing:
                    notice(tr("Claude Code wurde auf diesem Mac nicht gefunden. Installiere die Claude-App oder Claude Code.")) {
                        Button(tr("Erneut suchen")) { Task { await model.refresh() } }
                    }
                case .failed:
                    notice(tr("Claude hat gerade keine Limits geliefert. Die App versucht es weiter.")) {
                        Button(tr("Erneut versuchen")) { Task { await model.refresh() } }
                    }
                default: EmptyView()
                }
                Form {
                    Toggle(isOn: Binding { model.active } set: { on in
                        if !on { model.turnOff() } else if model.overwritesUnknown { confirming = true } else { model.turnOn() }
                    }) {
                        Text(tr("Auf dem Display anzeigen"))
                        Text(model.active && model.slot > 0 ? tr("Liegt auf Platz {0}, aktualisiert sich von selbst und läuft nach einem Neustart weiter.", model.slot) : tr("Aktualisiert sich von selbst und läuft nach einem Neustart weiter."))
                    }.disabled(!link.isConnected && !model.active || slots.isMoving)
                    Toggle(isOn: Binding { model.rotates } set: { on in
                        let wasActive = model.active
                        model.setRotates(on)
                        if wasActive, !model.active, model.overwritesUnknown { confirming = true }
                    }) {
                        Text(tr("Im Wechsel mit den Speicherplätzen"))
                        Text(tr("Belegt den nächsten freien Platz. Ausgeschaltet stehen die Limits allein auf dem Display, bis du etwas anderes sendest."))
                    }.disabled(slots.isMoving || model.active && !link.isConnected)
                    Picker(tr("Aktualisieren"), selection: $model.minutes) {
                        ForEach([2, 5, 15, 30], id: \.self) { Text(tr("Alle {0} Minuten", $0)).tag($0) }
                    }
                    row(tr("5 Stunden"), model.usage?.session, model.usage?.sessionReset)
                    row(tr("Woche"), model.usage?.week, model.usage?.weekReset)
                    LabeledContent(tr("Stand")) {
                        if model.status == .loading { ProgressView().controlSize(.small) }
                        else if let d = model.updated { Text(d, format: .dateTime.hour().minute()) }
                        else { Text(tr("noch keine Daten")) }
                        Button(tr("Jetzt abfragen")) { Task { await model.refresh() } }.disabled(model.status == .loading)
                    }
                }.formStyle(.grouped).scrollDisabled(true).fixedSize(horizontal: false, vertical: true).padding(.horizontal, -20)
            }.padding(20)
        }
        .confirmationDialog(tr("Platz {0} überschreiben?", slots.nextFree ?? 0), isPresented: Binding { confirming } set: { confirming = $0 }) {
            Button(tr("Überschreiben")) { model.turnOn() }
        } message: {
            Text(tr("Die App weiß nicht, ob dort etwas gespeichert ist, zum Beispiel vom iPhone."))
        }
        .task { if model.usage == nil { await model.refresh() } }
    }
    private func row(_ title: String, _ value: Double?, _ reset: String?) -> some View {
        LabeledContent {
            Text(value.map { tr("{0} % verbraucht", Int($0.rounded())) } ?? "–").monospacedDigit()
        } label: {
            Text(title)
            if let reset { Text(tr("Beginnt neu: {0}", reset)) }
        }
    }
    private func notice<B: View>(_ text: String, @ViewBuilder _ buttons: () -> B) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(text).fixedSize(horizontal: false, vertical: true)
            HStack { buttons() }
        }.padding(14).frame(maxWidth: .infinity, alignment: .leading).background(.quaternary.opacity(0.5), in: .rect(cornerRadius: 10))
    }
}
