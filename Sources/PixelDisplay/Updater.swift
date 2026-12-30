import AppKit
import Security
import SwiftUI

/// Sucht auf GitHub nach einer neueren Version, lädt sie, prüft sie und tauscht die App aus.
@MainActor
final class Updater: ObservableObject {
    static let shared = Updater()
    enum State: Equatable { case idle, checking, current, installing, failed(String) }
    @Published private(set) var state = State.idle
    @Published private(set) var release: Release? { didSet { onChange?() } }
    @Published var automatic = UserDefaults.standard.object(forKey: "updateCheck") as? Bool ?? true {
        didSet { UserDefaults.standard.set(automatic, forKey: "updateCheck"); if automatic { checkIfDue() } }
    }
    /// Damit das Symbol in der Menüleiste den Hinweis zeigt.
    var onChange: (() -> Void)?
    private var timer: Timer?
    private struct Failure: LocalizedError { let errorDescription: String? }

    nonisolated static let installed = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0"
    static let page = URL(string: "https://github.com/franKI-at/PixelDisplay/releases/latest")!
    #if UPDATE_TEST
    private static let feed = URL(string: ProcessInfo.processInfo.environment["UPDATE_FEED"]!)!
    private static let key = ProcessInfo.processInfo.environment["UPDATE_KEY"]!
    #else
    private static let feed = URL(string: "https://api.github.com/repos/franKI-at/PixelDisplay/releases/latest")!
    private static let key = Release.publicKey
    #endif
    /// Nur dort ersetzen, wo die App dauerhaft liegt, nicht im Installationsfenster oder im Ordner „Downloads“.
    static let canInstall = Bundle.main.bundlePath.contains("/Applications/")

    func start() {
        DispatchQueue.main.asyncAfter(deadline: .now() + 5) { self.checkIfDue() }
        timer = .scheduledTimer(withTimeInterval: 3600, repeats: true) { _ in Task { @MainActor in Updater.shared.checkIfDue() } }
    }
    private func checkIfDue() {
        let last = UserDefaults.standard.object(forKey: "updateChecked") as? Date ?? .distantPast
        guard automatic, release == nil, abs(last.timeIntervalSinceNow) > 24 * 3600 else { return }
        check(quietly: true)
    }

    /// Ohne Auftrag bleibt ein Fehler still, etwa wenn gerade kein Internet da ist.
    func check(quietly: Bool = false) {
        guard state != .checking, state != .installing else { return }
        state = .checking
        Task {
            do {
                let found = try await latest()
                UserDefaults.standard.set(Date(), forKey: "updateChecked")
                release = found
                state = found == nil ? .current : .idle
                #if UPDATE_TEST
                if ProcessInfo.processInfo.environment["UPDATE_AUTO"] != nil { install() }
                #endif
            } catch {
                state = quietly ? .idle : .failed(error.localizedDescription)
            }
        }
    }
    private func latest() async throws -> Release? {
        guard let r = Release(json: try await load(Self.feed)) else {
            throw Failure(errorDescription: tr("Die Antwort von GitHub enthält kein Update, das die App selbst installieren kann."))
        }
        return Release.isNewer(r.version, than: Self.installed) ? r : nil
    }
    private func load(_ url: URL) async throws -> Data {
        var q = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 30)
        q.setValue("PixelDisplay", forHTTPHeaderField: "User-Agent")
        let (data, answer) = try await URLSession.shared.data(for: q)
        if let code = (answer as? HTTPURLResponse)?.statusCode, code != 200 {
            throw Failure(errorDescription: tr("GitHub antwortet mit Fehler {0}. Versuche es später noch einmal.", code))
        }
        return data
    }

    func install() {
        guard let release, state != .installing else { return }
        guard Self.canInstall else { NSWorkspace.shared.open(release.page); return }
        if Models.shared.draw.canUndo {
            let ask = NSAlert()
            ask.messageText = tr("Pixel Display neu starten?")
            ask.informativeText = tr("Deine Zeichnung geht beim Neustart verloren. Sichere sie vorher als PNG, wenn du sie behalten willst.")
            ask.addButton(withTitle: tr("Installieren und neu starten"))
            ask.addButton(withTitle: tr("Abbrechen"))
            guard ask.runModal() == .alertFirstButtonReturn else { return }
        }
        state = .installing
        Task {
            do {
                async let image = load(release.image), signature = load(release.signature)
                let data = try await image, sign = try await signature, key = Self.key, target = Bundle.main.bundleURL
                try await Task.detached { try Self.replace(target, with: data, signature: sign, key: key, version: release.version) }.value
                // Eine laufende Übertragung noch zu Ende bringen.
                for _ in 0..<40 where Models.shared.link.busy != nil { try? await Task.sleep(for: .milliseconds(250)) }
                try Self.relaunch(target)
                AppDelegate.quitApp()
            } catch {
                state = .failed(error.localizedDescription)
            }
        }
    }

    /// Prüft in dieser Reihenfolge: Unterschrift der Datei, Signatur der App, Name, Version, Prozessor und macOS. Erst dann wird getauscht.
    nonisolated private static func replace(_ target: URL, with image: Data, signature: Data, key: String, version: String) throws {
        let bad = Failure(errorDescription: tr("Das Update ist beschädigt oder stammt nicht vom Entwickler. Es wurde nicht installiert."))
        guard Release.isGenuine(image, signature: signature, key: key) else { throw bad }
        let fm = FileManager.default, temp = fm.temporaryDirectory.appendingPathComponent("PixelDisplay-" + UUID().uuidString)
        try fm.createDirectory(at: temp, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        defer { try? fm.removeItem(at: temp) }
        let file = temp.appendingPathComponent("update.dmg"), volume = temp.appendingPathComponent("volume")
        try image.write(to: file)
        guard hdiutil(["attach", "-quiet", "-nobrowse", "-readonly", "-noautoopen", "-mountpoint", volume.path, file.path]) else { throw bad }
        defer { if !hdiutil(["detach", "-quiet", volume.path]) { _ = hdiutil(["detach", "-quiet", "-force", volume.path]) } }

        let app = volume.appendingPathComponent("Pixel Display.app")
        var code: SecStaticCode?
        guard SecStaticCodeCreateWithPath(app as CFURL, [], &code) == errSecSuccess, let code,
              SecStaticCodeCheckValidity(code, SecCSFlags(rawValue: kSecCSCheckAllArchitectures | kSecCSStrictValidate), nil) == errSecSuccess,
              let b = Bundle(url: app), b.bundleIdentifier == Bundle.main.bundleIdentifier,
              b.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String == version, Release.isNewer(version, than: installed) else { throw bad }
        #if arch(arm64)
        let processor = NSBundleExecutableArchitectureARM64
        #else
        let processor = NSBundleExecutableArchitectureX86_64
        #endif
        let needs = (b.object(forInfoDictionaryKey: "LSMinimumSystemVersion") as? String ?? "0").split(separator: ".").map { Int($0) ?? 0 } + [0, 0, 0]
        guard b.executableArchitectures?.contains(NSNumber(value: processor)) == true,
              ProcessInfo.processInfo.isOperatingSystemAtLeast(.init(majorVersion: needs[0], minorVersion: needs[1], patchVersion: needs[2])) else {
            throw Failure(errorDescription: tr("Version {0} läuft nicht auf diesem Mac.", version))
        }
        try Installer.copy(app, to: target)
    }
    nonisolated private static func hdiutil(_ args: [String]) -> Bool {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/hdiutil")
        p.arguments = args
        p.standardInput = FileHandle.nullDevice; p.standardOutput = FileHandle.nullDevice; p.standardError = FileHandle.nullDevice
        guard (try? p.run()) != nil else { return false }
        p.waitUntilExit()
        return p.terminationStatus == 0
    }
    /// Die neue App startet erst, wenn diese beendet ist: Das Display lässt nur eine Verbindung zu.
    private static func relaunch(_ target: URL) throws {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/sh")
        p.arguments = ["-c", #"n=0; while kill -0 "$0" 2>/dev/null && [ $n -lt 150 ]; do sleep 0.2; n=$((n+1)); done; exec /usr/bin/open "$1""#, "\(ProcessInfo.processInfo.processIdentifier)", target.path]
        p.standardInput = FileHandle.nullDevice; p.standardOutput = FileHandle.nullDevice; p.standardError = FileHandle.nullDevice
        try p.run()
    }
}

/// Knopf zum Installieren, solange die App an ihrem Platz liegt, sonst zur Seite mit dem Download.
struct InstallButton: View {
    @ObservedObject private var updater = Updater.shared
    var body: some View {
        if updater.state == .installing {
            HStack(spacing: 8) { ProgressView().controlSize(.small); Text(tr("Update wird installiert …")).foregroundStyle(.secondary) }
        } else {
            Button(Updater.canInstall ? tr("Installieren und neu starten") : tr("Download öffnen …")) { updater.install() }.buttonStyle(.borderedProminent)
        }
    }
}

/// Hinweis oben im Fenster, auf jeder Seite.
struct UpdateBanner: View {
    @ObservedObject private var updater = Updater.shared
    var body: some View {
        if let r = updater.release {
            HStack(spacing: 10) {
                Image(systemName: "arrow.down.circle.fill").foregroundStyle(.tint)
                Text(tr("Version {0} ist da", r.version)).fontWeight(.medium).fixedSize()
                // Einzeilig: Wächst die Leiste nachträglich, schiebt macOS den Fensterinhalt nach oben hinaus.
                if case .failed(let why) = updater.state { Text(why).foregroundStyle(.orange).lineLimit(1).help(why) }
                else { Link(tr("Was ist neu?"), destination: r.page) }
                Spacer()
                InstallButton().fixedSize()
            }
            .frame(height: 24)
            .font(.callout).padding(.horizontal, 16).padding(.vertical, 8).background(.bar)
        }
    }
}

struct UpdateSection: View {
    @ObservedObject private var updater = Updater.shared
    var body: some View {
        Section(tr("Updates")) {
            LabeledContent {
                if updater.release != nil { InstallButton() }
                else if updater.state == .checking { ProgressView().controlSize(.small) }
                else { Button(tr("Jetzt suchen")) { updater.check() } }
            } label: {
                Text(updater.release.map { tr("Version {0} ist da", $0.version) } ?? tr("Installiert: Version {0}", Updater.installed))
                switch updater.state {
                case .current: Text(tr("Das ist die neueste Version."))
                case .failed(let why): Text(why).foregroundStyle(.orange)
                default: EmptyView()
                }
            }
            Toggle(isOn: $updater.automatic) {
                Text(tr("Automatisch nach Updates suchen"))
                Text(tr("Einmal am Tag bei GitHub. Installiert wird erst, wenn du zustimmst."))
            }
        }
    }
}
