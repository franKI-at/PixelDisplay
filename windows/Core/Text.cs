using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace PixelDisplay.Core;

/// <summary>Ein geladenes Bild oder eine Animation.</summary>
public sealed class SourceMedia
{
    public const int MaxFrames = 200;
    public IReadOnlyList<(SKBitmap Image, double Delay)> Frames { get; }
    /// <summary>Wie viele Einzelbilder die Datei wirklich hat.</summary>
    public int Count { get; }

    private SourceMedia(List<(SKBitmap, double)> frames, int count) { Frames = frames; Count = count; }

    public static SourceMedia? Load(byte[] data)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(data));
        if (codec == null) return null;
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        // Ein Bild mit übergroßen Angaben im Kopf soll nicht den Speicher sprengen.
        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > 200_000_000) return null;
        using var canvas = new SKBitmap(info);
        var animated = codec.FrameInfo;
        if (animated.Length < 2)
        {
            if (codec.GetPixels(info, canvas.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) return null;
            return new([(Shrink(Upright(canvas, codec.EncodedOrigin), 1024), 0.1)], 1);
        }
        var frames = new List<(SKBitmap, double)>();
        for (var i = 0; i < Math.Min(animated.Length, MaxFrames); i++)
        {
            // Baut auf dem vorigen Bild auf, wenn es noch im Speicher steht.
            var prior = animated[i].RequiredFrame == i - 1 ? i - 1 : -1;
            if (codec.GetPixels(info, canvas.GetPixels(), new SKCodecOptions(i, prior)) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) break;
            canvas.NotifyPixelsChanged();
            var delay = animated[i].Duration / 1000.0;
            frames.Add((Shrink(canvas.Copy(), 480), delay < 0.02 ? 0.1 : delay));
        }
        return frames.Count == 0 ? null : new(frames, animated.Length);
    }

    private static SKBitmap Shrink(SKBitmap b, int max)
    {
        var k = (double)max / Math.Max(b.Width, b.Height);
        if (k >= 1) return b;
        var small = Render(b, Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)));
        b.Dispose();
        return small;
    }
    /// <summary>Berücksichtigt die Drehung, die Kameras in der Datei vermerken.</summary>
    private static SKBitmap Upright(SKBitmap b, SKEncodedOrigin o)
    {
        var turned = o >= SKEncodedOrigin.LeftTop;
        var r = new SKBitmap(turned ? b.Height : b.Width, turned ? b.Width : b.Height, b.ColorType, b.AlphaType);
        using var c = new SKCanvas(r);
        c.Clear();
        float w = b.Width, h = b.Height;
        var m = o switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
        c.SetMatrix(m);
        c.DrawBitmap(b, 0, 0);
        return r;
    }

    /// <summary>Verkleinert durch Mitteln der Fläche, das bleibt auf wenigen Pixeln am klarsten. Vergrößert mit weichen Übergängen.</summary>
    private static SKBitmap Render(SKBitmap src, int w, int h)
    {
        var dst = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (w > src.Width || h > src.Height)
        {
            using var c = new SKCanvas(dst);
            c.Clear();
            using var img = SKImage.FromBitmap(src);
            c.DrawImage(img, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            return dst;
        }
        ReadOnlySpan<byte> p = src.GetPixelSpan();
        var o = new byte[w * h * 4];
        double kx = (double)src.Width / w, ky = (double)src.Height / h;
        Span<double> sum = stackalloc double[4];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
        {
            double x0 = x * kx, x1 = Math.Min(src.Width, x0 + kx), y0 = y * ky, y1 = Math.Min(src.Height, y0 + ky), area = 0;
            sum.Clear();
            for (var sy = (int)y0; sy < y1; sy++)
            {
                var fy = Math.Min(sy + 1, y1) - Math.Max(sy, y0);
                for (var sx = (int)x0; sx < x1; sx++)
                {
                    var f = fy * (Math.Min(sx + 1, x1) - Math.Max(sx, x0));
                    var i = sy * src.RowBytes + sx * 4;
                    for (var k = 0; k < 4; k++) sum[k] += p[i + k] * f;
                    area += f;
                }
            }
            for (var k = 0; k < 4; k++) o[(y * w + x) * 4 + k] = (byte)Math.Clamp((sum[k] / area).Rounded(), 0, 255);
        }
        System.Runtime.InteropServices.Marshal.Copy(o, 0, dst.GetPixels(), o.Length);
        return dst;
    }

    /// <summary>Passt ein Bild auf schwarzem Grund in die Displaygröße ein.</summary>
    public static PixelBuffer Fit(SKBitmap image, DisplaySize size, ScaleMode mode, bool smooth)
    {
        double W = size.Width, H = size.Height, sx = W / image.Width, sy = H / image.Height;
        if (mode == ScaleMode.Fill) sx = sy = Math.Max(sx, sy);
        if (mode == ScaleMode.Fit) sx = sy = Math.Min(sx, sy);
        int dw = Math.Max(1, (int)(image.Width * sx).Rounded()), dh = Math.Max(1, (int)(image.Height * sy).Rounded());
        int left = (int)((W - dw) / 2).Rounded(), top = (int)((H - dh) / 2).Rounded();
        // Nur den sichtbaren Teil berechnen: Ein sehr schmales Bild würde sonst riesig.
        var scaled = smooth && (long)dw * dh <= 4_000_000 ? Render(image, dw, dh) : null;
        var p = (scaled ?? image).GetPixelSpan();
        var row = (scaled ?? image).RowBytes;
        var o = new PixelBuffer(size);
        for (var y = Math.Max(0, top); y < Math.Min(size.Height, top + dh); y++) for (var x = Math.Max(0, left); x < Math.Min(size.Width, left + dw); x++)
        {
            int px = x - left, py = y - top;
            if (scaled == null) { px = Math.Min(image.Width - 1, (int)((px + 0.5) * image.Width / dw)); py = Math.Min(image.Height - 1, (int)((py + 0.5) * image.Height / dh)); }
            var i = py * row + px * 4;
            o[x, y] = new(p[i], p[i + 1], p[i + 2]); // vormultipliziert, also bereits auf Schwarz
        }
        scaled?.Dispose();
        return o;
    }
}

public sealed record TextStyle(string FontName = PixelFont.Large, bool Bold = false, double Scale = 1, int YOffset = 0, double Threshold = 110);

/// <summary>Text als Folge fertiger Protokollblöcke plus dem dazugehörigen Pixelstreifen für die Vorschau.</summary>
public sealed class RenderedText
{
    public List<byte[]> Items { get; } = [];
    public PixelBuffer Strip { get; }
    public bool IsTooLong => Items.Count > 255;

    public RenderedText(string text, TextStyle style, int h, RGB color, RGB? background)
    {
        var bg = background ?? RGB.Black;
        var chunk = h <= 20 ? 8 : 16;
        var parts = new List<PixelBuffer>();
        var segments = new List<(string Text, bool Emoji)>();
        foreach (var ch in PixelFont.Characters(text.ReplaceLineEndings(" ")))
        {
            if (Emoji.Is(ch)) segments.Add((ch, true));
            else if (segments.Count > 0 && !segments[^1].Emoji) segments[^1] = (segments[^1].Text + ch, false);
            else segments.Add((ch, false));
        }
        foreach (var seg in segments)
        {
            if (seg.Emoji)
            {
                var img = DrawEmoji(seg.Text, h);
                parts.Add(img);
                var jpeg = Jpeg(img);
                Items.Add([(byte)(h >= 32 ? 9 : 8), .. Bytes.Le((uint)jpeg.Length, 2), 0, .. jpeg]);
                continue;
            }
            var mask = Mask(seg.Text, style, h, chunk);
            var colored = new PixelBuffer(mask.Width, h, bg);
            for (var i = 0; i < mask.Pixels.Length; i++) if (mask.Pixels[i].R > 0) colored.Pixels[i] = color;
            parts.Add(colored);
            for (var x0 = 0; x0 < mask.Width; x0 += chunk)
            {
                // Opcode: Bit 1 = große Schrift, Bit 0 = doppelte Breite (nutzen wir nicht).
                var d = new List<byte> { (byte)(h >= 32 ? 2 : chunk == 16 ? 1 : 0), color.R, color.G, color.B };
                for (var y = 0; y < h; y++) for (var bx = 0; bx < chunk; bx += 8) // niederwertigstes Bit = linkes Pixel
                {
                    var v = 0;
                    for (var k = 0; k < 8; k++) if (mask[x0 + bx + k, y].R > 0) v |= 1 << k;
                    d.Add((byte)v);
                }
                Items.Add([.. d]);
            }
        }
        Strip = new(Math.Max(1, parts.Sum(p => p.Width)), h, bg);
        var at = 0;
        foreach (var p in parts)
        {
            for (var y = 0; y < h; y++) for (var x = 0; x < p.Width; x++) Strip[at + x, y] = p[x, y];
            at += p.Width;
        }
    }

    private static PixelBuffer Mask(string text, TextStyle s, int h, int multipleOf)
    {
        if (PixelFont.IsPixel(s.FontName)) return PixelFont.Mask(text, s, h, multipleOf);
        var main = SKTypeface.FromFamilyName(s.FontName, s.Bold ? SKFontStyle.Bold : SKFontStyle.Normal) ?? SKTypeface.Default;
        SKFont Make(SKTypeface face, float size) => new(face, size) { Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.Slight, Embolden = s.Bold && face.FontWeight < 600 };
        using var probe = Make(main, 100); // Ober- und Unterlänge sollen bei 100 % genau passen
        var size = (float)(h * 100 / (probe.Metrics.Descent - probe.Metrics.Ascent) * s.Scale);
        // Zeichen, die der Schrift fehlen, übernimmt eine andere Schrift des Systems.
        var runs = new List<(string Text, SKTypeface Face)>();
        foreach (var ch in PixelFont.Characters(text))
        {
            var rune = ch.EnumerateRunes().First().Value;
            var face = main.ContainsGlyph(rune) ? main : SKFontManager.Default.MatchCharacter(rune) ?? main;
            if (runs.Count > 0 && runs[^1].Face.Handle == face.Handle) runs[^1] = (runs[^1].Text + ch, runs[^1].Face); else runs.Add((ch, face));
        }
        var shaped = runs.Select(r => { var f = Make(r.Face, size); var shaper = new SKShaper(r.Face); return (Font: f, Shaper: shaper, r.Text, Width: shaper.Shape(r.Text, f).Width); }).ToList();
        var width = Math.Max(1, (int)Math.Ceiling(shaped.Sum(r => r.Width)) + 1);
        using var bitmap = new SKBitmap(new SKImageInfo((width + multipleOf - 1) / multipleOf * multipleOf, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.White, IsAntialias = true })
        {
            c.Clear(SKColors.Black);
            using var font = Make(main, size);
            double up = -font.Metrics.Ascent, down = font.Metrics.Descent;
            var baseline = h - (int)((h - (up + down)) / 2 + down).Rounded() - s.YOffset;
            float x = 0;
            foreach (var r in shaped) { c.DrawShapedText(r.Shaper, r.Text, x, baseline, r.Font, paint); x += r.Width; r.Shaper.Dispose(); r.Font.Dispose(); }
        }
        var o = new PixelBuffer(bitmap.Width, h);
        var p = bitmap.GetPixelSpan();
        for (var y = 0; y < h; y++) for (var x = 0; x < o.Width; x++) if (p[y * bitmap.RowBytes + x * 4] > s.Threshold) o[x, y] = RGB.White;
        return o;
    }

    private static PixelBuffer DrawEmoji(string e, int h)
    {
        // Groß zeichnen und dann verkleinern: Die Emoji haben je nach Größe ungleiche Ränder.
        using var face = SKTypeface.FromFamilyName(OperatingSystem.IsMacOS() ? "Apple Color Emoji" : "Segoe UI Emoji")
            ?? SKFontManager.Default.MatchCharacter(e.EnumerateRunes().First().Value) ?? SKTypeface.Default;
        using var font = new SKFont(face, 128);
        using var shaper = new SKShaper(face);
        const int big = 320;
        using var b = new SKBitmap(new SKImageInfo(big, big, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(b))
        using (var paint = new SKPaint { Color = SKColors.White, IsAntialias = true }) { c.Clear(); c.DrawShapedText(shaper, e, 48, 200, font, paint); }
        int x0 = big, y0 = big, x1 = -1, y1 = -1;
        var p = b.GetPixelSpan();
        for (var y = 0; y < big; y++) for (var x = 0; x < big; x++) if (p[y * b.RowBytes + x * 4 + 3] > 8) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        if (x1 < 0) return new(h, h);
        using var cut = new SKBitmap(new SKImageInfo(x1 - x0 + 1, y1 - y0 + 1, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(cut)) { c.Clear(); c.DrawBitmap(b, -x0, -y0); }
        return SourceMedia.Fit(cut, new(h, h), ScaleMode.Fit, true);
    }

    /// <summary>JPEG wie in der Referenz: ohne APP-Blöcke, Quantisierungstabellen zuerst, volle Farbauflösung (4:4:4).</summary>
    internal static byte[] Jpeg(PixelBuffer img)
    {
        using var bmp = new SKBitmap(new SKImageInfo(img.Width, img.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var raw = img.Pixels.SelectMany(c => new byte[] { c.R, c.G, c.B, 255 }).ToArray();
        System.Runtime.InteropServices.Marshal.Copy(raw, 0, bmp.GetPixels(), raw.Length);
        using var pix = bmp.PeekPixels();
        using var data = pix.Encode(new SKJpegEncoderOptions(100, SKJpegEncoderDownsample.Downsample444, SKJpegEncoderAlphaOption.Ignore));
        var b = data.ToArray();
        List<byte> tables = [], rest = [];
        var i = 2;
        while (i + 4 <= b.Length && b[i] == 0xFF && b[i + 1] != 0xDA)
        {
            var end = i + 2 + (b[i + 2] << 8) + b[i + 3];
            if (end > b.Length) break;
            if (b[i + 1] == 0xDB) tables.AddRange(b[i..end]); else if (b[i + 1] is < 0xE0 or > 0xEF) rest.AddRange(b[i..end]);
            i = end;
        }
        return [0xFF, 0xD8, .. tables, .. rest, .. b[i..]];
    }
}

/// <summary>Text als Bild bzw. Laufschrift-GIF, unabhängig von der Textfunktion des Displays.</summary>
public static class TextGraphic
{
    public static PixelBuffer Still(PixelBuffer strip, DisplaySize size, RGB background, int? offset = null)
    {
        var o = new PixelBuffer(size.Width, size.Height, background);
        int x0 = offset ?? Math.Max(0, (size.Width - strip.Width) / 2), y0 = (size.Height - strip.Height) / 2;
        for (var y = 0; y < strip.Height; y++) for (var x = Math.Max(0, x0); x < Math.Min(size.Width, x0 + strip.Width); x++) o[x, y + y0] = strip[x - x0, y];
        return o;
    }
    public static Frame[] Scroll(PixelBuffer strip, DisplaySize size, RGB background, int speed, bool toRight)
    {
        var distance = size.Width + strip.Width;
        // Höchstens rund 250 Bilder, damit die Übertragung kurz bleibt.
        var step = Math.Max(1, (int)Math.Ceiling(distance / 250.0));
        var delay = Math.Max(0.03, 0.15 - 0.12 * speed / 100);
        return [.. Enumerable.Range(0, (distance + step - 1) / step).Select(i => i * step).Select(d => new Frame(Still(strip, size, background, toRight ? d - strip.Width : size.Width - d), delay))];
    }
}
