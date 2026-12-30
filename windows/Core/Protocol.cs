// iPixel-Bluetooth-Protokoll, entspricht Sources/PixelCore/Protocol.swift.
// Byte-Formate nach pypixelcolor (MIT, (c) 2025 Lucas Balmès),
// https://github.com/lucagoc/pypixelcolor
namespace PixelDisplay.Core;

public readonly record struct DisplaySize(int Width, int Height)
{
    public string Label => $"{Width} × {Height}";
    /// <summary>Texthöhe, die das Display für seine eigene Textfunktion erwartet.</summary>
    public int CharHeight => Height <= 20 ? 16 : Height;

    internal static readonly Dictionary<byte, DisplaySize> ByDeviceType = new()
    {
        [128] = new(64, 64), [129] = new(32, 32), [130] = new(32, 16), [131] = new(64, 16),
        [132] = new(96, 16), [133] = new(64, 20), [134] = new(128, 32), [135] = new(144, 16),
        [136] = new(192, 16), [137] = new(48, 24), [138] = new(64, 32), [139] = new(96, 32),
        [140] = new(128, 32), [141] = new(96, 32), [142] = new(160, 32), [143] = new(192, 32),
        [144] = new(256, 32), [145] = new(320, 32), [146] = new(384, 32), [147] = new(448, 32),
    };
    public static readonly DisplaySize[] All = [.. ByDeviceType.Values.Distinct().OrderBy(s => s.Height).ThenBy(s => s.Width)];
}

/// <summary>Antworten, die das Display über den Notify-Kanal schickt.</summary>
public abstract record Reply
{
    public sealed record Ack(bool Final) : Reply;
    /// <summary>Size ist null, wenn der Gerätetyp unbekannt ist.</summary>
    public sealed record Info(byte Type, DisplaySize? Size) : Reply;
    public sealed record Firmware(string Mcu, string Radio) : Reply;
    public sealed record Other : Reply;

    public static Reply Parse(byte[] b)
    {
        if (b.Length < 5) return new Other();
        if (b[0] == 5) return b[4] switch { 0 or 1 => new Ack(false), 3 => new Ack(true), _ => new Other() };
        if (b[2] == 1 && b[3] == 0x80) return new Info(b[4], DisplaySize.ByDeviceType.TryGetValue(b[4], out var s) ? s : null);
        if (b.Length >= 8 && b[2] == 5 && b[3] == 0x80) return new Firmware($"{b[4]}.{b[5]:00}", $"{b[6]}.{b[7]:00}");
        return new Other();
    }
}

public enum AckMode { None, Each, EachAndFinal }

public sealed class Command
{
    public IReadOnlyList<byte[]> Windows { get; }
    public AckMode Ack { get; }
    internal Command(byte[] bytes, AckMode ack = AckMode.Each) { Windows = [bytes]; Ack = ack; }
    internal Command(IReadOnlyList<byte[]> windows) { Windows = windows; Ack = AckMode.EachAndFinal; }

    /// <summary>Derselbe Inhalt für einen anderen Speicherplatz. Die Platznummer steht in jedem Fenster an Stelle 14, die Prüfsumme gilt nur den Nutzdaten.</summary>
    public static Command? Moved(IReadOnlyList<byte[]>? windows, int slot)
    {
        if (windows is not { Count: > 0 } || windows.Any(w => w.Length <= 15)) return null;
        return new([.. windows.Select(w => { var b = (byte[])w.Clone(); b[14] = Clamp(slot, 0, 255); return b; })]);
    }

    public static Command DeviceInfo(DateTime? now = null)
    {
        var d = now ?? DateTime.Now;
        return new([8, 0, 1, 0x80, (byte)d.Hour, (byte)d.Minute, (byte)d.Second, 0], AckMode.None);
    }
    public static readonly Command FirmwareInfo = new([4, 0, 5, 0x80], AckMode.None);
    public static Command Power(bool on) => new([5, 0, 7, 1, B(on)]);
    public static Command Brightness(int v) => new([5, 0, 4, 0x80, Clamp(v, 0, 100)]);
    public static Command Orientation(int v) => new([5, 0, 6, 0x80, Clamp(v, 0, 3)]);
    public static readonly Command ClearAll = new([4, 0, 3, 0x80]);
    public static Command ShowSlot(int n) => new([7, 0, 8, 0x80, 1, 0, Clamp(n, 0, 255)]);
    public static Command DeleteSlot(int n) => new([7, 0, 2, 1, 1, 0, Clamp(n, 0, 255)]);
    /// <summary>0 = Stopp, 1 = Start, 2 = Pause</summary>
    public static Command Stopwatch(int action) => new([5, 0, 9, 0x80, Clamp(action, 0, 2)]);
    public static Command Scores(int a, int b) => new([8, 0, 0x0A, 0x80, Clamp(a, 0, 99), 0, Clamp(b, 0, 99), 0]);
    public static Command DrawMode(bool on) => new([5, 0, 4, 1, B(on)], AckMode.None);
    /// <summary>Koordinaten sind je ein Byte, darum nur für Displays bis 256 Pixel Breite.</summary>
    public static Command Pixel(int x, int y, RGB c) => new([10, 0, 5, 1, 0, c.R, c.G, c.B, Clamp(x, 0, 255), Clamp(y, 0, 255)], AckMode.None);
    public static Command Clock(int style, bool showDate, bool h24, DateTime? now = null)
    {
        var d = now ?? DateTime.Now;
        var weekday = ((int)d.DayOfWeek + 6) % 7 + 1; // Montag = 1
        return new([11, 0, 6, 1, Clamp(style, 0, 8), B(h24), B(showDate), (byte)(d.Year % 100), (byte)d.Month, (byte)d.Day, (byte)weekday]);
    }

    public static Command Png(byte[] file, int slot = 0) => Upload([2, 0], file, [0, Clamp(slot, 0, 255)]);
    public static Command Gif(byte[] file, int slot = 0) => Upload([3, 0], file, [2, Clamp(slot, 0, 255)]);

    public static Command Text(RenderedText t, int animation, int speed, int rainbow, RGB color, RGB? background, int slot = 0)
    {
        var d = new List<byte> { (byte)Math.Min(t.Items.Count, 255), 0, 1, 1, Clamp(animation, 0, 8), Clamp(speed, 0, 100), Clamp(rainbow, 0, 9), color.R, color.G, color.B };
        d.AddRange(background is { } b ? [1, b.R, b.G, b.B] : new byte[4]);
        foreach (var i in animation == 2 ? Enumerable.Reverse(t.Items) : t.Items) d.AddRange(i);
        return Upload([0, 1], [.. d], [0, Clamp(slot, 0, 255)]);
    }

    /// <summary>Teilt Daten in 12-KB-Fenster: Länge, Typ, Folge-Flag, Gesamtgröße, CRC32, Ziel, Nutzdaten.</summary>
    internal static Command Upload(byte[] type, byte[] payload, byte[] tail)
    {
        const int size = 12 * 1024;
        byte[] total = Bytes.Le((uint)payload.Length, 4), crc = Bytes.Le(Bytes.Crc32(payload), 4);
        var windows = new List<byte[]>();
        for (var pos = 0; pos < payload.Length; pos += size)
        {
            byte[] frame = [.. type, (byte)(pos == 0 ? 0 : 2), .. total, .. crc, .. tail, .. payload.AsSpan(pos, Math.Min(size, payload.Length - pos))];
            windows.Add([.. Bytes.Le((uint)frame.Length + 2, 2), .. frame]);
        }
        return new(windows);
    }
    private static byte B(bool on) => (byte)(on ? 1 : 0);
    internal static byte Clamp(int v, int lo, int hi) => (byte)Math.Clamp(v, lo, hi);
}

public static class Bytes
{
    public static byte[] Le(uint v, int n) => [.. Enumerable.Range(0, n).Select(i => (byte)(v >> (8 * i)))];
    public static byte[] Be(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
    private static readonly uint[] Table = [.. Enumerable.Range(0, 256).Select(i =>
    {
        var c = (uint)i;
        for (var k = 0; k < 8; k++) c = (c & 1) == 1 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    })];
    public static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var c = 0xFFFFFFFF;
        foreach (var b in bytes) c = Table[(c ^ b) & 0xFF] ^ (c >> 8);
        return ~c;
    }
}
