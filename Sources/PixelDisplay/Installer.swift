import AppKit
import SwiftUI

@main
enum Main {
    @MainActor static func main() {
        // Vor dem eigentlichen Start fragen, sonst wollte schon die Kopie im Installationsfenster Bluetooth benutzen.
        if Installer.finishedInstalling() { return }
        PixelDisplayApp.main()
    }
}

/// Bietet an, die App in den Ordner „Programme“ zu legen, und ersetzt dabei eine ältere Fassung.
@MainActor
enum Installer {
    private struct Failure: LocalizedError { let errorDescription: String? }
    private static let folder = URL(fileURLWithPath: "/Applications", isDirectory: true)

    /// `true`, wenn die installierte App übernommen hat und diese Kopie sich beenden soll.
    static func finishedInstalling() -> Bool {
        let source = Bundle.main.bundleURL
        guard source.pathExtension == "app", !source.path.contains("/Applications/"), !UserDefaults.standard.bool(forKey: "skipInstall") else { return false }
        _ = Language.shared // lädt die Übersetzung
        let target = folder.appendingPathComponent(source.lastPathComponent)
        let old = version(Bundle(url: target)), new = version(.main), exists = FileManager.default.fileExists(atPath: target.path)

        let app = NSApplication.shared
        app.setActivationPolicy(.regular)
        app.finishLaunching() // macht das Fenster auch für VoiceOver sichtbar
        app.activate(ignoringOtherApps: true)
        let ask = NSAlert()
        ask.messageText = exists ? tr("Pixel Display aktualisieren?") : tr("Pixel Display installieren?")
        ask.informativeText = exists
            ? tr("Installiert ist Version {0}, diese hier ist {1}. Die bisherige App kommt in den Papierkorb. Deine Einstellungen bleiben erhalten.", old, new)
            : tr("Die App wird in den Ordner „Programme“ gelegt und danach geöffnet.")
        ask.addButton(withTitle: exists ? tr("Jetzt aktualisieren") : tr("Installieren"))
        ask.addButton(withTitle: tr("Nur hier öffnen"))
        ask.addButton(withTitle: tr("Abbrechen"))
        switch ask.runModal() {
        case .alertFirstButtonReturn: break
        case .alertSecondButtonReturn:
            // Frisch starten, damit SwiftUI eine unbenutzte Umgebung vorfindet.
            return (try? open(source, arguments: ["-skipInstall", "YES"])) != nil
        default: return true
        }
        do {
            try quitRunning(except: source)
            try copy(source, to: target)
            try open(target)
            return true
        } catch {
            let alert = NSAlert()
            alert.alertStyle = .warning
            alert.messageText = tr("Die Installation hat nicht geklappt.")
            alert.informativeText = error.localizedDescription + "\n\n" + tr("Du kannst die App auch selbst in den Ordner „Programme“ ziehen.")
            alert.runModal()
            return true
        }
    }

    private static func version(_ b: Bundle?) -> String { b?.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "?" }

    /// Wartet länger als die zehn Sekunden, in denen die App nach dem Schließen des Fensters kein Beenden annimmt.
    private static func quitRunning(except source: URL) throws {
        func others() -> [NSRunningApplication] {
            NSRunningApplication.runningApplications(withBundleIdentifier: Bundle.main.bundleIdentifier ?? "").filter { $0 != .current && !$0.isTerminated }
        }
        for _ in 0..<15 {
            let running = others()
            if running.isEmpty { return }
            running.forEach { $0.terminate() }
            RunLoop.current.run(until: Date().addingTimeInterval(1))
        }
        if !others().isEmpty { throw Failure(errorDescription: tr("Pixel Display läuft noch. Bitte beende die App und versuche es noch einmal.")) }
    }

    /// Erst vollständig kopieren, dann tauschen: Bricht das Kopieren ab, bleibt die alte App unberührt.
    nonisolated static func copy(_ source: URL, to target: URL) throws {
        let fm = FileManager.default
        let temp = try fm.url(for: .itemReplacementDirectory, in: .userDomainMask, appropriateFor: target.deletingLastPathComponent(), create: true)
        defer { try? fm.removeItem(at: temp) }
        let fresh = temp.appendingPathComponent(target.lastPathComponent)
        try fm.copyItem(at: source, to: fresh)
        var trashed: NSURL?
        if fm.fileExists(atPath: target.path) { try fm.trashItem(at: target, resultingItemURL: &trashed) }
        do { try fm.moveItem(at: fresh, to: target) } catch {
            if let trashed { try? fm.moveItem(at: trashed as URL, to: target) }
            throw error
        }
    }

    private static func open(_ target: URL, arguments: [String] = []) throws {
        let options = NSWorkspace.OpenConfiguration()
        options.createsNewApplicationInstance = true
        options.arguments = arguments
        var result: Error?, done = false
        NSWorkspace.shared.openApplication(at: target, configuration: options) { _, e in
            DispatchQueue.main.async { result = e; done = true }
        }
        let limit = Date().addingTimeInterval(20)
        while !done && Date() < limit { RunLoop.current.run(until: Date().addingTimeInterval(0.1)) }
        if let result { throw result }
    }
}
