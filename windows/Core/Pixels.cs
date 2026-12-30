using System.IO.Compression;
using System.Text;

namespace PixelDisplay.Core;

public readonly record struct RGB(byte R, byte G, byte B)
{
    public static readonly RGB Black = new(0, 0, 0), White = new(255, 255, 255);
    public RGB Scaled(double f) => new((byte)(R * f), (byte)(G * f), (byte)(B * f));
    public static RGB From(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
    public int Hex => R << 16 | G << 8 | B;
}

public enum ScaleMode { Fill, Fit, Stretch }

public sealed class PixelBuffer : IEquatable<PixelBuffer>
{
    public int Width { get; }
    public int Height { get; }
    public RGB[] Pixels { get; }

    public PixelBuffer(int w, int h, RGB fill = default) { Width = w; Height = h; Pixels = new RGB[w * h]; if (fill != default) Array.Fill(Pixels, fill); }
    public PixelBuffer(DisplaySize s) : this(s.Width, s.Height) { }
    public PixelBuffer Clone() { var n = new PixelBuffer(Width, Height); Pixels.CopyTo(n.Pixels, 0); return n; }

    public RGB this[int x, int y] { get => Pixels[y * Width + x]; set => Pixels[y * Width + x] = value; }
    public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public void Set(int x, int y, RGB c) { if (Contains(x, y)) this[x, y] = c; }
    public void Text(string s, int x, int y, RGB color, int scale = 1)
    {
        var (w, h, on) = PixelFont.Bitmap(s, scale);
        for (var j = 0; j < h; j++) for (var i = 0; i < w; i++) if (on[j * w + i]) Set(x + i, y + j, color);
    }
    /// <summary>Zeichnet eine Figur aus Textzeilen; Zeichen ohne Farbe bleiben durchsichtig.</summary>
    internal void Sprite(IEnumerable<string> rows, int x, int y, Palette colors)
    {
        var j = 0;
        foreach (var r in rows) { for (var i = 0; i < r.Length; i++) if (colors.TryGet(r[i], out var c)) Set(x + i, y + j, c); j++; }
    }

    public bool Equals(PixelBuffer? o) => o is not null && Width == o.Width && Height == o.Height && Pixels.AsSpan().SequenceEqual(o.Pixels);
    public override bool Equals(object? o) => Equals(o as PixelBuffer);
    public override int GetHashCode() => HashCode.Combine(Width, Height, Pixels.Length);

    /// <summary>Bewusst minimales PNG (IHDR, IDAT, IEND): Zusatzblöcke können einfache Decoder stören.</summary>
    public byte[] Png
    {
        get
        {
            var raw = new byte[Height * (Width * 3 + 1)];
            var p = 0;
            for (var y = 0; y < Height; y++)
            {
                raw[p++] = 0;
                for (var x = 0; x < Width; x++) { var c = this[x, y]; raw[p++] = c.R; raw[p++] = c.G; raw[p++] = c.B; }
            }
            using var packed = new MemoryStream();
            using (var z = new ZLibStream(packed, CompressionLevel.Optimal, true)) z.Write(raw);
            return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
                .. Chunk("IHDR", [.. Bytes.Be((uint)Width), .. Bytes.Be((uint)Height), 8, 2, 0, 0, 0]), .. Chunk("IDAT", packed.ToArray()), .. Chunk("IEND", [])];
        }
    }
    private static byte[] Chunk(string type, byte[] d)
    {
        byte[] body = [.. Encoding.ASCII.GetBytes(type), .. d];
        return [.. Bytes.Be((uint)d.Length), .. body, .. Bytes.Be(Bytes.Crc32(body))];
    }
}

/// <summary>Farben einer Figur: je Zeichen in <c>keys</c> eine Farbe.</summary>
internal sealed class Palette(string keys, params RGB[] colors)
{
    public bool TryGet(char ch, out RGB c) { var i = keys.IndexOf(ch); c = i < 0 ? default : colors[i]; return i >= 0; }
}

public sealed record Frame(PixelBuffer Image, double Delay);

public static class Gif
{
    /// <summary>Jedes Einzelbild wird vollständig und deckend geschrieben, das verkraftet die Display-Firmware am besten.</summary>
    public static byte[] Encode(IReadOnlyList<Frame> frames)
    {
        if (frames.Count == 0) return [];
        int w = frames[0].Image.Width, h = frames[0].Image.Height;
        var o = new List<byte>();
        o.AddRange("GIF89a"u8); o.AddRange(U16(w)); o.AddRange(U16(h)); o.AddRange([0xF7, 0, 0]);
        // Reichen 256 Farben für die ganze Animation, genügt eine gemeinsame Palette.
        var lookup = new Dictionary<RGB, byte>();
        var shared = new List<RGB>();
        var fits = true;
        foreach (var c in frames.SelectMany(f => f.Image.Pixels))
        {
            if (lookup.ContainsKey(c)) continue;
            if (shared.Count == 256) { fits = false; break; }
            lookup[c] = (byte)shared.Count; shared.Add(c);
        }
        for (var i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            var (palette, indices) = fits ? (shared, Array.ConvertAll(f.Image.Pixels, c => lookup[c])) : Quantize(f.Image.Pixels);
            var table = new byte[768];
            for (var k = 0; k < palette.Count; k++) { table[k * 3] = palette[k].R; table[k * 3 + 1] = palette[k].G; table[k * 3 + 2] = palette[k].B; }
            if (i == 0) { o.AddRange(table); o.AddRange([0x21, 0xFF, 11]); o.AddRange("NETSCAPE2.0"u8); o.AddRange([3, 1, 0, 0, 0]); }
            o.AddRange([0x21, 0xF9, 4, 0x04]); o.AddRange(U16(Math.Max(2, (int)(f.Delay * 100).Rounded()))); o.AddRange([0, 0]);
            o.AddRange([0x2C, 0, 0, 0, 0]); o.AddRange(U16(w)); o.AddRange(U16(h));
            if (i == 0 || fits) o.Add(0); else { o.Add(0x87); o.AddRange(table); }
            o.Add(8);
            foreach (var part in Lzw(indices).Chunk(255)) { o.Add((byte)part.Length); o.AddRange(part); }
            o.Add(0);
        }
        o.Add(0x3B);
        return [.. o];
    }
    private static byte[] U16(int v) => Bytes.Le((uint)v, 2);

    internal static byte[] Lzw(byte[] data)
    {
        var o = new List<byte>();
        uint acc = 0, next = 258;
        int bits = 0, size = 9;
        var dict = new Dictionary<uint, uint>();
        void Emit(uint code)
        {
            acc |= code << bits; bits += size;
            while (bits >= 8) { o.Add((byte)acc); acc >>= 8; bits -= 8; }
        }
        Emit(256);
        if (data.Length == 0) { Emit(257); o.Add((byte)acc); return [.. o]; }
        uint cur = data[0];
        foreach (var v in data.AsSpan(1))
        {
            var key = cur << 8 | v;
            if (dict.TryGetValue(key, out var hit)) { cur = hit; continue; }
            Emit(cur);
            if (next < 4096)
            {
                dict[key] = next;
                if (next == 1u << size) size++;
                next++;
            }
            else { Emit(256); dict.Clear(); next = 258; size = 9; }
            cur = v;
        }
        Emit(cur);
        // Der Decoder legt nach dem letzten Code noch einen Eintrag an.
        if (next == 1u << size && size < 12) size++;
        Emit(257);
        if (bits > 0) o.Add((byte)acc);
        return [.. o];
    }

    /// <summary>Exakte Palette bis 256 Farben, darüber Median-Cut.</summary>
    internal static (List<RGB>, byte[]) Quantize(RGB[] px)
    {
        var counts = new Dictionary<RGB, int>();
        foreach (var p in px) counts[p] = counts.GetValueOrDefault(p) + 1;
        static int Channel(RGB c, int i) => i == 0 ? c.R : i == 1 ? c.G : c.B;
        static (RGB[] Colors, int Axis, int Range) Box(RGB[] colors)
        {
            int axis = 0, range = -1;
            for (var i = 0; i < 3; i++) { var r = colors.Max(c => Channel(c, i)) - colors.Min(c => Channel(c, i)); if (r > range) { range = r; axis = i; } }
            return (colors, axis, range);
        }
        var boxes = new List<(RGB[] Colors, int Axis, int Range)>();
        if (counts.Count <= 256) boxes.AddRange(counts.Keys.Select(c => (new[] { c }, 0, 0)));
        else
        {
            boxes.Add(Box([.. counts.Keys]));
            while (boxes.Count < 256)
            {
                var i = 0;
                for (var k = 1; k < boxes.Count; k++) if (boxes[k].Range > boxes[i].Range) i = k;
                if (boxes[i].Range <= 0) break;
                var box = boxes[i]; boxes.RemoveAt(i);
                var sorted = box.Colors.OrderBy(c => Channel(c, box.Axis)).ToArray();
                int half = sorted.Sum(c => counts[c]) / 2, acc = 0, cut = 1;
                for (var k = 0; k < sorted.Length; k++) { acc += counts[sorted[k]]; if (acc >= half) { cut = k + 1; break; } }
                cut = Math.Min(Math.Max(cut, 1), sorted.Length - 1);
                boxes.Add(Box(sorted[..cut])); boxes.Add(Box(sorted[cut..]));
            }
        }
        var palette = new List<RGB>();
        var index = new Dictionary<RGB, byte>();
        for (var i = 0; i < boxes.Count; i++)
        {
            var colors = boxes[i].Colors;
            var n = colors.Sum(c => counts[c]);
            byte Mean(int ch) => (byte)((colors.Sum(c => (long)Channel(c, ch) * counts[c]) + n / 2) / n);
            palette.Add(new(Mean(0), Mean(1), Mean(2)));
            foreach (var c in colors) index[c] = (byte)i;
        }
        return (palette, Array.ConvertAll(px, c => index[c]));
    }
}

public static class Rounding
{
    /// <summary>Kaufmännisch runden wie Swift, .NET rundet sonst zur geraden Zahl.</summary>
    public static double Rounded(this double v) => Math.Round(v, MidpointRounding.AwayFromZero);
}
