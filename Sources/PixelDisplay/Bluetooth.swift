import CoreBluetooth
import SwiftUI

struct BLEError: LocalizedError {
    let errorDescription: String?
    var noReply = false
    init(_ s: String, noReply: Bool = false) { errorDescription = s; self.noReply = noReply }
}

@MainActor
final class DisplayLink: NSObject, ObservableObject {
    enum State: Equatable { case off(String), idle, scanning, connecting(String), connected(String) }
    struct Found: Identifiable { let id: UUID; let name: String; var rssi: Int }

    @Published private(set) var state: State = .off("Bluetooth wird gestartet … Falls macOS nach der Bluetooth-Erlaubnis fragt, bitte zustimmen.")
    @Published private(set) var found: [Found] = []
    @Published private(set) var detected: DisplaySize?
    @Published private(set) var deviceType: UInt8?
    @Published private(set) var firmware: String?
    @Published private(set) var busy: String?
    @Published private(set) var progress = 0.0
    @Published var message: (text: String, isError: Bool)?
    /// Vom Benutzer festgelegte Größe, hat Vorrang vor der erkannten.
    @Published var manualSize: DisplaySize? { didSet {
        UserDefaults.standard.set(manualSize.map { [$0.width, $0.height] }, forKey: "manualSize")
    } }

    var size: DisplaySize { manualSize ?? detected ?? DisplaySize(64, 16) }
    var isConnected: Bool { if case .connected = state { return true }; return false }

    /// Meldet, welcher Platz neu belegt wird, 0 für „Nur anzeigen“. Automatik-Modi beenden sich, wenn es sie betrifft.
    var onOccupy: ((Int) -> Void)?
    var onScreenChange: (() -> Void)?
    /// Was gerade zu sehen ist: nil für alle Plätze im Wechsel, 0 für einen nur angezeigten Inhalt, sonst ein einzelner Platz.
    private(set) var onScreen: Int? = UserDefaults.standard.object(forKey: "onScreen") as? Int { didSet {
        guard onScreen != oldValue else { return }
        UserDefaults.standard.set(onScreen, forKey: "onScreen")
        // Zurückgehaltene Aktualisierungen nachholen.
        DispatchQueue.main.async { self.onScreenChange?() }
    } }
    /// Ein Inhalt auf einem Platz wartet mit seiner Aktualisierung, solange etwas anderes zu sehen ist. Sonst würde er es verdrängen.
    func mayUpdate(slot: Int) -> Bool { slot == 0 || onScreen == nil || onScreen == slot }
    func occupy(_ slot: Int, screen: Int?) { onOccupy?(slot); onScreen = screen }
    /// Wartet unbegrenzt auf das zuletzt benutzte Display, statt nach 15 Sekunden aufzugeben.
    private var staysConnected: Bool { !keepers.isEmpty }
    private var keepers: Set<String> = []
    func keepConnected(for mode: String, _ on: Bool) { if on { keepers.insert(mode) } else { keepers.remove(mode) } }

    private var central: CBCentralManager!
    private var peripherals: [UUID: CBPeripheral] = [:]
    private var device: CBPeripheral?
    private var writeChar: CBCharacteristic?
    private var writeWaiter: CheckedContinuation<Void, Error>?
    private var lastReply: (acked: Bool, final: Bool) = (false, false)
    private var tail: Task<Void, Never>?
    private var wantsScan = false
    private var pendingPixels: [Int: RGB] = [:]
    private var pixelPump: Task<Void, Never>?

    override init() {
        super.init()
        if let a = UserDefaults.standard.array(forKey: "manualSize") as? [Int], a.count == 2 {
            manualSize = DisplaySize(a[0], a[1])
        }
        central = CBCentralManager(delegate: self, queue: .main)
    }

    // MARK: Verbindung

    func scan() {
        wantsScan = true
        guard central.state == .poweredOn, device == nil else { return }
        found = []
        state = .scanning
        central.scanForPeripherals(withServices: nil, options: [CBCentralManagerScanOptionAllowDuplicatesKey: true])
    }
    func stopScan() {
        wantsScan = false
        if central.state == .poweredOn { central.stopScan() }
        if state == .scanning { state = .idle }
    }
    func connect(_ id: UUID) {
        guard device == nil, let p = peripherals[id] ?? central.retrievePeripherals(withIdentifiers: [id]).first else { return }
        stopScan()
        peripherals[id] = p
        device = p
        p.delegate = self
        state = .connecting(p.name ?? "Display")
        central.connect(p)
        Task {
            try? await Task.sleep(for: .seconds(15))
            if !staysConnected, device === p, case .connecting = state {
                message = (tr("Keine Verbindung. Ist das Display eingeschaltet und die iPhone-App geschlossen?"), true)
                disconnect(forget: false)
            }
        }
    }
    func disconnect(forget: Bool = true) {
        if forget { UserDefaults.standard.removeObject(forKey: "lastDevice") }
        if let d = device { central.cancelPeripheralConnection(d) }
        cleanup()
    }
    private func reconnect() {
        guard staysConnected else { return }
        Task {
            try? await Task.sleep(for: .seconds(3))
            if staysConnected, central.state == .poweredOn, device == nil,
               let id = UserDefaults.standard.string(forKey: "lastDevice").flatMap(UUID.init) { connect(id) }
        }
    }
    private func cleanup() {
        device = nil; writeChar = nil; detected = nil; firmware = nil; deviceType = nil
        pendingPixels = [:]
        finishWrite(.failure(BLEError(tr("Verbindung getrennt"))))
        if central.state == .poweredOn { state = .idle }
        if wantsScan { scan() }
    }

    // MARK: Senden

    /// Reiht einen Befehl ein und zeigt Fortschritt und Ergebnis an.
    /// `done` läuft nur nach Bestätigung und bekommt die Kennung des Displays.
    func send(_ title: String, _ command: Command, fromMode: Bool = false, done: ((String) -> Void)? = nil) {
        guard isConnected, let id = device?.identifier.uuidString else { message = (tr("Kein Display verbunden"), true); return }
        if !fromMode { occupy(0, screen: 0) }
        Task {
            do { try await perform(command, title: title); message = (tr("{0}: erledigt", tr(title)), false); done?(id) }
            catch { message = ("\(tr(title)): \(error.localizedDescription)", true) }
        }
    }

    /// Sendet einen Inhalt und merkt ihn sich als Vorschau, falls er auf einen Speicherplatz geht.
    func send(_ title: String, _ command: Command, slot: Int, preview: @escaping @autoclosure () -> [Frame],
              fromMode: Bool = false, done: (() -> Void)? = nil) {
        if !fromMode, isConnected { occupy(slot, screen: slot > 0 ? nil : 0) }
        send(title, command, fromMode: true) {
            Models.shared.slots.stored(slot, title: title, frames: slot > 0 ? preview() : [], windows: command.windows, on: $0)
            done?()
        }
    }

    /// Wie `send`, wartet aber auf die Bestätigung und liefert die Kennung des Displays.
    func deliver(_ title: String, _ command: Command) async throws -> String {
        guard isConnected, let id = device?.identifier.uuidString else { throw BLEError(tr("Kein Display verbunden")) }
        try await perform(command, title: title)
        return id
    }

    /// Zeigt alle belegten Plätze im Wechsel. Das Display macht das von selbst, wenn es einen leeren Platz zeigen soll.
    func showAll() {
        let slots = Models.shared.slots
        occupy(0, screen: nil)
        if slots.hasContent { send(tr("Alle Plätze im Wechsel"), .showSlot(slots.emptySlot), fromMode: true) }
        else { send(tr("Anzeige leeren"), .png(PixelBuffer(size: size).png), fromMode: true) }
    }

    /// Befehle laufen streng nacheinander, denn Quittungen lassen sich keinem Befehl zuordnen.
    private func perform(_ command: Command, title: String?) async throws {
        let previous = tail
        let job = Task { () throws -> Void in
            await previous?.value
            if let title { busy = tr(title); progress = 0 }
            defer { if title != nil { busy = nil } }
            do { try await transmit(command) }
            catch let e as BLEError where e.noReply && command.ack == .eachAndFinal {
                // Bleibt die Quittung für einen Inhalt aus, einmal wiederholen.
                try await transmit(command)
            }
        }
        tail = Task { _ = try? await job.value }
        try await job.value
    }

    private func transmit(_ command: Command) async throws {
        guard let d = device, let c = writeChar else { throw BLEError(tr("Kein Display verbunden")) }
        let withResponse = c.properties.contains(.write)
        let chunk = min(244, max(20, d.maximumWriteValueLength(for: .withoutResponse)))
        let total = Double(command.windows.reduce(0) { $0 + $1.count })
        var sent = 0.0
        for (i, window) in command.windows.enumerated() {
            lastReply = (false, false)
            for pos in stride(from: 0, to: window.count, by: chunk) {
                guard device === d else { throw BLEError(tr("Verbindung getrennt")) }
                let part = window.subdata(in: pos..<min(pos + chunk, window.count))
                if withResponse { try await write(part, d, c) }
                else {
                    while !d.canSendWriteWithoutResponse, device === d { try await Task.sleep(for: .milliseconds(5)) }
                    d.writeValue(part, for: c, type: .withoutResponse)
                }
                sent += Double(part.count)
                if total > 2000 { progress = sent / total }
            }
            if command.ack == .none { continue }
            let needsFinal = command.ack == .eachAndFinal && i == command.windows.count - 1
            let deadline = Date().addingTimeInterval(10)
            while !(needsFinal ? lastReply.final : lastReply.acked) {
                guard device === d else { throw BLEError(tr("Verbindung getrennt")) }
                guard Date() < deadline else { throw BLEError(tr("Das Display antwortet nicht. Falls das so bleibt, kurz vom Strom trennen und neu verbinden."), noReply: true) }
                try await Task.sleep(for: .milliseconds(5))
            }
        }
    }

    private func write(_ data: Data, _ d: CBPeripheral, _ c: CBCharacteristic) async throws {
        let timeout = Task {
            try await Task.sleep(for: .seconds(8))
            finishWrite(.failure(BLEError(tr("Zeitüberschreitung beim Senden"))))
        }
        defer { timeout.cancel() }
        try await withCheckedThrowingContinuation { k in
            writeWaiter = k
            d.writeValue(data, for: c, type: .withResponse)
        }
    }
    private func finishWrite(_ r: Result<Void, Error>) {
        let w = writeWaiter; writeWaiter = nil
        w?.resume(with: r)
    }

    /// Live-Zeichnen: mehrfach geänderte Pixel werden zusammengefasst, damit sich nichts aufstaut.
    func sendPixels(_ changes: [Int: RGB], width: Int) {
        guard isConnected else { return }
        pendingPixels.merge(changes) { $1 }
        guard pixelPump == nil else { return }
        pixelPump = Task {
            defer { pixelPump = nil }
            while let (i, color) = pendingPixels.popFirst() {
                do { try await perform(.pixel(x: i % width, y: i / width, color), title: nil) }
                catch { message = ("\(tr("Live-Zeichnen")): \(error.localizedDescription)", true); pendingPixels = [:] }
            }
        }
    }

    // MARK: Ereignisse

    private func ready(_ p: CBPeripheral) {
        guard case .connecting(let name) = state else { return }
        state = .connected(name)
        UserDefaults.standard.set(p.identifier.uuidString, forKey: "lastDevice")
        Models.shared.slots.select(p.identifier.uuidString)
        Task {
            // Fragt den Gerätetyp ab und stellt nebenbei die Uhr.
            try? await perform(.deviceInfo(), title: nil)
            try? await Task.sleep(for: .milliseconds(300))
            try? await perform(.firmwareInfo, title: nil)
            try? await Task.sleep(for: .seconds(3))
            if device === p, detected == nil, manualSize == nil {
                message = (tr("Displaygröße nicht erkannt. Bitte unter „Einstellungen“ auswählen."), true)
            }
        }
    }

    fileprivate func received(_ data: Data) {
        switch Reply.parse(data) {
        case .ack(let final): lastReply.acked = true; if final { lastReply.final = true }
        case .info(let type, let size): deviceType = type; detected = size
        case .firmware(let mcu, let radio): firmware = "\(mcu) / \(radio)"
        case .other: break
        }
    }
}

// Der Central läuft auf der Main-Queue, die Rückrufe kommen also bereits auf dem MainActor an.
extension DisplayLink: CBCentralManagerDelegate, CBPeripheralDelegate {
    nonisolated func centralManagerDidUpdateState(_ c: CBCentralManager) {
        MainActor.assumeIsolated {
            switch c.state {
            case .poweredOn:
                state = .idle
                if let s = UserDefaults.standard.string(forKey: "lastDevice"), let id = UUID(uuidString: s),
                   central.retrievePeripherals(withIdentifiers: [id]).first != nil { connect(id) }
                else if wantsScan { scan() }
            case .unauthorized:
                state = .off("Bluetooth ist nicht erlaubt (Systemeinstellungen › Datenschutz & Sicherheit › Bluetooth)")
            case .poweredOff:
                cleanup(); state = .off("Bluetooth ist ausgeschaltet")
            case .unsupported: state = .off("Dieser Mac unterstützt kein Bluetooth LE")
            default: state = .off("Bluetooth wird gestartet … Falls macOS nach der Bluetooth-Erlaubnis fragt, bitte zustimmen.")
            }
        }
    }
    nonisolated func centralManager(_ c: CBCentralManager, didDiscover p: CBPeripheral, advertisementData ad: [String: Any], rssi: NSNumber) {
        MainActor.assumeIsolated {
            guard let name = ad[CBAdvertisementDataLocalNameKey] as? String ?? p.name else { return }
            peripherals[p.identifier] = p
            if let i = found.firstIndex(where: { $0.id == p.identifier }) {
                if abs(found[i].rssi - rssi.intValue) > 5 { found[i].rssi = rssi.intValue }
            } else { found.append(Found(id: p.identifier, name: name, rssi: rssi.intValue)) }
        }
    }
    nonisolated func centralManager(_ c: CBCentralManager, didConnect p: CBPeripheral) {
        p.discoverServices(nil)
    }
    nonisolated func centralManager(_ c: CBCentralManager, didFailToConnect p: CBPeripheral, error: Error?) {
        MainActor.assumeIsolated {
            guard device === p else { return }
            message = (tr("Verbindung fehlgeschlagen: {0}", error?.localizedDescription ?? tr("unbekannt")), true); cleanup(); reconnect()
        }
    }
    nonisolated func centralManager(_ c: CBCentralManager, didDisconnectPeripheral p: CBPeripheral, error: Error?) {
        MainActor.assumeIsolated {
            guard device === p else { return }
            message = (tr("Verbindung zum Display getrennt"), true); cleanup(); reconnect()
        }
    }
    nonisolated func peripheral(_ p: CBPeripheral, didDiscoverServices error: Error?) {
        p.services?.forEach { p.discoverCharacteristics(nil, for: $0) }
    }
    nonisolated func peripheral(_ p: CBPeripheral, didDiscoverCharacteristicsFor s: CBService, error: Error?) {
        MainActor.assumeIsolated {
            guard device === p else { return }
            for c in s.characteristics ?? [] {
                if c.uuid == CBUUID(string: "FA02") { writeChar = c }
                if c.uuid == CBUUID(string: "FA03") { p.setNotifyValue(true, for: c) }
            }
            if p.services?.allSatisfy({ $0.characteristics != nil }) == true, writeChar == nil {
                message = (tr("Dieses Gerät ist kein iPixel-Display"), true); disconnect()
            }
        }
    }
    nonisolated func peripheral(_ p: CBPeripheral, didUpdateNotificationStateFor c: CBCharacteristic, error: Error?) {
        MainActor.assumeIsolated {
            guard device === p else { return }
            if let error { message = (tr("Rückkanal: {0}", error.localizedDescription), true); disconnect(forget: false) }
            else if writeChar != nil { ready(p) }
        }
    }
    nonisolated func peripheral(_ p: CBPeripheral, didUpdateValueFor c: CBCharacteristic, error: Error?) {
        MainActor.assumeIsolated { if device === p, let v = c.value { received(v) } }
    }
    nonisolated func peripheral(_ p: CBPeripheral, didWriteValueFor c: CBCharacteristic, error: Error?) {
        MainActor.assumeIsolated { if device === p { finishWrite(error.map { .failure($0) } ?? .success(())) } }
    }
}
