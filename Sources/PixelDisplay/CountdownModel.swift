import Foundation
import Combine

/// Sendet ein täglich wechselndes Motiv neu, sobald ein neuer Tag beginnt. Klappt das gerade nicht
/// (Ruhezustand, Display getrennt, keine Bestätigung), wird es nachgeholt.
@MainActor
final class CountdownModel: ObservableObject {
    @Published private(set) var preset: Preset?
    /// Von außen gesetzt, so bleibt der Ablauf ohne Display testbar.
    var isReady: () -> Bool = { false }
    var transmit: (Preset, Int, @escaping () -> Void) -> Void = { _, _, _ in }
    var onActiveChange: (Bool) -> Void = { _ in }
    var find: (String) -> Preset? = { id in Preset.groups.flatMap(\.presets).first { $0.id == id } }
    var now: () -> Date = { Date() }

    private let store: UserDefaults
    private(set) var slot = 0
    /// Der Tag, den das Display zuletzt bestätigt hat.
    private var shownDay: String?
    private var lastTry = Date.distantPast
    private var loop: Task<Void, Never>?
    private var activity: NSObjectProtocol?

    init(store: UserDefaults = .standard) { self.store = store }

    /// Setzt nach einem Neustart der App den laufenden Countdown fort.
    func resume() {
        guard let id = store.string(forKey: "countdownPreset"),
              let p = find(id), p.daily else { return }
        shownDay = store.string(forKey: "countdownDay")
        run(p, slot: store.integer(forKey: "countdownSlot"))
    }
    func start(_ p: Preset, slot: Int) {
        shownDay = nil; lastTry = .distantPast
        store.removeObject(forKey: "countdownDay")
        run(p, slot: slot)
    }
    func stop() {
        guard preset != nil else { return }
        preset = nil
        store.removeObject(forKey: "countdownPreset")
        loop?.cancel(); loop = nil
        if let a = activity { ProcessInfo.processInfo.endActivity(a); activity = nil }
        onActiveChange(false)
    }
    /// Liegt der laufende Countdown auf diesem Speicherplatz?
    func runs(onSlot n: Int) -> Bool { preset != nil && slot == n }
    /// Der Inhalt ist auf einen anderen Speicherplatz umgezogen.
    func moved(from: Int, to: Int) {
        guard runs(onSlot: from) else { return }
        slot = to; store.set(to, forKey: "countdownSlot")
    }
    /// Nach dem Bearbeiten oder Löschen eines eigenen Countdowns.
    func changed(_ id: String, _ p: Preset?) {
        guard preset?.id == id else { return }
        if let p { preset = p; redraw() } else { stop() }
    }
    func redraw() { shownDay = nil; lastTry = .distantPast; update() }
    func connectionChanged() { lastTry = .distantPast; update() }

    private func run(_ p: Preset, slot: Int) {
        preset = p; self.slot = slot
        store.set(p.id, forKey: "countdownPreset"); store.set(slot, forKey: "countdownSlot")
        // Ohne das würde macOS die Prüfung im Hintergrund drosseln.
        if activity == nil { activity = ProcessInfo.processInfo.beginActivity(options: .userInitiatedAllowingIdleSystemSleep, reason: "Countdown") }
        onActiveChange(true)
        loop?.cancel()
        loop = Task {
            while !Task.isCancelled { update(); try? await Task.sleep(for: .seconds(60)) }
        }
    }
    /// Sendet nur, wenn der bestätigte Tag nicht der heutige ist, und höchstens einmal je Minute.
    func update() {
        let date = now(), c = Calendar.current.dateComponents([.year, .month, .day], from: date)
        let today = "\(c.year!)-\(c.month!)-\(c.day!)"
        guard let p = preset, shownDay != today, isReady(), abs(date.timeIntervalSince(lastTry)) > 50 else { return }
        lastTry = date
        transmit(p, slot) { [weak self] in
            guard let self, self.preset?.id == p.id else { return }
            self.shownDay = today; self.store.set(today, forKey: "countdownDay")
        }
    }
}
