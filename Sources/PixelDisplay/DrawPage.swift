import SwiftUI
import UniformTypeIdentifiers

enum Tool: String, CaseIterable {
    case pen = "Stift", eraser = "Radierer", fill = "Füllen", pick = "Pipette"
    var icon: String {
        switch self {
        case .pen: "pencil"
        case .eraser: "eraser"
        case .fill: "drop.fill"
        case .pick: "eyedropper"
        }
    }
}

@MainActor
final class DrawModel: ObservableObject {
    @Published private(set) var canvas = PixelBuffer(64, 16)
    @Published var tool = Tool.pen
    @Published var color = Color(.sRGB, red: 1, green: 0.35, blue: 0.12)
    @Published var brush = 1
    @Published private(set) var live = false
    @Published private var history: [PixelBuffer] = []
    private var last: (Int, Int)?
    var canUndo: Bool { !history.isEmpty }

    func resize(_ s: DisplaySize) {
        guard s.width != canvas.width || s.height != canvas.height else { return }
        var n = PixelBuffer(size: s)
        for y in 0..<min(n.height, canvas.height) { for x in 0..<min(n.width, canvas.width) { n[x, y] = canvas[x, y] } }
        canvas = n; history = []; live = false
    }
    private func remember() { history.append(canvas); if history.count > 100 { history.removeFirst() } }
    private func apply(_ new: PixelBuffer, _ link: DisplayLink) {
        if live {
            link.occupy(0, screen: 0)
            var diff = [Int: RGB]()
            for i in new.pixels.indices where new.pixels[i] != canvas.pixels[i] { diff[i] = new.pixels[i] }
            if !diff.isEmpty { link.sendPixels(diff, width: new.width) }
        }
        canvas = new
    }
    func undo(_ link: DisplayLink) { if let p = history.popLast() { apply(p, link) } }
    func replace(_ b: PixelBuffer, _ link: DisplayLink) { remember(); apply(b, link) }
    func clear(_ link: DisplayLink) { replace(PixelBuffer(canvas.width, canvas.height), link) }

    func setLive(_ on: Bool, _ link: DisplayLink) {
        guard on != live else { return }
        live = on
        guard link.isConnected else { live = false; return }
        link.send("Live-Zeichnen", .drawMode(on))
        if on {   // auch schwarze Pixel, falls das Display den alten Inhalt stehen lässt
            link.sendPixels(Dictionary(uniqueKeysWithValues: canvas.pixels.enumerated().map { ($0, $1) }), width: canvas.width)
        }
    }
    func connectionLost() { live = false }

    func touch(_ x: Int, _ y: Int, began: Bool, _ link: DisplayLink) {
        if began { last = nil; if tool != .pick { remember() } }
        switch tool {
        case .pick: if canvas.contains(x, y) { color = canvas[x, y].color }
        case .fill:
            guard began, canvas.contains(x, y) else { return }
            var n = canvas; let from = n[x, y], to = RGB(color); guard from != to else { return }
            var stack = [(x, y)]
            while let (a, b) = stack.popLast() {
                guard n.contains(a, b), n[a, b] == from else { continue }
                n[a, b] = to
                stack += [(a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)]
            }
            apply(n, link)
        case .pen, .eraser:
            var n = canvas; let c = tool == .pen ? RGB(color) : .black
            let (x0, y0) = last ?? (x, y), steps = max(abs(x - x0), abs(y - y0), 1)
            for s in 0...steps {   // Lücken bei schnellen Bewegungen schließen
                let cx = x0 + Int((Double((x - x0) * s) / Double(steps)).rounded()), cy = y0 + Int((Double((y - y0) * s) / Double(steps)).rounded())
                for dy in 0..<brush { for dx in 0..<brush {
                    let px = cx + dx - brush / 2, py = cy + dy - brush / 2
                    if n.contains(px, py) { n[px, py] = c }
                } }
            }
            last = (x, y)
            if n != canvas { apply(n, link) }
        }
    }
}

struct DrawPage: View {
    @EnvironmentObject var link: DisplayLink
    @EnvironmentObject var model: DrawModel
    @ViewState private var drawing = false
    @ViewState private var exporting = false
    private let palette: [RGB] = [.white, RGB(255, 0, 0), RGB(255, 120, 0), RGB(255, 220, 0), RGB(0, 220, 60),
                                  RGB(0, 200, 255), RGB(0, 70, 255), RGB(160, 0, 255), RGB(255, 0, 150), .black]

    var body: some View {
        VStack(spacing: 0) {
            VStack(spacing: 14) {
                HStack(spacing: 14) {
                    Picker(tr("Werkzeug"), selection: $model.tool) {
                        ForEach(Tool.allCases, id: \.self) { Label(tr($0.rawValue), systemImage: $0.icon).tag($0).help($0.rawValue) }
                    }.pickerStyle(.segmented).labelsHidden().fixedSize()
                    Stepper(tr("Stift: {0} px", model.brush), value: $model.brush, in: 1...8).fixedSize()
                    Spacer()
                    Button(tr("Widerrufen"), systemImage: "arrow.uturn.backward") { model.undo(link) }.disabled(!model.canUndo)
                    Button(tr("Leeren"), systemImage: "trash") { model.clear(link) }
                    Button(tr("Als PNG sichern"), systemImage: "square.and.arrow.down") { exporting = true }
                }.labelStyle(.iconOnly)
                HStack(spacing: 8) {
                    ColorPicker(tr("Farbe"), selection: $model.color, supportsOpacity: false).labelsHidden()
                    ForEach(palette, id: \.self) { c in
                        Button { model.color = c.color; if model.tool != .fill { model.tool = .pen } } label: {
                            Circle().fill(c.color).frame(width: 22, height: 22)
                                .overlay(Circle().strokeBorder(RGB(model.color) == c ? Color.accentColor : .gray.opacity(0.5),
                                                               lineWidth: RGB(model.color) == c ? 3 : 1))
                        }.buttonStyle(.plain).accessibilityLabel(tr("Farbe {0}, {1}, {2}", c.r, c.g, c.b))
                    }
                    Spacer()
                    Toggle(tr("Live zeichnen"), isOn: Binding { model.live } set: { model.setLive($0, link) })
                        .toggleStyle(.switch).disabled(!link.isConnected || link.size.width > 256)
                        .help(tr("Jeder Strich erscheint sofort auf dem Display"))
                }
                GeometryReader { geo in
                    let b = model.canvas
                    let cell = min(geo.size.width / CGFloat(b.width), geo.size.height / CGFloat(b.height))
                    Canvas { drawMatrix($0, $1, b) }
                        .frame(width: cell * CGFloat(b.width), height: cell * CGFloat(b.height))
                        .contentShape(Rectangle())
                        .gesture(DragGesture(minimumDistance: 0).onChanged { v in
                            model.touch(Int((v.location.x / cell).rounded(.down)), Int((v.location.y / cell).rounded(.down)), began: !drawing, link)
                            drawing = true
                        }.onEnded { _ in drawing = false })
                        .background(.black)
                        .accessibilityLabel(tr("Zeichenfläche"))
                        .frame(maxWidth: .infinity, maxHeight: .infinity)
                }
            }.padding(20)
            Divider()
            SendBar { link.send("Zeichnung", .png(model.canvas.png, slot: $0), slot: $0, preview: [Frame(model.canvas, delay: 1)]) }
        }
        .onChange(of: link.size, initial: true) { model.resize(link.size) }
        .onChange(of: link.isConnected) { if !link.isConnected { model.connectionLost() } }
        .onDisappear { model.setLive(false, link) }
        .fileExporter(isPresented: $exporting, document: PNGFile(data: model.canvas.png), contentType: .png, defaultFilename: tr("Pixelbild")) {
            if case .failure(let e) = $0 { link.message = (e.localizedDescription, true) }
        }
    }
}

struct PNGFile: FileDocument {
    static let readableContentTypes = [UTType.png]
    let data: Data
    init(data: Data) { self.data = data }
    init(configuration: ReadConfiguration) throws { data = configuration.file.regularFileContents ?? Data() }
    func fileWrapper(configuration: WriteConfiguration) throws -> FileWrapper { FileWrapper(regularFileWithContents: data) }
}
