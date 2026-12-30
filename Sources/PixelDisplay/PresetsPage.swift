import SwiftUI

struct PresetsPage: View {
    @EnvironmentObject var link: DisplayLink
    @ObservedObject private var countdown = Models.shared.countdown
    @AppStorage("saveSlot") private var slot = 0
    /// Von Hand auf- (+) oder zugeklappte (-) Kategorien, eine je Zeile. Alle anderen richten sich nach der Jahreszeit.
    @AppStorage("presetGroups") private var toggled = ""
    @ObservedObject private var events = Models.shared.events
    @ViewState private var frames: [String: [Frame]] = [:]
    @ViewState private var editing: Editing?
    private struct Editing: Identifiable { let id = UUID(); let item: CustomCountdown? }
    private var groups: [PresetGroup] { [events.group] + Preset.groups }

    var body: some View {
        VStack(spacing: 0) {
            ScrollView {
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 300), spacing: 16)], spacing: 16) {
                    ForEach(groups) { g in Section {
                    ForEach(isOpen(g) ? g.presets : []) { p in
                        Button { send(p) } label: {
                            VStack(alignment: .leading, spacing: 8) {
                                if let f = frames[p.id] { PresetPreview(frames: f) }
                                HStack {
                                    Text(p.displayName).font(.headline).lineLimit(1)
                                    if p.daily {
                                        Spacer()
                                        let runs = countdown.preset?.id == p.id
                                        Label(runs ? tr("Läuft, täglich neu") : tr("Täglich neu"), systemImage: "arrow.clockwise")
                                            .font(.caption).foregroundStyle(runs ? AnyShapeStyle(.tint) : AnyShapeStyle(.secondary))
                                            .padding(.trailing, g.id == CountdownStore.groupID ? 32 : 0) // Platz für den Stift
                                    }
                                }
                            }.padding(10).contentShape(Rectangle())
                        }
                        .buttonStyle(.plain).background(.quaternary.opacity(0.5), in: .rect(cornerRadius: 12))
                        .disabled(link.busy != nil)
                        .help(tr("An das Display senden"))
                        .overlay(alignment: .bottomTrailing) {
                            if let c = events.items.first(where: { $0.presetID == p.id }) {
                                Button { editing = Editing(item: c) } label: { Image(systemName: "pencil").padding(4) }
                                    .buttonStyle(.bordered).buttonBorderShape(.circle).controlSize(.small).padding(6)
                                    .help(tr("Bearbeiten")).accessibilityLabel(tr("Bearbeiten"))
                            }
                        }
                    }
                    if g.id == CountdownStore.groupID && isOpen(g) {
                        Button { editing = Editing(item: nil) } label: {
                            VStack(spacing: 8) {
                                Image(systemName: "plus").font(.title2)
                                Text(tr("Neuer Countdown")).font(.headline)
                                Text(tr("Geburtstag, Urlaub, Hochzeit …")).font(.caption).foregroundStyle(.secondary)
                            }
                            .frame(maxWidth: .infinity, minHeight: 144).contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .background(RoundedRectangle(cornerRadius: 12).strokeBorder(.tertiary, style: StrokeStyle(lineWidth: 1.5, dash: [6, 5])))
                    }
                    } header: { header(g) } }
                }.padding(20)
            }
            Divider()
            HStack {
                SlotPicker(slot: $slot)
                Spacer()
                Text(link.isConnected ? tr("Klick auf ein Motiv sendet es an das Display.") : tr("Kein Display verbunden")).foregroundStyle(.secondary)
            }.padding()
        }
        .onChange(of: link.size, initial: true) {
            frames = [:]
            groups.filter(isOpen).forEach(prepare)
        }
        .onChange(of: events.items) {
            for p in events.group.presets { frames[p.id] = p.frames(link.size) }
        }
        .sheet(item: $editing) { CountdownEditor($0.item).environmentObject(link) }
        .onReceive(NotificationCenter.default.publisher(for: .NSCalendarDayChanged).receive(on: DispatchQueue.main)) { _ in
            for p in groups.flatMap(\.presets) where frames[p.id] != nil && p.daily { frames[p.id] = p.frames(link.size) }
        }
    }

    private func header(_ g: PresetGroup) -> some View {
        Button { toggle(g) } label: {
            HStack(spacing: 10) {
                Image(systemName: "chevron.right").font(.caption.bold()).foregroundStyle(.secondary)
                    .rotationEffect(.degrees(isOpen(g) ? 90 : 0)).frame(width: 12)
                Image(systemName: g.icon).foregroundStyle(.tint).frame(width: 24)
                Text(tr(g.id)).font(.title3.bold())
                if g.isInSeason() {
                    Text(tr("Passt gerade")).font(.caption).padding(.horizontal, 8).padding(.vertical, 2).background(.tint.opacity(0.25), in: .capsule)
                }
                Spacer()
                Text("\(g.presets.count)").foregroundStyle(.secondary).monospacedDigit()
            }
            .padding(.horizontal, 12).padding(.vertical, 9).contentShape(Rectangle())
        }
        .buttonStyle(.plain).background(.quaternary.opacity(0.3), in: .rect(cornerRadius: 10))
        .accessibilityLabel(tr("{0}, {1} Motive", tr(g.id), g.presets.count)).accessibilityValue(isOpen(g) ? tr("aufgeklappt") : tr("zugeklappt"))
    }
    private func isOpen(_ g: PresetGroup) -> Bool {
        let marks = toggled.split(separator: "\n")
        return marks.contains("+\(g.id)") || opensByItself(g) && !marks.contains("-\(g.id)")
    }
    private func opensByItself(_ g: PresetGroup) -> Bool { g.isInSeason() || g.id == CountdownStore.groupID }
    private func toggle(_ g: PresetGroup) {
        let open = !isOpen(g)
        if open { prepare(g) }
        var marks = toggled.split(separator: "\n").map(String.init).filter { $0.dropFirst() != g.id }
        if open != opensByItself(g) { marks.append((open ? "+" : "-") + g.id) }
        withAnimation(.easeInOut(duration: 0.2)) { toggled = marks.joined(separator: "\n") }
    }
    /// Vorschauen entstehen erst beim Aufklappen, das spart Zeit und Speicher.
    private func prepare(_ g: PresetGroup) {
        for p in g.presets where frames[p.id] == nil { frames[p.id] = p.frames(link.size) }
    }

    /// Neu berechnet, damit der Countdown den heutigen Tag zeigt.
    private func send(_ p: Preset) {
        guard link.isConnected else { link.message = (tr("Verbinde zuerst oben rechts ein Display."), true); return }
        if p.daily {
            link.occupy(slot, screen: slot > 0 ? nil : 0)
            countdown.start(p, slot: slot)
            return
        }
        let f = p.frames(link.size)
        link.send(p.displayName, .gif(GIF.encode(f), slot: slot), slot: slot, preview: f)
    }
}

struct PresetPreview: View {
    let frames: [Frame]
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    var body: some View {
        TimelineView(.periodic(from: .now, by: reduceMotion ? 3600 : frames[0].delay)) { t in
            MatrixView(buffer: frames[reduceMotion ? frames.count / 2 : Int(t.date.timeIntervalSinceReferenceDate / frames[0].delay) % frames.count].image)
        }
    }
}
