using static System.Math;

namespace PixelDisplay.Core;

/// <summary>Eine Saison oder ein Anlass. <c>Season</c>: Zeiträume als Monat * 100 + Tag, in denen die Kategorie von selbst aufgeklappt ist. Leer: für jeden Tag.</summary>
public sealed record PresetGroup(string Id, string Icon, (int From, int To)[] Season, IReadOnlyList<Preset> Presets)
{
    public bool IsInSeason(DateTime? date = null)
    {
        var d = date ?? DateTime.Today;
        var v = d.Month * 100 + d.Day;
        return Season.Any(s => v >= s.From && v <= s.To);
    }
}

/// <summary>Fertige Motive, entworfen für 64 × 16, entsprechend Presets.swift und PresetMotifs.swift. Auf anderen Größen steht das Motiv mittig.
/// <c>Daily</c>: zeigt jeden Tag etwas anderes und wird darum nach Mitternacht neu gesendet. <c>Title</c>: selbst gewählter Name, sonst gilt die übersetzte Kennung.</summary>
public sealed partial record Preset(string Id, Func<DisplaySize, Frame[]> Frames, bool Daily = false, string? Title = null)
{
    public string DisplayName => Title ?? Localization.Tr(Id);

    /// <summary>Im Jahreslauf, danach die Kategorien für jeden Tag.</summary>
    public static readonly PresetGroup[] Groups =
    [
        new("Silvester & Neujahr", "PartyPopper", [(1227, 1231), (101, 106)],
            [new("Guten Rutsch", s => NewYear(s)), new("Prosit Neujahr", Prosit), new("Sekt", Toast), new("Glücksbringer", Luck), new("Countdown Neujahr", s => NewYearCountdown(s), true)]),
        new("Winter", "Snowflake", [(107, 131)], [new("Schneefall", Snowfall), new("Schneemann", Snowman), new("Pinguine", Penguins), new("Skifahrer", Skier)]),
        new("Valentinstag & Liebe", "Heart", [(201, 214)], [new("Herzschlag", Heartbeat), new("Herzregen", HeartRain), new("Hab dich lieb", Love), new("Pfeil ins Herz", Arrow)]),
        new("Fasching", "DramaMasks", [(201, 228)], [new("Konfetti", ConfettiRain), new("Fasching", CarnivalText), new("Luftschlangen", Streamers), new("Clown", Clown)]),
        new("Ostern", "EggEaster", [(301, 430)], [new("Frohe Ostern", EasterText), new("Ostereier", Eggs), new("Osterhase", Bunny), new("Küken", Chick)]),
        new("Frühling & Sommer", "WhiteBalanceSunny", [(501, 831)], [new("Blumenwiese", Meadow), new("Regenschauer", Rain), new("Sonne und Meer", Sea), new("Palmenstrand", Palms)]),
        new("Herbst & Halloween", "Leaf", [(901, 1124)], [new("Blätterfall", Leaves), new("Kürbisse", Pumpkins), new("Geister", Ghosts), new("Fledermäuse", Bats), new("Happy Halloween", Halloween)]),
        new("Weihnachten", "Gift", [(1125, 1226)],
            [new("Christbaum", Tree), new("Frohe Weihnachten", Greeting), new("Schlitten", Sleigh), new("Adventkerzen", Candles), new("Lichterkette", Lights), new("Countdown", s => Countdown(s), true)]),
        new("Geburtstag & Feiern", "CakeVariant", [], [new("Alles Gute", AllTheBest), new("Geburtstagstorte", Cake), new("Luftballons", Balloons), new("Disco", Disco), new("Danke", Thanks)]),
        new("Alltag", "Coffee", [], [new("Willkommen", Welcome), new("Kaffeepause", Coffee), new("Gleich zurück", BackSoon), new("Bitte Ruhe", Quiet), new("On Air", OnAir), new("Feierabend", Beer)]),
        new("Effekte", "AutoFix", [], [new("Kaminfeuer", Fire), new("Aquarium", Aquarium), new("Regenbogen", Rainbow), new("Matrix", Matrix), new("Sternenflug", Starflight), new("Equalizer", Equalizer)]),
    ];

    internal static readonly RGB Red = new(255, 30, 30), Green = new(0, 150, 45), Gold = new(255, 200, 40), Blue = new(50, 120, 255), Snow = new(170, 190, 220),
        Pink = new(255, 60, 150), Orange = new(255, 110, 0), Cyan = new(0, 200, 230), Skin = new(255, 180, 140), Brown = new(130, 70, 25), LeafGreen = new(0, 170, 50),
        White = RGB.White, Black = RGB.Black, BatColor = new(130, 50, 210);
    internal static RGB Leaf => LeafGreen;
    private static readonly RGB[] Party = [Red, Gold, new(0, 220, 80), Blue, new(255, 60, 200), Cyan];

    internal static T Pick<T>(int i, params T[] a) => a[i];

    /// <summary>Pseudozufall ohne Zustand, damit jede Animation exakt gleich aussieht und nahtlos wiederholt.</summary>
    private static int Rnd(int a, int b)
    {
        var v = unchecked((uint)((long)a * 374761393 + (long)b * 668265263));
        v = unchecked((v ^ (v >> 13)) * 1274126177);
        return (int)((v ^ (v >> 16)) & 0x7FFFFFFF);
    }
    /// <summary>Schnee, der nach <c>2 * Höhe</c> Bildern wieder am Anfang steht.</summary>
    private static void Flakes(PixelBuffer b, int t, int count, double dim = 1)
    {
        for (var i = 0; i < count; i++)
        {
            var fast = i % 3 == 0;
            var y = (Rnd(i, 1) + (fast ? t : t / 2)) % b.Height;
            var sway = Pick((t / 4 + i) % 4, 0, 0, 1, 1);
            b.Set((Rnd(i, 2) + sway) % b.Width, y, Snow.Scaled((fast ? 1 : 0.5) * dim));
        }
    }
    internal static Frame[] Loop(DisplaySize s, int n, Action<PixelBuffer, int> draw, double delay = 0.1) =>
        [.. Enumerable.Range(0, n).Select(t => { var b = new PixelBuffer(s); draw(b, t); return new Frame(b, delay); })];
    private static void Ground(PixelBuffer b) { for (var x = 0; x < b.Width; x++) b.Set(x, b.Height - 1, Snow); }

    private static readonly int[] BigTree = [0, 1, 2, 1, 2, 3, 2, 3, 4, 5], SmallTree = [0, 1, 2, 1, 2, 3];
    private static void DrawTree(PixelBuffer b, int cx, int ground, int[] rows, int t, bool star, bool lamps = true)
    {
        var top = ground - rows.Length - 1;
        for (var dy = 0; dy < 2; dy++) for (var dx = -1; dx <= 1; dx++) if (rows.Length > 6 || dx == 0) b.Set(cx + dx, ground - 1 + dy, new(120, 60, 20));
        for (var i = 0; i < rows.Length; i++)
        {
            var half = rows[i];
            for (var dx = -half; dx <= half; dx++)
            {
                var lamp = lamps && Rnd(dx + 50, i) % 5 == 0 && half > 0;
                var lit = (Rnd(dx, i + 9) + t / 4) % 3 != 0;
                b.Set(cx + dx, top + i, lamp && lit ? Pick(Rnd(i, dx + 7) % 4, Red, Gold, Blue, new(255, 80, 200)) : Green.Scaled(dx == half ? 0.65 : 1));
            }
        }
        if (star) { b.Set(cx, top - 1, t / 4 % 2 == 0 ? White : Gold); b.Set(cx - 1, top, Gold); b.Set(cx + 1, top, Gold); b.Set(cx, top, Gold); }
    }
    private static void DrawGift(PixelBuffer b, int x, int ground, RGB box, RGB ribbon)
    {
        b.Sprite(["r.r", "...", "..."], x + 1, ground - 5, new("r", ribbon));
        b.Sprite(["bbrbb", "rrrrr", "bbrbb", "bbrbb"], x, ground - 4, new("br", box, ribbon));
    }

    private static Frame[] Tree(DisplaySize s) => Loop(s, Max(24, s.Height * 2), (b, t) =>
    {
        int cx = b.Width / 2, ground = b.Height - 2;
        Flakes(b, t, b.Width * b.Height / 45, 0.7);
        Ground(b);
        foreach (var dx in new[] { -24, 24 }) DrawTree(b, cx + dx, ground, SmallTree, t, false);
        DrawGift(b, cx - 15, ground + 1, Red, Gold); DrawGift(b, cx + 11, ground + 1, Blue, White);
        DrawTree(b, cx, ground, BigTree, t, true);
    });

    private static Frame[] Snowfall(DisplaySize s) => Loop(s, s.Height * 2, (b, t) =>
    {
        Flakes(b, t, b.Width * b.Height / 18);
        for (var x = 0; x < b.Width; x++)
        {
            var h = 1 + (Sin(x / 5.0) + Sin(x / 11.0 + 2) > 0.4 ? 1 : 0);
            for (var y = 0; y < h; y++) b.Set(x, b.Height - 1 - y, Snow);
        }
    });

    private static Frame[] Greeting(DisplaySize s) => Loop(s, s.Height * 2, (b, t) =>
    {
        Flakes(b, t, b.Width * b.Height / 40, 0.35);
        var y = (b.Height - 16) / 2;
        foreach (var (i, line) in Localization.Say("Frohe|Weihnachten").Index()) b.Text(line, (b.Width - PixelFont.Width(line)) / 2, y + i * 9, i == 0 ? Gold : new(255, 50, 40));
        foreach (var side in new[] { -1, 1 }) DrawTree(b, b.Width / 2 + side * 24, y + 6, [0, 1, 2, 3], t, false);
    });

    private static Frame[] Sleigh(DisplaySize s)
    {
        string[] deer = [".........a.a", ".........aaa", "..........bb", "b........bbr", ".bbbbbbbbbb.", ".bbbbbbbb..."];
        string[][] legs = [[".b.b...b.b..", "b..b...b..b."], ["..bb...bb...", "..b.b.b.b..."]];
        string[] santa = ["....rr......", "...rrrr.....", "..wwwwww....", ".gg.ppp.....", "ggggwwwr....", "ggggrwrrr..s", "rrrrrrrrrrrr", ".rrrrrrrrrr.", "..y.....y...", "yyyyyyyyyyyy"];
        Palette Colors(RGB r) => new("abrwgpsy", new(200, 150, 90), new(150, 85, 35), r, White, new(150, 100, 30), new(255, 180, 140), Gold, Gold);
        var total = s.Width + 46;
        return Loop(s, total / 2, (b, t) =>
        {
            for (var i = 0; i < b.Width * b.Height / 50; i++) b.Set(Rnd(i, 5) % b.Width, Rnd(i, 6) % b.Height, new RGB(200, 210, 255).Scaled((t + Rnd(i, 7)) % 12 < 3 ? 0.9 : 0.3));
            int x = t * 2 - 46, y = (b.Height - 12) / 2 + Pick(t / 3 % 4, 0, 0, 1, 1);
            b.Sprite(santa, x, y, Colors(Red));
            for (var i = 12; i < 18; i++) b.Set(x + i, y + 5, Gold.Scaled(0.6));
            foreach (var (k, dx) in new[] { 18, 33 }.Index()) // nur Rudolph vorne hat die rote Nase
                b.Sprite([.. deer, .. legs[(t / 2 + k) % 2]], x + dx, y + 1, Colors(k == 0 ? new(40, 20, 10) : Red));
        }, 0.09);
    }

    private static Frame[] Candles(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int cx = b.Width / 2, ground = (b.Height + 16) / 2 - 1;
        for (var dx = -26; dx <= 26; dx++) for (var dy = 0; dy < 3; dy++)
        {
            if (dy == 2 && Abs(dx) > 24) continue;
            var berry = Rnd(dx + 60, dy) % 9 == 0;
            b.Set(cx + dx, ground - 2 + dy, berry ? Red : Green.Scaled(Rnd(dx, dy + 3) % 2 == 0 ? 1 : 0.55));
        }
        RGB flame = new(255, 120, 0);
        for (var i = 0; i < 4; i++)
        {
            var x = cx - 21 + i * 13;
            for (var dx = 0; dx < 4; dx++) for (var y = 0; y < 6; y++) b.Set(x + dx, ground - 3 - y, Red.Scaled(dx == 3 ? 0.55 : 0.85));
            var f = Rnd(i, t / 2) % 3;
            b.Set(x + 1, ground - 9, flame); b.Set(x + 2, ground - 9, flame);
            b.Set(x + 1, ground - 10, Gold); b.Set(x + 2, ground - 10, Gold);
            b.Set(x + 1, ground - 11, f == 0 ? flame : new(255, 235, 150)); b.Set(x + 2, ground - 11, f == 1 ? flame : Gold);
            b.Set(x + (f == 2 ? 2 : 1), ground - 12, new(255, 140, 20));
        }
    });

    private static Frame[] Lights(DisplaySize s) => Loop(s, 30, (b, t) =>
    {
        for (int k = 0, y0 = 1; y0 < b.Height - 5; k++, y0 += 8)
        {
            int Wire(int x) => y0 + (int)(1.5 + 1.5 * Sin((double)(x + k * 8) / 16 * 2 * PI)).Rounded();
            for (var x = 0; x < b.Width; x++) b.Set(x, Wire(x), new(0, 60, 20));
            for (int i = 0, x = 2 + k % 2 * 3; x < b.Width - 1; i++, x += 6)
            {
                var on = (i + t / 3) % 5 != 0 && (t < 24 || t % 2 == 0);
                var c = Pick((i + k) % 5, Red, Gold, new(0, 220, 70), Blue, new(255, 60, 200)).Scaled(on ? 1 : 0.15);
                for (var dy = 1; dy <= 3; dy++) { b.Set(x, Wire(x) + dy, c); if (dy < 3) b.Set(x + 1, Wire(x) + dy, c); }
            }
        }
    }, 0.15);

    internal static Frame[] Countdown(DisplaySize s, DateTime? today = null)
    {
        var now = (today ?? DateTime.Today).Date;
        var days = (new DateTime(now.Month * 100 + now.Day > 1226 ? now.Year + 1 : now.Year, 12, 24) - now).Days;
        var lines = Localization.Say(days <= 0 ? "Heute ist|Weihnacht" : days == 1 ? "Noch 1|Tag" : "Noch {n}|Tage", ("n", days));
        return Loop(s, s.Height * 2, (b, t) =>
        {
            Flakes(b, t, b.Width * b.Height / 40, 0.35);
            int y = (b.Height - 16) / 2, wide = lines.Max(l => PixelFont.Width(l)), x0 = (b.Width - wide - 14) / 2;
            DrawTree(b, x0 + 5, y + 14, BigTree, t, true);
            foreach (var (i, l) in lines.Index()) b.Text(l, x0 + 14, y + i * 9, i == 0 ? White : Gold);
        });
    }

    internal static Frame[] NewYear(DisplaySize s, DateTime? today = null)
    {
        var d = today ?? DateTime.Today;
        var year = $"{d.Year + (d.Month > 1 ? 1 : 0)}";
        return Loop(s, 40, (b, t) =>
        {
            for (var i = 0; i < 5; i++)
            {
                int age = (t + i * 8) % 40, cx = b.Width * (2 * i + 1) / 10, cy = 3 + Rnd(i, 3) % Max(1, b.Height / 2);
                var color = Pick(i, Red, Gold, Blue, new(0, 230, 90), new(255, 60, 220));
                if (age < 8) b.Set(cx, b.Height - 1 - (b.Height - 1 - cy) * age / 8, Gold.Scaled(0.7));
                else if (age < 24)
                {
                    var r = 1 + (age - 8) * 0.5;
                    for (var a = 0; a < 12; a++)
                    {
                        var w = a / 12.0 * 2 * PI;
                        b.Set(cx + (int)(Cos(w) * r).Rounded(), cy + (int)(Sin(w) * r + r * r / 40).Rounded(), color.Scaled(1 - (age - 8) / 17.0));
                    }
                }
            }
            b.Text(year, (b.Width - PixelFont.Width(year, 2)) / 2, (b.Height - 14) / 2, White, 2);
        }, 0.08);
    }
}
