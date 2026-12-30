import SwiftUI

struct PixelDisplayApp: App {
    @NSApplicationDelegateAdaptor private var delegate: AppDelegate
    @StateObject private var link = Models.shared.link
    @StateObject private var draw = Models.shared.draw
    @StateObject private var media = Models.shared.media
    @StateObject private var claude = Models.shared.claude
    @ObservedObject private var language = Language.shared

    var body: some Scene {
        Window("Pixel Display", id: "main") {
            RootView()
                .environmentObject(link).environmentObject(draw).environmentObject(media).environmentObject(claude)
                .environment(\.locale, language.locale)
                .frame(minWidth: 860, minHeight: 600)
        }
        .defaultSize(width: 980, height: 700)
        .commands {
            CommandGroup(replacing: .appTermination) {
                Button(tr("Pixel Display beenden")) { AppDelegate.quitApp() }.keyboardShortcut("q")
            }
            CommandGroup(replacing: .undoRedo) {
                Button(tr("Zeichnung: Widerrufen")) { draw.undo(link) }.keyboardShortcut("z").disabled(!draw.canUndo)
            }
        }
    }
}

enum Page: String, CaseIterable, Identifiable {
    case text = "Text", media = "Bild & GIF", draw = "Zeichnen", presets = "Presets", claude = "Claude-Limits", tools = "Uhr & Extras", slots = "Speicherplätze", settings = "Einstellungen"
    var id: String { rawValue }
    var icon: String {
        switch self {
        case .text: "textformat"
        case .media: "photo"
        case .draw: "paintbrush.pointed"
        case .presets: "sparkles"
        case .claude: "gauge.with.dots.needle.50percent"
        case .tools: "clock"
        case .slots: "square.stack"
        case .settings: "gearshape"
        }
    }
}

struct RootView: View {
    @EnvironmentObject var link: DisplayLink
    @AppStorage("page") private var page = Page.text
    @ObservedObject private var language = Language.shared
    @ViewState private var showDevices = false
    @Environment(\.openWindow) private var openWindow

    var body: some View {
        NavigationSplitView {
            List(Page.allCases, selection: Binding(get: { page }, set: { page = $0 ?? page })) { p in
                Label(tr(p.rawValue), systemImage: p.icon).tag(p)
            }
            .id(language.code)
            .navigationSplitViewColumnWidth(190)
        } detail: {
            VStack(spacing: 0) {
                UpdateBanner().id(language.code)
                Group {
                    switch page {
                    case .text: TextPage()
                    case .media: MediaPage()
                    case .draw: DrawPage()
                    case .presets: PresetsPage()
                    case .claude: ClaudePage()
                    case .tools: ToolsPage()
                    case .slots: SlotsPage()
                    case .settings: SettingsPage()
                    }
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .id(language.code) // Baut die Seite nach einem Sprachwechsel neu auf.
                StatusBar()
            }
            .navigationTitle(tr(page.rawValue))
            .onAppear { AppDelegate.openWindow = { openWindow(id: "main") } }
            .toolbar {
                ToolbarItem(placement: .primaryAction) {
                    Button { showDevices.toggle() } label: {
                        HStack(spacing: 6) {
                            Circle().fill(link.isConnected ? .green : .secondary).frame(width: 8, height: 8)
                            Text(connectionLabel)
                        }.padding(.horizontal, 6)
                    }
                    .popover(isPresented: $showDevices, arrowEdge: .bottom) { DevicesView() }
                }
            }
        }
    }
    private var connectionLabel: String {
        switch link.state {
        case .connected(let n): "\(n) · \(link.size.label)"
        case .connecting(let n): tr("Verbinde mit {0} …", n)
        default: tr("Display verbinden")
        }
    }
}

struct StatusBar: View {
    @EnvironmentObject var link: DisplayLink
    var body: some View {
        if link.busy != nil || link.message != nil {
            HStack(spacing: 10) {
                if let busy = link.busy {
                    if link.progress > 0 { ProgressView(value: link.progress).frame(width: 160) }
                    else { ProgressView().controlSize(.small) }
                    Text(busy)
                } else if let m = link.message {
                    Image(systemName: m.isError ? "exclamationmark.triangle.fill" : "checkmark.circle.fill")
                        .foregroundStyle(m.isError ? .orange : .green)
                    Text(m.text)
                }
                Spacer()
            }
            .font(.callout).padding(.horizontal, 16).frame(minHeight: 34).background(.bar)
        }
    }
}

struct DevicesView: View {
    @EnvironmentObject var link: DisplayLink
    @ViewState private var showAll = false
    private var devices: [DisplayLink.Found] {
        link.found.filter { showAll || $0.name.localizedCaseInsensitiveContains("LED") }.sorted { $0.name < $1.name }
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            switch link.state {
            case .off(let why):
                Label(tr(why), systemImage: "exclamationmark.triangle").fixedSize(horizontal: false, vertical: true)
            case .connected(let name):
                Text(name).font(.headline)
                Text(link.size.label).foregroundStyle(.secondary)
                Button(tr("Trennen")) { link.disconnect() }
            case .connecting(let name):
                HStack { ProgressView().controlSize(.small); Text(tr("Verbinde mit {0} …", name)) }
                Button(tr("Abbrechen")) { link.disconnect() }
            case .idle, .scanning:
                HStack { Text(tr("Displays in der Nähe")).font(.headline); Spacer(); ProgressView().controlSize(.small) }
                if devices.isEmpty {
                    Text(tr("Noch nichts gefunden. Das Display lässt nur eine Verbindung zu. Schließe deshalb die App auf dem iPhone."))
                        .foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                } else {
                    ScrollView {
                        VStack(spacing: 4) {
                            ForEach(devices) { d in
                                Button { link.connect(d.id) } label: {
                                    HStack { Text(d.name).lineLimit(1); Spacer(); Text("\(d.rssi) dBm").foregroundStyle(.secondary) }
                                        .padding(6).contentShape(Rectangle())
                                }.buttonStyle(.plain).background(.quaternary.opacity(0.5), in: .rect(cornerRadius: 6))
                            }
                        }
                    }.frame(maxHeight: 220)
                }
                Toggle(tr("Alle Bluetooth-Geräte zeigen"), isOn: $showAll)
            }
        }
        .padding().frame(width: 320)
        .onAppear { link.scan() }
        .onDisappear { link.stopScan() }
    }
}
