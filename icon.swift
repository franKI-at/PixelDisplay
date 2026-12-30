// Zeichnet das App-Symbol: ein Pixel-Herz auf einer LED-Matrix.
import AppKit
let rows = ["..........", ".##...##..", "####.####.", "#########.", "#########.", ".#######..", "..#####...", "...###....", "....#.....", ".........."]
let px = Int(CommandLine.arguments[1])!, s = CGFloat(px)
let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
let box = NSRect(x: s * 0.1, y: s * 0.1, width: s * 0.8, height: s * 0.8)
NSColor(white: 0.07, alpha: 1).setFill()
NSBezierPath(roundedRect: box, xRadius: s * 0.18, yRadius: s * 0.18).fill()
let n = 9, inner = box.insetBy(dx: s * 0.1, dy: s * 0.1), c = inner.width / CGFloat(n)
for y in 0..<n { for x in 0..<n {
    let on = Array(rows[y])[x] == "#"
    (on ? NSColor(srgbRed: 1, green: 0.2 + 0.06 * CGFloat(8 - y), blue: 0.25, alpha: 1) : NSColor(white: 0.17, alpha: 1)).setFill()
    NSBezierPath(roundedRect: NSRect(x: inner.minX + CGFloat(x) * c + c * 0.1, y: inner.maxY - CGFloat(y + 1) * c + c * 0.1, width: c * 0.8, height: c * 0.8), xRadius: c * 0.2, yRadius: c * 0.2).fill()
} }
try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: CommandLine.arguments[2]))
