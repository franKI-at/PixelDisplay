import SwiftUI

extension RGB {
    init(_ c: Color) {
        let n = NSColor(c).usingColorSpace(.sRGB) ?? .white
        func v(_ x: CGFloat) -> UInt8 { UInt8((max(0, min(1, x)) * 255).rounded()) }
        self.init(v(n.redComponent), v(n.greenComponent), v(n.blueComponent))
    }
    var color: Color { Color(.sRGB, red: Double(r) / 255, green: Double(g) / 255, blue: Double(b) / 255) }
}

func drawMatrix(_ ctx: GraphicsContext, _ size: CGSize, _ buffer: PixelBuffer) {
    let cell = size.width / CGFloat(buffer.width), gap = cell > 4 ? cell * 0.14 : 0
    for y in 0..<buffer.height { for x in 0..<buffer.width {
        let c = buffer[x, y]
        let r = CGRect(x: CGFloat(x) * cell + gap / 2, y: CGFloat(y) * cell + gap / 2, width: cell - gap, height: cell - gap)
        ctx.fill(Path(roundedRect: r, cornerRadius: gap * 1.5), with: .color(c == .black ? Color(white: 0.11) : c.color))
    } }
}

/// LED-Vorschau im Seitenverhältnis des Displays.
struct MatrixView: View {
    let buffer: PixelBuffer
    var body: some View {
        Canvas { drawMatrix($0, $1, buffer) }
            .aspectRatio(CGFloat(buffer.width) / CGFloat(buffer.height), contentMode: .fit)
            .padding(10).background(.black, in: .rect(cornerRadius: 10))
            .frame(maxWidth: .infinity, maxHeight: 280)
            .accessibilityLabel(tr("Vorschau des Displays"))
    }
}

struct SlotPicker: View {
    @Binding var slot: Int
    var body: some View {
        Picker(tr("Speichern auf"), selection: $slot) {
            Text(tr("Nur anzeigen")).tag(0)
            Divider()
            ForEach(1..<11) { Text(tr("Platz {0}", $0)).tag($0) }
        }.fixedSize()
    }
}

/// Senden, wahlweise dauerhaft auf einen Speicherplatz.
struct SendBar: View {
    @EnvironmentObject var link: DisplayLink
    @AppStorage("saveSlot") private var slot = 0
    var disabled = false
    let action: (Int) -> Void
    var body: some View {
        HStack {
            SlotPicker(slot: $slot)
            Spacer()
            if !link.isConnected { Text(tr("Kein Display verbunden")).foregroundStyle(.secondary) }
            Button { action(slot) } label: { Label(tr("Senden"), systemImage: "paperplane.fill").padding(.horizontal, 8) }
                .buttonStyle(.borderedProminent).controlSize(.large)
                .keyboardShortcut(.return, modifiers: .command)
                .disabled(disabled || !link.isConnected || link.busy != nil)
        }.padding()
    }
}

/// Entspricht @State. Im macOS-27-SDK ist @State ein Makro, dessen Plugin nur mit dem vollen Xcode kommt.
@propertyWrapper
struct ViewState<Value>: DynamicProperty {
    private let storage: SwiftUI.State<Value>
    init(wrappedValue: Value) { storage = SwiftUI.State(initialValue: wrappedValue) }
    var wrappedValue: Value {
        get { storage.wrappedValue }
        nonmutating set { storage.wrappedValue = newValue }
    }
    var projectedValue: Binding<Value> { storage.projectedValue }
}
extension ViewState where Value: ExpressibleByNilLiteral {
    init() { self.init(wrappedValue: nil) }
}
