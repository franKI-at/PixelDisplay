import SwiftUI
import UniformTypeIdentifiers

@MainActor
final class MediaModel: ObservableObject {
    @Published var name: String?
    @Published var mode = ScaleMode.fill
    @Published var smooth = true
    @Published private(set) var frames: [Frame] = []
    @Published var error: String?
    private var source: SourceMedia?
    static let maxFrames = 200

    func load(_ url: URL) {
        let scoped = url.startAccessingSecurityScopedResource()
        defer { if scoped { url.stopAccessingSecurityScopedResource() } }
        guard let data = try? Data(contentsOf: url), let s = SourceMedia(data: data) else {
            error = tr("„{0}“ ist kein lesbares Bild.", url.lastPathComponent); return
        }
        error = s.frames.count > Self.maxFrames ? tr("Lange Animation: Es werden nur die ersten {0} Bilder verwendet.", Self.maxFrames) : nil
        source = s; name = url.lastPathComponent
    }
    func render(_ size: DisplaySize) {
        frames = (source?.frames.prefix(Self.maxFrames) ?? []).map {
            Frame(PixelBuffer($0.image, size: size, mode: mode, smooth: smooth), delay: $0.delay)
        }
    }
    func image(at t: Double) -> PixelBuffer {
        var rest = t.truncatingRemainder(dividingBy: frames.reduce(0) { $0 + $1.delay })
        for f in frames { if rest < f.delay { return f.image }; rest -= f.delay }
        return frames[0].image
    }
}

struct MediaPage: View {
    @EnvironmentObject var link: DisplayLink
    @EnvironmentObject var model: MediaModel
    @EnvironmentObject var draw: DrawModel
    @AppStorage("page") private var page = Page.media
    @ViewState private var choosing = false
    @ViewState private var targeted = false

    var body: some View {
        VStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 16) {
                if model.frames.isEmpty {
                    ContentUnavailableView {
                        Label(tr("Bild oder GIF hierher ziehen"), systemImage: "photo.badge.plus")
                    } description: { Text(tr("PNG, JPEG, HEIC, WebP oder animiertes GIF")) }
                    actions: { Button(tr("Datei wählen …")) { choosing = true } }
                } else {
                    if model.frames.count > 1 {
                        TimelineView(.periodic(from: .now, by: 1 / 30)) { t in
                            MatrixView(buffer: model.image(at: t.date.timeIntervalSinceReferenceDate))
                        }
                    } else { MatrixView(buffer: model.frames[0].image) }
                    HStack {
                        Text(model.name ?? "").lineLimit(1).truncationMode(.middle)
                        if model.frames.count > 1 { Text(tr("{0} Bilder", model.frames.count)).foregroundStyle(.secondary) }
                        Spacer()
                        Button(tr("Andere Datei …")) { choosing = true }
                        Button(tr("Im Editor bearbeiten")) { draw.replace(model.frames[0].image, link); page = .draw }
                    }
                    Form {
                        Picker(tr("Einpassen"), selection: $model.mode) {
                            Text(tr("Füllen (Ränder abschneiden)")).tag(ScaleMode.fill)
                            Text(tr("Ganz zeigen (schwarze Ränder)")).tag(ScaleMode.fit)
                            Text(tr("Verzerren")).tag(ScaleMode.stretch)
                        }
                        Toggle(isOn: $model.smooth) { Text(tr("Weich skalieren")); Text(tr("Für Pixel-Art ausschalten")) }
                    }.formStyle(.grouped).padding(.horizontal, -20)
                }
                if let e = model.error { Label(e, systemImage: "exclamationmark.triangle").foregroundStyle(.orange) }
                Spacer(minLength: 0)
            }
            .padding(20).frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(targeted ? Color.accentColor.opacity(0.12) : .clear)
            .dropDestination(for: URL.self) { urls, _ in
                guard let u = urls.first else { return false }
                load(u); return true
            } isTargeted: { targeted = $0 }
            Divider()
            SendBar(disabled: model.frames.isEmpty) { slot in
                let f = model.frames
                link.send(f.count > 1 ? "Animation" : "Bild", f.count > 1 ? .gif(GIF.encode(f), slot: slot) : .png(f[0].image.png, slot: slot), slot: slot, preview: f)
            }
        }
        .fileImporter(isPresented: $choosing, allowedContentTypes: [.image]) { if case .success(let u) = $0 { load(u) } }
        .onChange(of: link.size, initial: true) { model.render(link.size) }
        .onChange(of: model.mode) { model.render(link.size) }
        .onChange(of: model.smooth) { model.render(link.size) }
    }
    private func load(_ u: URL) { model.load(u); model.render(link.size) }
}
