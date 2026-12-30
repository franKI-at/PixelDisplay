import SwiftUI

/// Merkt sich je Display, was zuletzt auf welchen Speicherplatz gesendet wurde. Auslesen lässt das Protokoll die Plätze nicht.
@MainActor
final class SlotStore: ObservableObject {
    /// Ohne Bilddaten gilt der Platz als gelöscht.
    struct Entry: Codable {
        var title: String; var date: Date; var gif: Data?
        /// Die gesendeten Daten, damit der Inhalt unverändert umziehen kann. Fehlt bei Einträgen aus älteren Versionen.
        var windows: [Data]?
    }

    @Published private(set) var entries: [String: [Int: Entry]] = [:]
    @Published private(set) var previews: [Int: [Frame]] = [:]
    @Published private(set) var isMoving = false
    /// Bleibt nach dem Trennen erhalten, damit die Vorschau auch ohne Verbindung sichtbar ist.
    private(set) var display = UserDefaults.standard.string(forKey: "slotsDisplay") ?? ""
    private let file: URL

    init(file: URL = .applicationSupportDirectory.appending(path: "Pixel Display/Speicherplaetze.json")) {
        self.file = file
        if let d = try? Data(contentsOf: file) { entries = (try? JSONDecoder().decode([String: [Int: Entry]].self, from: d)) ?? [:] }
        decode()
    }
    subscript(_ n: Int) -> Entry? { entries[display]?[n] }

    func select(_ id: String) {
        guard id != display else { return }
        display = id
        UserDefaults.standard.set(id, forKey: "slotsDisplay")
        decode(); objectWillChange.send()
    }
    func stored(_ n: Int, title: String, frames: [Frame], windows: [Data], on id: String) {
        guard n > 0 else { return }
        set([n: Entry(title: title, date: Date(), gif: GIF.encode(frames), windows: windows)], on: id)
    }
    func deleted(_ slots: some Sequence<Int>, on id: String) {
        set(Dictionary(uniqueKeysWithValues: slots.map { ($0, Entry(title: "Leer", date: Date())) }), on: id)
    }

    var nextMove: (from: Int, to: Int)? { SlotGaps.nextMove((1..<11).map { n in self[n].map { $0.gif != nil } }) }

    var hasContent: Bool { (1..<11).contains { self[$0]?.gif != nil } }
    /// Ein sicher leerer Platz. Platz 11 bietet keine App zum Speichern an.
    var emptySlot: Int { (1..<11).first { self[$0].map { $0.gif == nil } ?? false } ?? 11 }
    /// Der nächste freie Platz ohne Lücke davor, oder nil, wenn alle belegt sind.
    var nextFree: Int? { (1..<11).first { self[$0]?.gif == nil } }

    /// Löscht einen Platz und lässt die folgenden aufrücken.
    func remove(_ n: Int) {
        let link = Models.shared.link
        // Endet nur, was auf diesem Platz läuft, ein nur angezeigter Inhalt bleibt.
        if Models.shared.countdown.runs(onSlot: n) { Models.shared.countdown.stop() }
        if Models.shared.claude.active, Models.shared.claude.slot == n { Models.shared.claude.setActive(false) }
        link.send(tr("Platz {0} löschen", n), .deleteSlot(n), fromMode: true) { [self] in
            deleted([n], on: $0)
            if nextMove != nil { closeGaps() }
            else if link.onScreen != 0 { link.showAll() }
        }
    }
    /// Lässt Inhalte in davorliegende Lücken aufrücken. Der alte Platz wird erst gelöscht, wenn der neue bestätigt ist.
    func closeGaps() {
        guard !isMoving, nextMove != nil else { return }
        let link = Models.shared.link, countdown = Models.shared.countdown, claude = Models.shared.claude
        let id = display
        isMoving = true
        Task {
            do {
                while display == id, let m = nextMove, let e = self[m.from], let gif = e.gif {
                    let title = tr("Platz {0} rückt auf", m.from)
                    let command = Command(content: e.windows ?? [], slot: m.to) ?? .gif(gif, slot: m.to)
                    set([m.to: e], on: try await link.deliver(title, command))
                    countdown.moved(from: m.from, to: m.to); claude.moved(from: m.from, to: m.to)
                    deleted([m.from], on: try await link.deliver(title, .deleteSlot(m.from)))
                }
                link.message = (tr("Lücken geschlossen"), false)
            } catch { link.message = (tr("Aufrücken abgebrochen: {0}", error.localizedDescription), true) }
            isMoving = false
            // Das Umziehen verdrängt einen nur angezeigten Inhalt.
            if countdown.preset != nil, countdown.slot == 0 { countdown.redraw() }
            else if claude.active, claude.slot == 0 { claude.connectionChanged() }
            else { link.showAll() }
        }
    }

    private func set(_ new: [Int: Entry], on id: String) {
        entries[id, default: [:]].merge(new) { $1 }
        if id == display { decode() }
        try? FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        try? JSONEncoder().encode(entries).write(to: file, options: .atomic)
    }
    private func decode() {
        previews = (entries[display] ?? [:]).compactMapValues { e in
            guard let media = e.gif.flatMap(SourceMedia.init(data:)) else { return nil }
            return media.frames.map { f in
                Frame(PixelBuffer(f.image, size: DisplaySize(f.image.width, f.image.height), mode: .stretch, smooth: false), delay: f.delay)
            }
        }
    }
}

struct SlotsPage: View {
    @EnvironmentObject var link: DisplayLink
    @ObservedObject private var store = Models.shared.slots
    @ViewState private var deleting: Int?
    var body: some View {
        Form {
            Section {
                ForEach(1..<11) { n in
                    HStack(spacing: 14) {
                        Text(tr("Platz {0}", n)).monospacedDigit().fixedSize().frame(minWidth: 60, alignment: .leading)
                        if let f = store.previews[n], !f.isEmpty {
                            PresetPreview(frames: f).frame(width: 230)
                        } else {
                            Text(store[n] == nil ? tr("Unbekannt") : tr("Leer")).foregroundStyle(.secondary)
                                .frame(width: 230, height: 50).background(.quaternary.opacity(0.5), in: .rect(cornerRadius: 10))
                        }
                        if let e = store[n], e.gif != nil {
                            VStack(alignment: .leading) {
                                Text(tr(e.title)).lineLimit(2)
                                Text(e.date, format: .dateTime.day().month().hour().minute()).font(.caption).foregroundStyle(.secondary)
                            }
                        }
                        Spacer(minLength: 0)
                        Button(tr("Anzeigen")) { link.occupy(0, screen: n); link.send(tr("Platz {0}", n), .showSlot(n), fromMode: true) }.disabled(!link.isConnected || store.isMoving)
                        Button(tr("Löschen"), role: .destructive) { deleting = n }.disabled(!link.isConnected || store.isMoving)
                    }
                }
                LabeledContent {
                    Button(tr("Alle im Wechsel zeigen")) { link.showAll() }.disabled(!link.isConnected || store.isMoving || !store.hasContent)
                } label: {
                    Text(tr("Das Display zeigt alle belegten Plätze nacheinander"))
                }
                if store.nextMove != nil {
                    LabeledContent {
                        Button(tr("Lücken schließen")) { store.closeGaps() }.disabled(!link.isConnected || store.isMoving)
                    } label: {
                        Text(tr("Zwischen den Plätzen ist eine Lücke"))
                        Text(tr("Die nachfolgenden Inhalte rücken auf."))
                    }
                }
            } footer: {
                Text(tr("Beim Senden wählst du unten links einen Platz. Der Inhalt bleibt dann im Display gespeichert, auch ohne Mac. Die Vorschau zeigt, was zuletzt von diesem Mac kam: Das Display lässt sich nicht auslesen, Änderungen vom iPhone erscheinen hier nicht."))
            }
        }
        .formStyle(.grouped)
        .overlay(alignment: .bottom) { NotConnectedHint() }
        .confirmationDialog(tr("Platz {0} auf dem Display löschen?", deleting ?? 0), isPresented: Binding { deleting != nil } set: { if !$0 { deleting = nil } },
                            presenting: deleting) { n in
            Button(tr("Löschen"), role: .destructive) {
                store.remove(n)
            }
        } message: { _ in
            Text(tr("Nachfolgende Inhalte rücken auf, soweit die App sie kennt."))
        }
    }
}
