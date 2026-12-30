import SwiftUI

/// Merkt sich je Display, was zuletzt auf welchen Speicherplatz gesendet wurde. Auslesen lässt das Protokoll die Plätze nicht.
@MainActor
final class SlotStore: ObservableObject {
    /// Ohne Bilddaten gilt der Platz als gelöscht.
    struct Entry: Codable { var title: String; var date: Date; var gif: Data? }

    @Published private(set) var entries: [String: [Int: Entry]] = [:]
    @Published private(set) var previews: [Int: [Frame]] = [:]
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
    func stored(_ n: Int, title: String, frames: [Frame], on id: String) {
        guard n > 0 else { return }
        set([n: Entry(title: title, date: Date(), gif: GIF.encode(frames))], on: id)
    }
    func deleted(_ slots: some Sequence<Int>, on id: String) {
        set(Dictionary(uniqueKeysWithValues: slots.map { ($0, Entry(title: "Leer", date: Date())) }), on: id)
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
                        Text(tr("Platz {0}", n)).monospacedDigit().frame(width: 60, alignment: .leading)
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
                        Button(tr("Anzeigen")) { link.send(tr("Platz {0}", n), .showSlot(n), fromMode: Models.shared.countdown.runs(onSlot: n)) }.disabled(!link.isConnected)
                        Button(tr("Löschen"), role: .destructive) { deleting = n }.disabled(!link.isConnected)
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
                // Nur das Löschen des eigenen Platzes beendet einen Countdown.
                link.send(tr("Platz {0} löschen", n), .deleteSlot(n), fromMode: !Models.shared.countdown.runs(onSlot: n)) { store.deleted([n], on: $0) }
            }
        }
    }
}
