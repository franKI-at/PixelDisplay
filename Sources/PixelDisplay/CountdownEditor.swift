import SwiftUI

/// Die selbst angelegten Countdowns.
@MainActor
final class CountdownStore: ObservableObject {
    static let groupID = "Eigene Countdowns"
    @Published private(set) var items: [CustomCountdown]
    private let store: UserDefaults
    /// Meldet Änderungen und Löschungen, damit ein laufender Countdown mitzieht.
    var onChange: (String, Preset?) -> Void = { _, _ in }

    init(store: UserDefaults = .standard) {
        self.store = store
        items = store.data(forKey: "customCountdowns").flatMap { try? JSONDecoder().decode([CustomCountdown].self, from: $0) } ?? []
    }
    var group: PresetGroup {
        PresetGroup(id: Self.groupID, icon: "calendar.badge.clock", season: [], presets: items.sorted { $0.sortKey < $1.sortKey }.map(\.preset))
    }
    func save(_ c: CustomCountdown) {
        if let i = items.firstIndex(where: { $0.id == c.id }) { items[i] = c } else { items.append(c) }
        persist(); onChange(c.presetID, c.preset)
    }
    func delete(_ c: CustomCountdown) {
        items.removeAll { $0.id == c.id }
        persist(); onChange(c.presetID, nil)
    }
    private func persist() { store.set(try? JSONEncoder().encode(items), forKey: "customCountdowns") }
}

private extension CustomCountdown {
    /// Das nächste Ereignis zuerst, vergangene zum Schluss.
    var sortKey: Int { let d = days(); return d < 0 ? 1_000_000 - d : d }
}

extension CustomCountdown.Icon {
    var label: String {
        switch self {
        case .cake: tr("Torte")
        case .gift: tr("Geschenk")
        case .heart: tr("Herz")
        case .star: tr("Stern")
        case .palm: tr("Palme")
        case .plane: tr("Flugzeug")
        case .none: tr("Kein Symbol")
        }
    }
}

struct CountdownEditor: View {
    @EnvironmentObject var link: DisplayLink
    @Environment(\.dismiss) private var dismiss
    @ViewState private var item: CustomCountdown
    private let isNew: Bool
    private let store = Models.shared.events

    init(_ c: CustomCountdown?) {
        isNew = c == nil
        _item = ViewState(wrappedValue: c ?? CustomCountdown(date: Date()))
    }
    private var trimmed: String { item.name.trimmingCharacters(in: .whitespacesAndNewlines) }
    private var shown: CustomCountdown { var c = item; if trimmed.isEmpty { c.name = tr("Name") }; return c }

    var body: some View {
        VStack(spacing: 0) {
            PresetPreview(frames: shown.frames(link.size)).padding([.horizontal, .top], 20)
            Form {
                TextField(tr("Name"), text: Binding { item.name } set: { item.name = String($0.prefix(CustomCountdown.maxName)) }, prompt: Text(tr("z. B. Geburtstag Mama")))
                DatePicker(tr("Datum"), selection: $item.date, displayedComponents: .date)
                Toggle(isOn: $item.yearly) {
                    Text(tr("Jedes Jahr wiederholen"))
                    Text(tr("Für Geburtstage und Jahrestage"))
                }
                Picker(tr("Symbol"), selection: $item.icon) {
                    ForEach(CustomCountdown.Icon.allCases, id: \.self) { Text($0.label).tag($0) }
                }
            }
            .formStyle(.grouped).scrollDisabled(true)
            Divider()
            HStack {
                if !isNew { Button(tr("Löschen"), role: .destructive) { store.delete(item); dismiss() } }
                Spacer()
                Button(tr("Abbrechen")) { dismiss() }.keyboardShortcut(.cancelAction)
                Button(tr("Sichern")) { var c = item; c.name = trimmed; store.save(c); dismiss() }
                    .keyboardShortcut(.defaultAction).disabled(trimmed.isEmpty)
            }.padding()
        }
        .frame(width: 460, height: 460)
    }
}
