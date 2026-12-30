using System.Text.Json;
using System.Text.RegularExpressions;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace PixelDisplay.Core;

/// <summary>Schließt Lücken zwischen Speicherplätzen, damit nachfolgende Inhalte aufrücken.</summary>
public static class SlotGaps
{
    /// <summary>Der nächste Umzug oder null. <c>occupied</c> beginnt bei Platz 1, null heißt unbekannt.
    /// Ab dem ersten unbekannten Platz bleibt alles, wie es ist: Dort könnte ein Inhalt vom iPhone liegen.</summary>
    public static (int From, int To)? NextMove(IEnumerable<bool?> occupied)
    {
        var known = occupied.TakeWhile(o => o != null).Select(o => o!.Value).ToList();
        var gap = known.IndexOf(false);
        if (gap < 0) return null;
        var next = known.IndexOf(true, gap);
        return next < 0 ? null : (next + 1, gap + 1);
    }
}

/// <summary>Auslastung der Claude-Limits in Prozent.</summary>
public sealed record ClaudeUsage(double? Session, double? Week, string? SessionReset, string? WeekReset)
{
    public static readonly ClaudeUsage Empty = new(null, null, null, null);

    /// <summary>Liest die Textausgabe von <c>claude -p "/usage"</c>, z. B. „Current session: 18% used · resets 11:50pm“.</summary>
    public static ClaudeUsage? Parse(string report)
    {
        var lines = report.Split('\n').Select(l => l.Trim()).ToArray();
        (double, string?)? Find(string label)
        {
            var i = Array.FindIndex(lines, l => l.StartsWith(label, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return null;
            // Der Wert steht in derselben oder einer der nächsten zwei Zeilen, aber nie hinter dem nächsten Limit.
            var block = string.Join('\n', [lines[i], .. lines.Skip(i + 1).Take(2).TakeWhile(l => !l.StartsWith("current ", StringComparison.OrdinalIgnoreCase))]);
            var m = Regex.Match(block, @"[0-9]+(\.[0-9]+)?(?=\s?% used)");
            if (!m.Success) return null;
            var r = Regex.Match(block, @"resets ([^\n]*)", RegexOptions.IgnoreCase);
            return (Math.Min(100, double.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)), r.Success ? r.Groups[1].Value : null);
        }
        var s = Find("current session");
        var w = Find("current week (all models)") ?? Find("current week");
        return s == null && w == null ? null : new(s?.Item1, w?.Item1, s?.Item2, w?.Item2);
    }

    internal static RGB Color(double percent) => percent >= 85 ? new(255, 30, 20) : percent >= 60 ? new(255, 170, 0) : new(0, 210, 80);

    /// <summary>Zwei Zeilen: Kürzel, Balken, Prozent. Entworfen für 64 × 16, größere Displays skalieren ganzzahlig.</summary>
    public PixelBuffer Image(DisplaySize size)
    {
        int k = Math.Max(1, Math.Min(size.Width / 64, size.Height / 16)), w = size.Width / k, top = (size.Height - 16 * k) / 2;
        var o = new PixelBuffer(size);
        foreach (var (i, name, value) in new[] { (0, "5h", Session), (1, "1w", Week) })
        {
            var y = top + i * 9 * k;
            o.Text(name, 0, y, new(217, 119, 87), k);
            var label = value is { } v ? $"{(int)v.Rounded()}%" : "--";
            // Unter 64 Pixel Breite bleibt kein Platz für den Balken.
            o.Text(label, size.Width - PixelFont.Width(label, k), y, value == null ? new(120, 120, 120) : RGB.White, k);
            int x0 = 13, len = w - x0 - 25;
            if (len < 8) continue;
            var filled = value is > 0 ? Math.Max(1, (int)(len * value.Value / 100).Rounded()) : 0;
            for (var x = 0; x < len; x++) for (var dy = 1; dy < 6; dy++)
            {
                var c = x < filled ? Color(value ?? 0) : new RGB(28, 28, 34);
                for (var a = 0; a < k; a++) for (var b = 0; b < k; b++) o.Set((x0 + x) * k + a, y + dy * k + b, c);
            }
        }
        return o;
    }
}

/// <summary>Eine Veröffentlichung auf GitHub, die sich als Update eignet.</summary>
public sealed record Release(string Version, string Page, string File, string Signature)
{
    /// <summary>Öffentlicher Teil des Schlüssels, derselbe wie in Update.swift.</summary>
    public const string PublicKey = "82c+8N0lGsy+ZlNo34q2aF1+cDveiXbH6teygVJwp1A=";

    /// <summary>Liest die Antwort von „releases/latest“. null, wenn EXE oder Unterschrift fehlen.</summary>
    public static Release? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var a = doc.RootElement;
            bool Flag(string n) => a.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True;
            if (Flag("draft") || Flag("prerelease")) return null;
            var assets = a.GetProperty("assets").EnumerateArray().Select(x => (Name: x.GetProperty("name").GetString()!, Url: x.GetProperty("browser_download_url").GetString()!)).ToList();
            var file = assets.FirstOrDefault(x => x.Name.EndsWith(".exe"));
            var sign = assets.FirstOrDefault(x => x.Name == file.Name + ".sig");
            var tag = a.GetProperty("tag_name").GetString()!;
            var version = tag.StartsWith('v') ? tag[1..] : tag;
            return file.Name == null || sign.Name == null || Parts(version) == null ? null : new(version, a.GetProperty("html_url").GetString()!, file.Url, sign.Url);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }
    private static int[]? Parts(string s)
    {
        var p = s.Split('.').Select(x => int.TryParse(x, System.Globalization.NumberStyles.None, null, out var n) ? n : -1).ToArray();
        return p.Contains(-1) ? null : p;
    }
    /// <summary>Vergleicht Zahl für Zahl: 0.807 &lt; 0.810 &lt; 1.0. Unlesbares gilt nie als neuer.</summary>
    public static bool IsNewer(string a, string b)
    {
        if (Parts(a) is not { } x || Parts(b) is not { } y) return false;
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
            if (p != q) return p > q;
        }
        return false;
    }
    public static bool IsGenuine(byte[] file, string signature, string key = PublicKey)
    {
        try
        {
            var v = new Ed25519Signer();
            v.Init(false, new Ed25519PublicKeyParameters(Convert.FromBase64String(key)));
            v.BlockUpdate(file, 0, file.Length);
            return v.VerifySignature(Convert.FromBase64String(signature.Trim()));
        }
        catch (Exception e) when (e is FormatException or ArgumentException) { return false; }
    }
}

/// <summary>Selbst angelegter Countdown, z. B. für Geburtstage oder den Urlaub.</summary>
public sealed record CustomCountdown
{
    public enum Symbol { Cake, Gift, Heart, Star, Palm, Plane, None }
    public const int MaxName = 30;
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public DateOnly Date { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public bool Yearly { get; init; } = true;
    public Symbol Icon { get; init; }

    /// <summary>Den 29. Februar feiern andere Jahre am 1. März, wie in der Mac-App.</summary>
    private static DateOnly Day(int y, int m, int d) => new DateOnly(y, m, 1).AddDays(d - 1);
    /// <summary>Tage bis zum Datum, bei jährlichen bis zur nächsten Wiederkehr. Negativ: schon vorbei.</summary>
    public int Days(DateOnly? today = null)
    {
        var now = today ?? DateOnly.FromDateTime(DateTime.Today);
        var target = Date;
        if (Yearly) { target = Day(now.Year, Date.Month, Date.Day); if (target < now) target = Day(now.Year + 1, Date.Month, Date.Day); }
        return target.DayNumber - now.DayNumber;
    }
    [System.Text.Json.Serialization.JsonIgnore] public string PresetId => $"countdown-{Id.ToString().ToUpperInvariant()}";
    [System.Text.Json.Serialization.JsonIgnore] public Preset Preset => new(PresetId, s => Frames(s), true, Name);

    private static readonly Palette Colors = new("rgbypwoc", Preset.Red, Preset.Leaf, Preset.Brown, Preset.Gold, Preset.Pink, new(235, 235, 245), Preset.Orange, new(150, 180, 210));
    private static readonly Dictionary<Symbol, string[]> Sprites = new()
    {
        [Symbol.Cake] = [".....y.....", ".....o.....", ".....w.....", "..wwwwwww..", "..wpwpwpw..", "..bbbbbbb..", "wwwwwwwwwww", "wpwwpwpwwpw", "bbbbbbbbbbb", "bbbbbbbbbbb", "ccccccccccc"],
        [Symbol.Gift] = ["..yy...yy..", ".y..y.y..y.", "..yyyyyyy..", "rrrrryrrrrr", "rrrrryrrrrr", "yyyyyyyyyyy", ".rrrryrrrr.", ".rrrryrrrr.", ".rrrryrrrr.", ".rrrryrrrr."],
        [Symbol.Heart] = ["..rr...rr..", ".rrrr.rrrr.", "rrwrrrrrrrr", "rrrrrrrrrrr", "rrrrrrrrrrr", ".rrrrrrrrr.", "..rrrrrrr..", "...rrrrr...", "....rrr....", ".....r....."],
        [Symbol.Star] = [".....y.....", ".....y.....", "....yyy....", "....yyy....", "yyyyyyyyyyy", ".yyyyyyyyy.", "..yyyyyyy..", "...yyyyy...", "..yyyyyyy..", "..yyy.yyy..", ".yy.....yy."],
        [Symbol.Palm] = ["..ggg.ggg..", ".ggggggggg.", "gg..gbg..gg", "g...gb.g..g", "....b......", "....b......", "....b......", "...bb......", "...b.......", ".yyyyyyyyy.", "yyyyyyyyyyy"],
        [Symbol.Plane] = ["....ww.....", "....www....", ".....www...", "w....www...", "ww...www...", "wwwwwwwwwww", "ww...www...", "w....www...", ".....www...", "....www....", "....ww....."],
    };

    /// <summary>Oben der Name, der bei Überlänge durchläuft, darunter die Tage. Am Tag selbst regnet es Konfetti.</summary>
    public Frame[] Frames(DisplaySize s, DateOnly? today = null)
    {
        int n = Days(today), block = Math.Min(64, s.Width);
        var sprite = Sprites.GetValueOrDefault(Icon);
        int left = (s.Width - block) / 2 + (sprite == null ? 0 : 13), room = (s.Width - block) / 2 + block - left;
        var wording = n switch
        {
            0 => Localization.Say("heute!"),
            1 => Localization.Say("morgen"),
            > 1 => Localization.Say("in {n} Tagen|{n} Tage", ("n", n)),
            -1 => Localization.Say("gestern"),
            _ => Localization.Say("vor {n} Tagen|+{n} Tage", ("n", -n)),
        };
        var line = wording.FirstOrDefault(w => PixelFont.Width(w) <= room) ?? wording[^1];
        var nameWidth = PixelFont.Width(Name);
        var scrolls = nameWidth > room;
        // Zwei Pixel je Bild, das spart Daten. Der Umlauf ist ein Vielfaches von acht, damit auch das Symbol nahtlos wippt.
        var count = scrolls ? (nameWidth + 16 + 15) / 16 * 8 : n == 0 ? s.Height * 2 : 32;
        return Preset.Loop(s, count, (b, t) =>
        {
            var y = Preset.Top(b);
            if (n == 0 && !scrolls) Preset.Confetti(b, t, 40);
            var color = n == 0 && t / 4 % 2 == 0 ? Preset.Gold : RGB.White;
            if (scrolls)
            {
                for (var k = 0; k <= 1; k++) b.Text(Name, left - t * 2 + k * count * 2, y, color);
                Preset.Fill(b, 0, left, 0, b.Height, RGB.Black);
                Preset.Fill(b, left + room, b.Width, 0, b.Height, RGB.Black);
            }
            else b.Text(Name, left + (room - nameWidth) / 2, y, color);
            b.Text(line, left + (room - PixelFont.Width(line)) / 2, y + 9, n == 0 ? Preset.Pink : Preset.Gold);
            if (sprite != null) b.Sprite(sprite, left - 13, y + 3 + Preset.Pick(t / 2 % 4, 0, 0, 1, 1), Colors);
        });
    }
}
