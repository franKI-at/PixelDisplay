import Combine
import SwiftUI

/// Lebt unabhängig vom Fenster, damit Verbindung und Claude-Anzeige auch bei geschlossenem Fenster weiterlaufen.
@MainActor
final class Models {
    static let shared = Models()
    let link = DisplayLink(), draw = DrawModel(), media = MediaModel(), claude = ClaudeModel(), slots = SlotStore(), countdown = CountdownModel(), events = CountdownStore()
    private var subscriptions: Set<AnyCancellable> = []

    private init() {
        // @Published meldet vor der Änderung, deshalb erst im nächsten Durchlauf reagieren.
        link.$state.map { if case .connected = $0 { return true }; return false }.removeDuplicates().dropFirst()
            .receive(on: DispatchQueue.main).sink { [claude, countdown] _ in claude.connectionChanged(); countdown.connectionChanged() }.store(in: &subscriptions)
        link.$detected.combineLatest(link.$manualSize).dropFirst()
            .receive(on: DispatchQueue.main).sink { [claude, countdown] _ in claude.show(); countdown.connectionChanged() }.store(in: &subscriptions)
        // Auf eigenen Plätzen laufen Claude-Anzeige und Countdown nebeneinander. Es endet nur, was überschrieben wird,
        // und „Nur anzeigen“ endet mit jedem anderen Inhalt.
        link.onOccupy = { [claude, countdown] slot in
            if claude.slot == 0 || claude.slot == slot { claude.setActive(false) }
            if countdown.slot == 0 || countdown.slot == slot { countdown.stop() }
        }
        link.onScreenChange = { [claude, countdown] in claude.show(); countdown.connectionChanged() }
        countdown.isReady = { [link, weak countdown] in link.isConnected && (link.detected ?? link.manualSize) != nil && link.mayUpdate(slot: countdown?.slot ?? 0) }
        countdown.onActiveChange = { [link] in link.keepConnected(for: "countdown", $0) }
        countdown.transmit = { [link] p, slot, done in
            let f = p.frames(link.size)
            link.send(p.displayName, .gif(GIF.encode(f), slot: slot), slot: slot, preview: f, fromMode: true, done: done)
        }
        countdown.find = { [events] id in (Preset.groups + [events.group]).flatMap(\.presets).first { $0.id == id } }
        events.onChange = { [countdown] in countdown.changed($0, $1) }
        countdown.resume()
        claude.attach(link)
    }
}

/// Symbol in der Menüleiste: Linksklick öffnet das Fenster, Rechtsklick das Menü.
@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    /// Kommt aus der SwiftUI-Umgebung, sobald das Fenster zum ersten Mal erscheint.
    static var openWindow: (() -> Void)?
    private var item: NSStatusItem!
    private weak var window: NSWindow?

    func applicationDidFinishLaunching(_ n: Notification) {
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        item.button?.image = NSImage(systemSymbolName: "square.grid.3x3.fill", accessibilityDescription: "Pixel Display")
        item.button?.toolTip = "Pixel Display"
        item.button?.target = self
        item.button?.action = #selector(clicked)
        item.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])
        for name in [NSWindow.didBecomeKeyNotification, NSWindow.didChangeOcclusionStateNotification] {
            NotificationCenter.default.addObserver(self, selector: #selector(windowAppeared), name: name, object: nil)
        }
        Updater.shared.onChange = { [weak self] in self?.updateChanged() }
        Updater.shared.start()
    }
    /// Ein Pfeil neben dem Symbol weist auf ein Update hin, auch wenn das Fenster geschlossen ist.
    private func updateChanged() {
        let r = Updater.shared.release
        item.length = r == nil ? NSStatusItem.squareLength : NSStatusItem.variableLength
        item.button?.imagePosition = .imageLeading
        item.button?.title = r == nil ? "" : "↓"
        item.button?.toolTip = "Pixel Display" + (r.map { " – " + tr("Version {0} ist da", $0.version) } ?? "")
    }
    func applicationShouldTerminateAfterLastWindowClosed(_ app: NSApplication) -> Bool { false }
    func applicationShouldHandleReopen(_ app: NSApplication, hasVisibleWindows: Bool) -> Bool {
        if !hasVisibleWindows { show() }
        return false
    }

    /// Nur ausdrückliches Beenden zählt: über das Menü oder als Apple Event (Dock, Abmelden, Neustart).
    /// Hilfsprogramme wie Vorssaint beenden Apps kurz nach dem Schließen des letzten Fensters, das wird abgelehnt.
    func applicationShouldTerminate(_ app: NSApplication) -> NSApplication.TerminateReply {
        if Self.quitting { return .terminateNow }
        guard let event = NSAppleEventManager.shared().currentAppleEvent else { return .terminateCancel }
        let sender = event.attributeDescriptor(forKeyword: AEKeyword(keySenderPIDAttr))?.int32Value
        let name = sender.flatMap { NSRunningApplication(processIdentifier: $0)?.bundleIdentifier }
        let justHidden = window?.isVisible == false && Date().timeIntervalSince(hiddenAt) < 10
        return justHidden && name != "com.apple.dock" && name != "com.apple.loginwindow" ? .terminateCancel : .terminateNow
    }
    private static var quitting = false
    private var hiddenAt = Date.distantPast
    static func quitApp() { quitting = true; NSApp.terminate(nil) }

    /// Der Schließen-Knopf (auch ⌘W) blendet das Fenster nur aus, so bleibt sein Zustand erhalten.
    @objc private func windowAppeared(_ n: Notification) {
        guard window == nil, let w = n.object as? NSWindow, w.canBecomeMain, !(w is NSPanel) else { return }
        window = w
        w.isRestorable = false
        w.standardWindowButton(.closeButton)?.target = self
        w.standardWindowButton(.closeButton)?.action = #selector(hide)
    }
    /// Ohne Fenster verschwindet die App auch aus dem Dock.
    @objc private func hide() {
        hiddenAt = Date()
        window?.orderOut(nil)
        NSApp.setActivationPolicy(.accessory)
    }
    @objc private func show() {
        NSApp.setActivationPolicy(.regular)
        if let window { window.makeKeyAndOrderFront(nil) } else { Self.openWindow?() }
        NSApp.activate()
    }
    @objc private func clicked() {
        let e = NSApp.currentEvent
        guard e?.type == .rightMouseUp || e?.modifierFlags.contains(.control) == true else { show(); return }
        // Nur für diesen Klick zuweisen, sonst öffnet auch der Linksklick das Menü.
        item.menu = menu()
        item.button?.performClick(nil)
        item.menu = nil
    }

    private func menu() -> NSMenu {
        let m = NSMenu(), link = Models.shared.link, claude = Models.shared.claude
        m.autoenablesItems = false
        func info(_ s: String) { m.addItem(withTitle: s, action: nil, keyEquivalent: "").isEnabled = false }
        func add(_ s: String, _ action: Selector) -> NSMenuItem {
            let i = m.addItem(withTitle: s, action: action, keyEquivalent: ""); i.target = self; return i
        }
        switch link.state {
        case .connected(let n): info(tr("Verbunden: {0}", n))
        case .connecting(let n): info(tr("Verbinde mit {0} …", n))
        default: info(tr("Kein Display verbunden"))
        }
        if let u = claude.usage {
            func p(_ v: Double?) -> String { v.map { "\(Int($0.rounded())) %" } ?? "–" }
            info(tr("Claude: 5 Std. {0} · Woche {1}", p(u.session), p(u.week)))
        }
        if let r = Updater.shared.release {
            m.addItem(.separator())
            add(tr("Version {0} installieren …", r.version), #selector(installUpdate)).isEnabled = Updater.shared.state != .installing
        }
        m.addItem(.separator())
        _ = add(tr("Pixel Display öffnen"), #selector(show))
        for page in Page.allCases {
            let i = add(tr(page.rawValue), #selector(openPage))
            i.representedObject = page.rawValue
            i.image = NSImage(systemSymbolName: page.icon, accessibilityDescription: nil)
        }
        m.addItem(.separator())
        let c = add(tr("Claude-Limits auf dem Display"), #selector(toggleClaude))
        c.state = claude.active ? .on : .off
        c.isEnabled = claude.active || link.isConnected
        m.addItem(.separator())
        _ = add(tr("Pixel Display beenden"), #selector(quit))
        return m
    }
    @objc private func openPage(_ i: NSMenuItem) {
        UserDefaults.standard.set(i.representedObject as? String, forKey: "page")
        show()
    }
    @objc private func toggleClaude() {
        let claude = Models.shared.claude
        if claude.active { claude.turnOff() }
        else if claude.overwritesUnknown { UserDefaults.standard.set(Page.claude.rawValue, forKey: "page"); show() } // dort kommt die Rückfrage
        else { claude.turnOn() }
    }
    /// Mit Fenster, damit Fortschritt und Fehler zu sehen sind.
    @objc private func installUpdate() { show(); Updater.shared.install() }
    @objc private func quit() { Self.quitApp() }
}
