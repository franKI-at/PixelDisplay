import SwiftUI

struct TextPage: View {
    @EnvironmentObject var link: DisplayLink
    @AppStorage("text") private var text = tr("Hallo Welt!")
    @AppStorage("fontFamily") private var fontName = PixelFont.large
    @AppStorage("bold") private var bold = false
    @AppStorage("scale") private var scale = 1.0
    @AppStorage("yOffset") private var yOffset = 0
    @AppStorage("threshold") private var threshold = 110.0
    @AppStorage("animation") private var animation = 1
    @AppStorage("speed") private var speed = 80.0
    @AppStorage("rainbow") private var rainbow = 0
    @AppStorage("asGraphic") private var asGraphic = false
    @AppStorage("colorHex") private var colorHex = 0xFF5A1F
    @AppStorage("bgHex") private var bgHex = 0x000000
    @AppStorage("useBg") private var useBg = false
    private static let families = NSFontManager.shared.availableFontFamilies.filter { !$0.hasPrefix(".") }

    private func rgb(_ v: Int) -> RGB { RGB(UInt8(v >> 16 & 255), UInt8(v >> 8 & 255), UInt8(v & 255)) }
    private func binding(_ v: Binding<Int>) -> Binding<Color> {
        Binding { rgb(v.wrappedValue).color } set: { let c = RGB($0); v.wrappedValue = Int(c.r) << 16 | Int(c.g) << 8 | Int(c.b) }
    }
    private var color: RGB { rgb(colorHex) }
    private var background: RGB? { useBg ? rgb(bgHex) : nil }
    private var rendered: RenderedText {
        var s = TextStyle()
        s.fontName = fontName; s.bold = bold; s.scale = scale; s.yOffset = yOffset; s.threshold = threshold
        return RenderedText(text, style: s, height: link.size.charHeight, color: color, background: background)
    }

    var body: some View {
        let r = rendered
        VStack(spacing: 0) {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    TextPreview(strip: r.strip, size: link.size, background: background ?? .black,
                                animation: animation, speed: speed)
                    TextField(tr("Text eingeben"), text: $text).textFieldStyle(.roundedBorder).font(.title3)
                    if r.isTooLong && !asGraphic {
                        Label(tr("Der Text ist zu lang für das Display. Bitte kürzen."), systemImage: "exclamationmark.triangle")
                            .foregroundStyle(.orange)
                    } else if animation == 0 && r.strip.width > link.size.width {
                        Label(tr("Der Text ist breiter als das Display. Wähle eine Laufschrift, damit er ganz zu sehen ist."), systemImage: "info.circle")
                            .foregroundStyle(.secondary)
                    }
                    Form {
                        Section(tr("Schrift")) {
                            Picker(tr("Schriftart"), selection: $fontName) {
                                Text(tr(PixelFont.large)).tag(PixelFont.large)
                                Text(tr(PixelFont.small)).tag(PixelFont.small)
                                Divider()
                                ForEach(Self.families, id: \.self) { Text($0).tag($0) }
                            }
                            if !PixelFont.isPixel(fontName) {
                            Toggle(tr("Fett"), isOn: $bold)
                            LabeledContent(tr("Größe")) { Slider(value: $scale, in: 0.5...1.6); Text("\(Int(scale * 100)) %").monospacedDigit().frame(width: 50) }
                            }
                            Stepper(tr("Höhe verschieben: {0}", yOffset), value: $yOffset, in: -10...10)
                            if !PixelFont.isPixel(fontName) { LabeledContent(tr("Strichstärke")) { Slider(value: Binding { 255 - threshold } set: { threshold = 255 - $0 }, in: 30...225) } }
                        }
                        Section(tr("Darstellung")) {
                            ColorPicker(tr("Textfarbe"), selection: binding($colorHex), supportsOpacity: false)
                            Toggle(tr("Hintergrundfarbe"), isOn: $useBg)
                            if useBg { ColorPicker(tr("Hintergrund"), selection: binding($bgHex), supportsOpacity: false) }
                            Picker(tr("Animation"), selection: $animation) {
                                Text(tr("Keine")).tag(0); Text(tr("Laufschrift nach links")).tag(1); Text(tr("Laufschrift nach rechts")).tag(2)
                                if !asGraphic {
                                    if link.size == DisplaySize(32, 32) { Text(tr("Nach oben")).tag(3); Text(tr("Nach unten")).tag(4) }
                                    Text(tr("Blinken")).tag(5); Text(tr("Pulsieren")).tag(6); Text(tr("Schneeflocken")).tag(7); Text(tr("Laser")).tag(8)
                                }
                            }
                            LabeledContent(tr("Tempo")) { Slider(value: $speed, in: 0...100); Text("\(Int(speed))").monospacedDigit().frame(width: 50) }
                                .disabled(animation == 0)
                            if !asGraphic {
                                Picker(tr("Regenbogen-Effekt"), selection: $rainbow) {
                                    Text(tr("Aus")).tag(0); ForEach(1..<10) { Text(tr("Effekt {0}", $0)).tag($0) }
                                }
                            }
                            Toggle(isOn: $asGraphic) {
                                Text(tr("Als Grafik senden"))
                                Text(tr("Falls dein Display Text oder Emoji falsch anzeigt. Überträgt langsamer."))
                            }
                        }
                    }
                    .formStyle(.grouped).scrollDisabled(true).fixedSize(horizontal: false, vertical: true)
                    .padding(.horizontal, -20)
                }.padding(20)
            }
            Divider()
            SendBar(disabled: text.isEmpty || (r.isTooLong && !asGraphic)) { send(r, slot: $0) }
        }
        .onChange(of: asGraphic) { if asGraphic && animation > 2 { animation = 1 } }
        .onChange(of: link.size, initial: true) {
            if (3...4).contains(animation) && link.size != DisplaySize(32, 32) { animation = 1 }
        }
    }

    private func send(_ r: RenderedText, slot: Int) {
        let bg = background ?? .black, size = link.size, title = tr("Text „{0}“", text.count > 40 ? text.prefix(40) + "…" : text)
        // Zugleich die Vorschau für den Speicherplatz. Sondereffekte des Displays zeigt sie als stehenden Text.
        let frames = animation == 1 || animation == 2
            ? TextGraphic.scroll(r.strip, size: size, background: bg, speed: Int(speed), toRight: animation == 2)
            : [Frame(TextGraphic.still(r.strip, size: size, background: bg), delay: 1)]
        let command: Command = !asGraphic
            ? .text(r, animation: animation, speed: Int(speed), rainbow: rainbow, color: color, background: background, slot: slot)
            : frames.count > 1 ? .gif(GIF.encode(frames), slot: slot) : .png(frames[0].image.png, slot: slot)
        link.send(title, command, slot: slot, preview: frames)
    }
}

/// Näherung der Display-Animation. Regenbogen, Schnee und Laser erzeugt erst das Display selbst.
struct TextPreview: View {
    let strip: PixelBuffer, size: DisplaySize, background: RGB, animation: Int, speed: Double
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        if (1...6).contains(animation) && !reduceMotion {
            TimelineView(.periodic(from: .now, by: 1 / 30)) { t in MatrixView(buffer: frame(t.date.timeIntervalSinceReferenceDate)) }
        } else {
            MatrixView(buffer: still(nil))
        }
    }
    private func still(_ offset: Int?) -> PixelBuffer {
        TextGraphic.still(strip, size: size, background: background, offset: offset)
    }
    private func frame(_ t: Double) -> PixelBuffer {
        let rate = 7 + 26 * speed / 100, total = size.width + strip.width
        let d = Int((t * rate).truncatingRemainder(dividingBy: Double(total)))
        switch animation {
        case 1: return still(size.width - d)
        case 2: return still(d - strip.width)
        case 3, 4:
            let base = still(nil), shift = Int((t * rate).truncatingRemainder(dividingBy: Double(size.height * 2))) - size.height
            var out = PixelBuffer(size.width, size.height, fill: background)
            for y in 0..<size.height {
                let from = animation == 3 ? y + shift : y - shift
                if from >= 0 && from < size.height { for x in 0..<size.width { out[x, y] = base[x, from] } }
            }
            return out
        case 5: return Int(t * (1 + speed / 25)) % 2 == 0 ? still(nil) : PixelBuffer(size.width, size.height, fill: background)
        default:
            var b = still(nil)
            let f = 0.5 + 0.5 * sin(t * (1 + speed / 25))
            for i in b.pixels.indices { b.pixels[i] = b.pixels[i].scaled(f) }
            return b
        }
    }
}
