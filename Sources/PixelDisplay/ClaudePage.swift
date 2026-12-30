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
    var onStart: () -> Void = {}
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
            onStart()
            // Ohne das würde macOS die Aktualisierung im Hintergrund drosseln.
            activity = ProcessInfo.processInfo.beginActivity(options: .userInitiatedAllowingIdleSystemSleep, reason: "Claude-Anzeige")
            show(); schedule()
        } else {
            loop?.cancel(); loop = nil
            if let a = activity { ProcessInfo.processInfo.endActivity(a); activity = nil }
        }
    }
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
        guard active, let link, link.isConnected, let u = usage else { return }
        let image = u.image(size: link.size)
        guard image != shown else { return }
        shown = image
        link.send("Claude-Limits", .png(image.png), fromMode: true)
    }
    func connectionChanged() { shown = nil; show() }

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
                    Toggle(isOn: Binding { model.active } set: { model.setActive($0) }) {
                        Text(tr("Auf dem Display anzeigen"))
                        Text(tr("Aktualisiert sich von selbst und läuft nach einem Neustart weiter. Endet, sobald du etwas anderes sendest."))
                    }.disabled(!link.isConnected && !model.active)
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
