import AppKit
import Compression
import ImageIO

public struct RGB: Hashable, Sendable {
    public var r, g, b: UInt8
    public init(_ r: UInt8, _ g: UInt8, _ b: UInt8) { self.r = r; self.g = g; self.b = b }
    public static let black = RGB(0, 0, 0), white = RGB(255, 255, 255)
    public func scaled(_ f: Double) -> RGB { RGB(UInt8(Double(r) * f), UInt8(Double(g) * f), UInt8(Double(b) * f)) }
}

public enum ScaleMode: String, CaseIterable, Sendable { case fill, fit, stretch }

public struct PixelBuffer: Equatable, Sendable {
    public let width: Int, height: Int
    public var pixels: [RGB]

    public init(_ w: Int, _ h: Int, fill: RGB = .black) {
        width = w; height = h; pixels = Array(repeating: fill, count: w * h)
    }
    public init(size: DisplaySize) { self.init(size.width, size.height) }

    public subscript(x: Int, y: Int) -> RGB {
        get { pixels[y * width + x] }
        set { pixels[y * width + x] = newValue }
    }
    public func contains(_ x: Int, _ y: Int) -> Bool { x >= 0 && y >= 0 && x < width && y < height }

    /// Zeichnet auf schwarzen Grund; (0,0) in `draw` ist unten links.
    public static func render(_ w: Int, _ h: Int, _ draw: (CGContext) -> Void) -> PixelBuffer {
        var raw = [UInt8](repeating: 0, count: w * h * 4)
        raw.withUnsafeMutableBytes { p in
            let ctx = CGContext(data: p.baseAddress, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                                space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
            ctx.setFillColor(CGColor(srgbRed: 0, green: 0, blue: 0, alpha: 1))
            ctx.fill(CGRect(x: 0, y: 0, width: w, height: h))
            draw(ctx)
        }
        var out = PixelBuffer(w, h)
        for i in 0..<w * h { out.pixels[i] = RGB(raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2]) }
        return out
    }

    public init(_ image: CGImage, size: DisplaySize, mode: ScaleMode, smooth: Bool) {
        self = .render(size.width, size.height) { ctx in
            let W = CGFloat(size.width), H = CGFloat(size.height)
            let w = CGFloat(image.width), h = CGFloat(image.height)
            var sx = W / w, sy = H / h
            switch mode {
            case .fill: sx = max(sx, sy); sy = sx
            case .fit: sx = min(sx, sy); sy = sx
            case .stretch: break
            }
            let dw = max(1, (w * sx).rounded()), dh = max(1, (h * sy).rounded())
            ctx.interpolationQuality = smooth ? .high : .none
            ctx.draw(image, in: CGRect(x: ((W - dw) / 2).rounded(), y: ((H - dh) / 2).rounded(), width: dw, height: dh))
        }
    }

    /// Bewusst minimales PNG (IHDR, IDAT, IEND): ImageIO schreibt Zusatzblöcke, die einfache Decoder stören können.
    public var png: Data {
        var raw = [UInt8](); raw.reserveCapacity(height * (width * 3 + 1))
        for y in 0..<height {
            raw.append(0)
            for x in 0..<width { let c = self[x, y]; raw += [c.r, c.g, c.b] }
        }
        func be(_ v: UInt32) -> [UInt8] { le(v, 4).reversed() }
        func chunk(_ type: String, _ d: [UInt8]) -> [UInt8] {
            let body = Array(type.utf8) + d
            return be(UInt32(d.count)) + body + be(crc32(body))
        }
        var packed = [UInt8](repeating: 0, count: raw.count + 1024)
        let n = compression_encode_buffer(&packed, packed.count, raw, raw.count, nil, COMPRESSION_ZLIB)
        var a: UInt32 = 1, b: UInt32 = 0
        for v in raw { a = (a + UInt32(v)) % 65521; b = (b + a) % 65521 }
        return Data([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]
            + chunk("IHDR", be(UInt32(width)) + be(UInt32(height)) + [8, 2, 0, 0, 0])
            + chunk("IDAT", [0x78, 0x9C] + packed[0..<n] + be(b << 16 | a))
            + chunk("IEND", []))
    }
}

public struct Frame: Sendable {
    public var image: PixelBuffer
    public var delay: Double
    public init(_ image: PixelBuffer, delay: Double) { self.image = image; self.delay = delay }
}

/// Ein geladenes Bild oder eine Animation in Originalgröße.
public struct SourceMedia {
    public let frames: [(image: CGImage, delay: Double)]
    public init?(data: Data) {
        guard let src = CGImageSourceCreateWithData(data as CFData, nil) else { return nil }
        // Mehrseitige Dateien (TIFF, HEIC) sind keine Animationen.
        let animated = [kCGImagePropertyGIFDictionary, kCGImagePropertyPNGDictionary, kCGImagePropertyWebPDictionary]
        var out: [(CGImage, Double)] = []
        for i in 0..<CGImageSourceGetCount(src) {
            let p = CGImageSourceCopyPropertiesAtIndex(src, i, nil) as? [CFString: Any] ?? [:]
            var delay: Double?
            for d in animated.compactMap({ p[$0] as? [CFString: Any] }) {
                delay = delay ?? d["UnclampedDelayTime" as CFString] as? Double ?? d["DelayTime" as CFString] as? Double
            }
            if i > 0 && delay == nil { break }
            // Verkleinert laden; berücksichtigt zugleich die EXIF-Drehung von Fotos.
            let opts = [kCGImageSourceCreateThumbnailFromImageAlways: true,
                        kCGImageSourceCreateThumbnailWithTransform: true,
                        kCGImageSourceThumbnailMaxPixelSize: 1024] as CFDictionary
            guard let img = delay == nil ? CGImageSourceCreateThumbnailAtIndex(src, i, opts)
                                         : CGImageSourceCreateImageAtIndex(src, i, nil) else { continue }
            let d = delay ?? 0.1
            out.append((img, d < 0.02 ? 0.1 : d))
        }
        guard !out.isEmpty else { return nil }
        frames = out.map { (image: $0.0, delay: $0.1) }
    }
}

// MARK: - GIF

public enum GIF {
    /// Jedes Einzelbild wird vollständig und deckend geschrieben, das verkraftet die Display-Firmware am besten.
    public static func encode(_ frames: [Frame]) -> Data {
        guard let first = frames.first else { return Data() }
        func u16(_ v: Int) -> [UInt8] { le(UInt32(v), 2) }
        let w = first.image.width, h = first.image.height
        var out: [UInt8] = Array("GIF89a".utf8) + u16(w) + u16(h) + [0xF7, 0, 0]
        // Reichen 256 Farben für die ganze Animation, genügt eine gemeinsame Palette.
        var all = Set<RGB>()
        for f in frames where all.count <= 256 { all.formUnion(f.image.pixels) }
        let shared = all.count <= 256 ? Array(all) : nil
        let lookup = Dictionary(uniqueKeysWithValues: (shared ?? []).enumerated().map { ($1, UInt8($0)) })
        for (i, f) in frames.enumerated() {
            let (palette, indices) = shared.map { ($0, f.image.pixels.map { lookup[$0]! }) } ?? quantize(f.image.pixels)
            let table = palette.flatMap { [$0.r, $0.g, $0.b] } + [UInt8](repeating: 0, count: (256 - palette.count) * 3)
            if i == 0 { out += table + [0x21, 0xFF, 11] + Array("NETSCAPE2.0".utf8) + [3, 1, 0, 0, 0] }
            out += [0x21, 0xF9, 4, 0x04] + u16(max(2, Int((f.delay * 100).rounded()))) + [0, 0]
            out += [0x2C, 0, 0, 0, 0] + u16(w) + u16(h) + (i == 0 || shared != nil ? [0] : [0x87] + table)
            out.append(8)
            let packed = lzw(indices)
            for p in stride(from: 0, to: packed.count, by: 255) {
                let part = packed[p..<min(p + 255, packed.count)]
                out.append(UInt8(part.count)); out += part
            }
            out.append(0)
        }
        return Data(out + [0x3B])
    }

    static func lzw(_ data: [UInt8]) -> [UInt8] {
        var out = [UInt8](), acc: UInt32 = 0, bits: UInt32 = 0
        var dict = [UInt32: UInt32](), next: UInt32 = 258, size: UInt32 = 9
        func emit(_ code: UInt32) {
            acc |= code << bits; bits += size
            while bits >= 8 { out.append(UInt8(acc & 0xFF)); acc >>= 8; bits -= 8 }
        }
        emit(256)
        guard var cur = data.first.map(UInt32.init) else { emit(257); return out + [UInt8(acc & 0xFF)] }
        for v in data.dropFirst() {
            let key = cur << 8 | UInt32(v)
            if let hit = dict[key] { cur = hit; continue }
            emit(cur)
            if next < 4096 {
                dict[key] = next
                if next == 1 << size { size += 1 }
                next += 1
            } else {
                emit(256); dict.removeAll(keepingCapacity: true); next = 258; size = 9
            }
            cur = UInt32(v)
        }
        emit(cur)
        // Der Decoder legt nach dem letzten Code noch einen Eintrag an.
        if next == 1 << size && size < 12 { size += 1 }
        emit(257)
        if bits > 0 { out.append(UInt8(acc & 0xFF)) }
        return out
    }

    /// Exakte Palette bis 256 Farben, darüber Median-Cut.
    static func quantize(_ px: [RGB]) -> ([RGB], [UInt8]) {
        var counts = [RGB: Int]()
        for p in px { counts[p, default: 0] += 1 }
        func channel(_ c: RGB, _ i: Int) -> Int { Int(i == 0 ? c.r : i == 1 ? c.g : c.b) }
        func spread(_ box: [RGB]) -> (axis: Int, range: Int) {
            (0..<3).map { i in
                let v = box.map { channel($0, i) }
                return (axis: i, range: v.max()! - v.min()!)
            }.max { $0.range < $1.range }!
        }
        var boxes = [(colors: [RGB], axis: Int, range: Int)]()
        if counts.count <= 256 {
            boxes = counts.keys.map { ([$0], 0, 0) }
        } else {
            let all = Array(counts.keys), s = spread(all)
            boxes = [(all, s.axis, s.range)]
            while boxes.count < 256, let i = boxes.indices.max(by: { boxes[$0].range < boxes[$1].range }), boxes[i].range > 0 {
                let box = boxes.remove(at: i)
                let sorted = box.colors.sorted { channel($0, box.axis) < channel($1, box.axis) }
                let half = sorted.reduce(0) { $0 + counts[$1]! } / 2
                var acc = 0, cut = 1
                for (k, c) in sorted.enumerated() { acc += counts[c]!; if acc >= half { cut = k + 1; break } }
                cut = min(max(cut, 1), sorted.count - 1)
                for part in [Array(sorted[..<cut]), Array(sorted[cut...])] {
                    let s = spread(part); boxes.append((part, s.axis, s.range))
                }
            }
        }
        var palette = [RGB](), index = [RGB: UInt8]()
        for (i, box) in boxes.enumerated() {
            let n = box.colors.reduce(0) { $0 + counts[$1]! }
            func mean(_ ch: Int) -> UInt8 { UInt8((box.colors.reduce(0) { $0 + channel($1, ch) * counts[$1]! } + n / 2) / n) }
            palette.append(RGB(mean(0), mean(1), mean(2)))
            box.colors.forEach { index[$0] = UInt8(i) }
        }
        return (palette, px.map { index[$0]! })
    }
}

// MARK: - Text

public struct TextStyle: Equatable, Sendable {
    public var fontName = PixelFont.large, bold = false
    public var scale = 1.0, yOffset = 0, threshold = 110.0
    public init() {}
}

/// Text als Folge fertiger Protokollblöcke plus dem dazugehörigen Pixelstreifen für die Vorschau.
public struct RenderedText {
    public var items: [Data] = []
    public var strip: PixelBuffer
    public var isTooLong: Bool { items.count > 255 }

    public init(_ text: String, style: TextStyle, height h: Int, color: RGB, background: RGB?) {
        let bg = background ?? .black
        let chunk = h <= 20 ? 8 : 16
        var parts: [PixelBuffer] = []
        var segments: [(text: String, emoji: Bool)] = []
        for ch in text.replacingOccurrences(of: "\n", with: " ") {
            if ch.isEmoji { segments.append((String(ch), true)) }
            else if let last = segments.last, !last.emoji { segments[segments.count - 1].text.append(ch) }
            else { segments.append((String(ch), false)) }
        }
        for seg in segments {
            if seg.emoji {
                let img = Self.emoji(seg.text, h)
                parts.append(img)
                let jpeg = Self.jpeg(img)
                items.append(Data([h >= 32 ? 9 : 8] + le(UInt32(jpeg.count), 2) + [0]) + jpeg)
                continue
            }
            let mask = Self.mask(seg.text, style, h, multipleOf: chunk)
            var colored = PixelBuffer(mask.width, h, fill: bg)
            for i in mask.pixels.indices where mask.pixels[i].r > 0 { colored.pixels[i] = color }
            parts.append(colored)
            for x0 in stride(from: 0, to: mask.width, by: chunk) {
                // Opcode: Bit 1 = große Schrift, Bit 0 = doppelte Breite (nutzen wir nicht).
                var d: [UInt8] = [h >= 32 ? 2 : (chunk == 16 ? 1 : 0), color.r, color.g, color.b]
                for y in 0..<h {
                    for bx in stride(from: 0, to: chunk, by: 8) {   // niederwertigstes Bit = linkes Pixel
                        d.append((0..<8).reduce(0) { $0 | (mask[x0 + bx + $1, y].r > 0 ? 1 << UInt8($1) : 0) })
                    }
                }
                items.append(Data(d))
            }
        }
        strip = PixelBuffer(max(1, parts.reduce(0) { $0 + $1.width }), h, fill: bg)
        var x0 = 0
        for p in parts {
            for y in 0..<h { for x in 0..<p.width { strip[x0 + x, y] = p[x, y] } }
            x0 += p.width
        }
    }

    static func font(_ s: TextStyle, _ h: Int) -> NSFont {
        let traits: NSFontTraitMask = s.bold ? .boldFontMask : []
        func make(_ size: CGFloat) -> NSFont {
            NSFontManager.shared.font(withFamily: s.fontName, traits: traits, weight: s.bold ? 9 : 5, size: size)
                ?? .systemFont(ofSize: size, weight: s.bold ? .bold : .regular)
        }
        let probe = make(100)   // Ober- und Unterlänge sollen bei 100 % genau passen
        return make(CGFloat(h) * 100 / (probe.ascender - probe.descender) * s.scale)
    }

    private static func line(_ text: String, _ font: NSFont) -> CTLine {
        CTLineCreateWithAttributedString(NSAttributedString(string: text, attributes: [
            .font: font, .foregroundColor: NSColor.white]))
    }

    static func mask(_ text: String, _ s: TextStyle, _ h: Int, multipleOf m: Int) -> PixelBuffer {
        if PixelFont.isPixel(s.fontName) { return PixelFont.mask(text, s, h, multipleOf: m) }
        let font = font(s, h), line = line(text, font)
        let width = max(1, Int(CTLineGetTypographicBounds(line, nil, nil, nil).rounded(.up)) + 1)
        var buf = PixelBuffer.render((width + m - 1) / m * m, h) { ctx in
            let total = font.ascender - font.descender
            ctx.textPosition = CGPoint(x: 0, y: ((CGFloat(h) - total) / 2 - font.descender).rounded() + CGFloat(s.yOffset))
            CTLineDraw(line, ctx)
        }
        for i in buf.pixels.indices { buf.pixels[i] = Double(buf.pixels[i].r) > s.threshold ? .white : .black }
        return buf
    }

    static func emoji(_ e: String, _ h: Int) -> PixelBuffer {
        // Groß zeichnen und dann verkleinern: Apples Emoji haben je nach Größe ungleiche Ränder.
        let big = 160, line = line(e, NSFont(name: "Apple Color Emoji", size: 128) ?? .systemFont(ofSize: 128))
        let ctx = CGContext(data: nil, width: big, height: big, bitsPerComponent: 8, bytesPerRow: 0,
                            space: CGColorSpace(name: CGColorSpace.sRGB)!,
                            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        let b = CTLineGetImageBounds(line, ctx)
        guard b.width > 0, b.height > 0 else { return PixelBuffer(h, h) }
        let k = CGFloat(big) / max(b.width, b.height)
        ctx.scaleBy(x: k, y: k)
        ctx.textPosition = CGPoint(x: (CGFloat(big) / k - b.width) / 2 - b.minX, y: (CGFloat(big) / k - b.height) / 2 - b.minY)
        CTLineDraw(line, ctx)
        return PixelBuffer(ctx.makeImage()!, size: .init(h, h), mode: .fit, smooth: true)
    }

    /// JPEG wie in der Referenz: ohne APP-Blöcke, Quantisierungstabellen zuerst, volle Farbauflösung (4:4:4 erst ab Qualität 1).
    static func jpeg(_ img: PixelBuffer) -> Data {
        guard let src = CGImageSourceCreateWithData(img.png as CFData, nil),
              let cg = CGImageSourceCreateImageAtIndex(src, 0, nil) else { return Data() }
        let out = NSMutableData()
        let dest = CGImageDestinationCreateWithData(out, "public.jpeg" as CFString, 1, nil)!
        CGImageDestinationAddImage(dest, cg, [kCGImageDestinationLossyCompressionQuality: 1.0] as CFDictionary)
        CGImageDestinationFinalize(dest)
        let b = [UInt8](out as Data)
        var tables: [UInt8] = [], rest: [UInt8] = [], i = 2
        while i + 4 <= b.count, b[i] == 0xFF, b[i + 1] != 0xDA {
            let end = i + 2 + Int(b[i + 2]) << 8 + Int(b[i + 3])
            guard end <= b.count else { break }
            if b[i + 1] == 0xDB { tables += b[i..<end] } else if !(0xE0...0xEF).contains(b[i + 1]) { rest += b[i..<end] }
            i = end
        }
        return Data([0xFF, 0xD8] + tables + rest + b[i...])
    }
}

extension Character {
    var isEmoji: Bool {
        guard let f = unicodeScalars.first else { return false }
        return f.properties.isEmojiPresentation || (f.properties.isEmoji && unicodeScalars.contains { $0.value == 0xFE0F || $0.value == 0x20E3 })
    }
}

/// Text als Bild bzw. Laufschrift-GIF, unabhängig von der Textfunktion des Displays.
public enum TextGraphic {
    public static func still(_ strip: PixelBuffer, size: DisplaySize, background: RGB, offset: Int? = nil) -> PixelBuffer {
        var out = PixelBuffer(size.width, size.height, fill: background)
        let x0 = offset ?? max(0, (size.width - strip.width) / 2), y0 = (size.height - strip.height) / 2
        for y in 0..<strip.height {
            for x in max(0, x0)..<max(max(0, x0), min(size.width, x0 + strip.width)) { out[x, y + y0] = strip[x - x0, y] }
        }
        return out
    }
    public static func scroll(_ strip: PixelBuffer, size: DisplaySize, background: RGB, speed: Int, toRight: Bool) -> [Frame] {
        let distance = size.width + strip.width
        // Höchstens rund 250 Bilder, damit die Übertragung kurz bleibt.
        let step = max(1, Int((Double(distance) / 250).rounded(.up)))
        let delay = max(0.03, 0.15 - 0.12 * Double(speed) / 100)
        return stride(from: 0, to: distance, by: step).map { d in
            Frame(still(strip, size: size, background: background, offset: toRight ? d - strip.width : size.width - d), delay: delay)
        }
    }
}
