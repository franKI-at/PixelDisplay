using static System.Math;

namespace PixelDisplay.Core;

/// <summary>Motive außerhalb der Weihnachtszeit. Alle Bewegungen gehen am Ende nahtlos in den Anfang über.</summary>
public sealed partial record Preset
{
    // Helfer

    /// <summary>Farbkreis in 24 Stufen, damit die gemeinsame Palette klein bleibt.</summary>
    private static RGB Hue(double h)
    {
        var q = Floor((h - Floor(h)) * 24) / 24;
        byte F(double o) => (byte)(255 * Min(1, Max(0, Abs((q + o) % 1 * 6 - 3) - 1)));
        return new(F(0), F(2.0 / 3), F(1.0 / 3));
    }
    /// <summary>Sinus mit ganzer Zahl von Umläufen je Schleife.</summary>
    private static double Wave(int t, int n, int cycles, double phase = 0) => Sin((double)(t * cycles) / n * 2 * PI + phase);
    internal static int Top(PixelBuffer b) => (b.Height - 16) / 2;
    private static void Lines(PixelBuffer b, string key, RGB[] colors, int cx, params (string, int)[] values)
    {
        var l = Localization.Say(key, values).Zip(colors).ToArray();
        for (var i = 0; i < l.Length; i++) b.Text(l[i].First, cx - PixelFont.Width(l[i].First) / 2, Top(b) + (l.Length == 1 ? 4 : i * 9), l[i].Second);
    }
    private static void HueText(PixelBuffer b, string s, int cx, int y, double shift)
    {
        var mask = new PixelBuffer(b.Width, b.Height);
        mask.Text(s, cx - PixelFont.Width(s) / 2, y, White);
        for (var py = 0; py < b.Height; py++) for (var px = 0; px < b.Width; px++) if (mask[px, py] == White) b.Set(px, py, Hue(px / 64.0 + shift));
    }
    private static void Stars(PixelBuffer b, int t, int n, int per = 50, int? maxY = null)
    {
        for (var i = 0; i < b.Width * b.Height / per; i++)
            b.Set(Rnd(i, 5) % b.Width, Rnd(i, 6) % (maxY ?? b.Height), new RGB(200, 210, 255).Scaled((t + Rnd(i, 7)) % n < n / 4 ? 0.8 : 0.25));
    }
    private static void Burst(PixelBuffer b, int cx, int cy, int age, RGB c)
    {
        if (age is < 0 or >= 14) return;
        for (var a = 0; a < 10; a++)
        {
            double w = a / 10.0 * 2 * PI, r = 1 + age * 0.5;
            b.Set(cx + (int)(Cos(w) * r).Rounded(), cy + (int)(Sin(w) * r + r * r / 40).Rounded(), c.Scaled(1 - age / 2 / 8.0));
        }
    }
    /// <summary>Fällt in <c>2 * Höhe</c> Bildern einmal oder zweimal durch.</summary>
    internal static void Confetti(PixelBuffer b, int t, int per)
    {
        for (var i = 0; i < b.Width * b.Height / per; i++)
            b.Set((Rnd(i, 12) + Pick((t / 4 + i) % 4, 0, 1, 1, 0)) % b.Width, (Rnd(i, 11) + (i % 3 == 0 ? t : t / 2)) % b.Height, Party[i % 6]);
    }
    private static void Disc(PixelBuffer b, int cx, int cy, double r, RGB c)
    {
        var k = (int)Ceiling(r);
        for (var y = -k; y <= k; y++) for (var x = -k; x <= k; x++) if (x * x + y * y <= r * r + 0.5) b.Set(cx + x, cy + y, c);
    }
    /// <summary>Füllt von x0 bis vor x1 und von y0 bis vor y1.</summary>
    internal static void Fill(PixelBuffer b, int x0, int x1, int y0, int y1, RGB c) { for (var y = y0; y < y1; y++) for (var x = x0; x < x1; x++) b.Set(x, y, c); }

    private static readonly string[] BigHeart = ["..rrr...rrr..", ".rrrrr.rrrrr.", "rrwwrrrrrrrrr", "rrwrrrrrrrrrr", "rrrrrrrrrrrrr", ".rrrrrrrrrrr.",
        "..rrrrrrrrr..", "...rrrrrrr...", "....rrrrr....", ".....rrr.....", "......r......"];
    private static readonly string[] MidHeart = [".rr...rr.", "rrrr.rrrr", "rwrrrrrrr", "rrrrrrrrr", ".rrrrrrr.", "..rrrrr..", "...rrr...", "....r...."];
    private static readonly string[] SmallHeart = [".r.r.", "rrrrr", "rrrrr", ".rrr.", "..r.."];
    private static void DrawHeart(PixelBuffer b, string[] rows, int cx, int cy, RGB? c = null) =>
        b.Sprite(rows, cx - rows[0].Length / 2, cy - rows.Length / 2, new("rw", c ?? Red, new(255, 190, 200)));

    // Silvester

    private static Frame[] Prosit(DisplaySize s) => Loop(s, 40, (b, t) =>
    {
        foreach (var (i, x) in new[] { 6, 57, 14, 50 }.Index()) Burst(b, b.Width / 2 - 32 + x, Top(b) + Pick(i, 5, 4, 11, 12), (t + i * 10) % 40, Party[i]);
        Lines(b, "Prosit|Neujahr!", [Gold, White], b.Width / 2);
    });
    private static Frame[] Toast(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int x0 = b.Width / 2 - 30, y = Top(b) + 5, gap = Pick(Min(7, t / 2), 3, 2, 1, 0, 0, 1, 2, 3);
        foreach (var (k, x) in new[] { x0 + 4 - gap, x0 + 10 + gap }.Index())
        {
            b.Sprite(["w...w", "wyyyw", "wyyyw", "wyyyw", ".wyw.", "..w..", "..w..", "..w..", ".www."], x, y, new("wy", new(150, 180, 210), Gold));
            b.Set(x + 1 + (t + k) % 3, y + 3 - t / 2 % 3, White);
        }
        if (t is >= 6 and < 14)
        {
            var r = (t - 6) / 2 + 1;
            for (var dx = -1; dx <= 1; dx++) b.Set(x0 + 9 + dx * r, y - 1 - r, t % 2 == 0 ? White : Gold);
        }
        var text = Localization.Say("Prost!")[0];
        b.Text(text, Min(x0 + 25, b.Width - 1 - PixelFont.Width(text)), Top(b) + 5, t / 6 % 2 == 0 ? White : Gold);
    });
    private static Frame[] Luck(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int cx = b.Width / 2, y = Top(b) + 4;
        b.Sprite(["pp.......pp", "ppppppppppp", ".ppppppppp.", ".pkpppppkp.", ".ppqqqqqpp.", ".ppqkqkqpp.", ".ppqqqqqpp.", "..ppppppp..", "...ppppp..."],
            cx - 31, y - t / 6 % 2, new("pqk", new(255, 130, 160), new(255, 80, 120), new(60, 10, 30)));
        b.Sprite(["..gg.gg..", "..ggggg..", "gg.ggg.gg", "ggggdgggg", "gg.ggg.gg", "..ggggg..", "..gg.gg..", "....d....", "...d....."],
            cx + 22, y - (t + 6) / 6 % 2, new("gd", Leaf, new(0, 90, 30)));
        Lines(b, "Viel|Glück", [White, Gold], cx + 1);
    });
    internal static Frame[] NewYearCountdown(DisplaySize s, DateTime? today = null)
    {
        var now = (today ?? DateTime.Today).Date;
        var first = now is { Month: 1, Day: 1 };
        var days = (new DateTime(now.Year + 1, 1, 1) - now).Days;
        return Loop(s, 32, (b, t) =>
        {
            Stars(b, t, 32, 40);
            Lines(b, first ? "Prosit|{y}!" : days == 1 ? "{y} in|1 Tag" : "{y} in|{n} Tagen", [Gold, White], b.Width / 2, ("y", first ? now.Year : now.Year + 1), ("n", days));
        });
    }

    // Winter

    private static Frame[] Snowman(DisplaySize s) => Loop(s, Max(24, s.Height * 2), (b, t) =>
    {
        int cx = b.Width / 2, ground = b.Height - 1;
        Flakes(b, t, b.Width * b.Height / 40, 0.7);
        Ground(b);
        foreach (var dx in new[] { -25, -15, 16, 26 }) DrawTree(b, cx + dx, ground - 1, SmallTree, 0, false, false);
        b.Sprite(["...kkk...", "...kkk...", "..kkkkk..", "..wwwww..", "..wdwdw..", "..wwoww..", "...www...", "..rrrrr..", ".wwwwwrw.", "wwwwdwwww", "wwwwwwwww", "wwwwdwwww", ".wwwwwww."],
            cx - 4, ground - 13, new("kwdor", Blue, new(235, 240, 255), new(20, 20, 40), Orange, Red));
        var up = t / 4 % 2 == 0;
        for (var i = 1; i <= 3; i++) { b.Set(cx + 4 + i, ground - 5 - (up ? i : i / 2), Brown); b.Set(cx - 4 - i, ground - 5 - i / 2, Brown); }
    });
    private static Frame[] Penguins(DisplaySize s)
    {
        string[] p = ["..kkk..", ".kwkwk.", ".kkokk.", "kkwwwkk", "kwwwwwk", "kwwwwwk", ".wwwww."];
        var total = s.Width + 32;
        return Loop(s, total / 2, (b, t) =>
        {
            var ground = b.Height - 1;
            for (var x = 0; x < b.Width; x++) { b.Set(x, ground, new(120, 200, 255)); b.Set(x, ground - 1, White.Scaled(0.8)); }
            for (var i = 0; i < 3; i++)
            {
                int x = t * 2 - 32 + i * 12, step = (t + i) % 2;
                b.Sprite(i == 0 ? [.. p[..4], p[6]] : p, x, ground - (i == 0 ? 7 : 9) - step, new("kwo", new(50, 80, 190), White, Orange));
                b.Set(x + 2 - step, ground - 2, Orange); b.Set(x + 4 + step, ground - 2, Orange);
            }
        }, 0.2);
    }
    private static Frame[] Skier(DisplaySize s) => Loop(s, (s.Width + 16) / 2, (b, t) =>
    {
        int Slope(int x) => Top(b) + 9 + x * 6 / b.Width;
        Stars(b, 0, 4, 70, Max(1, Slope(0) - 2));
        for (var x = 0; x < b.Width; x++) for (var y = Max(0, Slope(x)); y < b.Height; y++) b.Set(x, y, y == Slope(x) ? White : new(90, 120, 170));
        foreach (var x in new[] { 10, 30, 52 }) DrawTree(b, x * b.Width / 64, Slope(x * b.Width / 64) - 1, [0, 1, 1, 2], 0, false, false);
        var px = t * 2 - 8;
        b.Sprite(["...rr..", "...pp..", ".bbbb..", "b.bbbbp", "..kk...", "...kk.."], px, Slope(px + 3) - 7, new("rpbk", Red, Skin, Orange, new(60, 90, 220)));
        for (var i = -1; i < 8; i++) b.Set(px + i, Slope(px + i) - 1, Gold);
        for (var i = 1; i < 6; i++) b.Set(px - 1 - i, Slope(px - i) - 1 - Rnd(i, t) % 3, White.Scaled(0.7));
    }, 0.08);

    // Valentinstag

    private static Frame[] Heartbeat(DisplaySize s)
    {
        int[] pulse = [0, 0, -1, 0, 0, 2, -5, 5, -1, 0, 0, -1, -1, 0];
        return Loop(s, 32, (b, t) =>
        {
            int cx = b.Width / 2, cy = Top(b) + 8;
            for (var x = 0; x < b.Width; x++)
            {
                var p = (x + 64 - t * 2 % 64 + 64) % 32;
                int prev = p > 0 && p <= pulse.Length ? pulse[p - 1] : 0, cur = p < pulse.Length ? pulse[p] : 0;
                for (var y = Min(prev, cur); y <= Max(prev, cur); y++) b.Set(x, cy + y, new(0, 190, 90));
            }
            Fill(b, Max(0, cx - 9), cx + 10, Max(0, cy - 7), cy + 8, Black);
            DrawHeart(b, t % 16 is 0 or 1 or 2 or 5 or 6 ? BigHeart : MidHeart, cx, cy);
        }, 0.07);
    }
    private static Frame[] HeartRain(DisplaySize s)
    {
        var span = s.Height + 6;
        return Loop(s, span * 2, (b, t) =>
        {
            for (var i = 0; i < Max(6, b.Width * b.Height / 100); i++)
            {
                var y = b.Height - (Rnd(i, 21) + (i % 3 == 0 ? t : t / 2)) % span;
                DrawHeart(b, SmallHeart, (i * 11 + Rnd(i, 22) % 6) % b.Width, y + 2, Pick(i % 3, Red, Pink, new(170, 20, 60)));
            }
        });
    }
    private static Frame[] Love(DisplaySize s) => Loop(s, 16, (b, t) =>
    {
        Lines(b, "Hab dich|lieb", [White, Pink], b.Width / 2);
        foreach (var side in new[] { -1, 1 }) DrawHeart(b, t % 8 < 3 ? MidHeart : SmallHeart, b.Width / 2 + side * 20, Top(b) + 12);
    });
    private static Frame[] Arrow(DisplaySize s) => Loop(s, 40, (b, t) =>
    {
        int cx = b.Width / 2, cy = Top(b) + 8;
        var hit = t >= 16;
        if (hit) for (var i = 0; i < 6; i++)
        {
            var a = t - 16;
            DrawHeart(b, [".r.r.", "rrrrr", ".rrr.", "..r.."], cx + (i * 2 - 5) * (3 + a / 4), cy - a / 2 - Rnd(i, 3) % 4, Pink.Scaled(Max(0, 1 - a / 3 / 8.0)));
        }
        DrawHeart(b, BigHeart, cx, cy, hit && t < 20 ? new(255, 120, 140) : Red);
        var tip = hit ? cx + 12 : cx - 32 + t * 44 / 16;
        for (var i = 0; i < 22; i++) if (!(hit && Abs(tip - i - cx) < 5)) b.Set(tip - i, cy, new(230, 200, 140));
        for (var d = 1; d <= 2; d++) { b.Set(tip - d, cy - d, White); b.Set(tip - d, cy + d, White); b.Set(tip - 20 - d, cy - d, Gold); b.Set(tip - 20 - d, cy + d, Gold); }
    }, 0.07);

    // Fasching

    private static Frame[] ConfettiRain(DisplaySize s) => Loop(s, s.Height * 2, (b, t) => Confetti(b, t, 12));
    private static Frame[] CarnivalText(DisplaySize s) => Loop(s, s.Height * 2, (b, t) =>
    {
        Confetti(b, t, 26);
        var text = Localization.Say("Fasching!")[0];
        int w = PixelFont.Width(text), y = Top(b) + 4;
        Fill(b, b.Width / 2 - w / 2 - 1, b.Width / 2 + w / 2 + 2, y - 1, y + 9, Black);
        HueText(b, text, b.Width / 2, y, (double)t / (s.Height * 2));
    });
    private static Frame[] Streamers(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        for (var k = 0; k < Max(4, b.Height / 4); k++) for (var x = 0; x < b.Width; x++)
        {
            double a = x / 16.0 * 2 * PI + k * 1.7, m = k * 4 + 2;
            var y = (int)(m + 2.6 * Sin(a - t / 24.0 * 2 * PI)).Rounded();
            b.Set(x, y, Party[k % 6].Scaled(Cos(a - t / 24.0 * 2 * PI) > 0 ? 1 : 0.45));
        }
    });
    private static Frame[] Clown(DisplaySize s) => Loop(s, s.Height * 2, (b, t) =>
    {
        Confetti(b, t, 22);
        int cx = b.Width / 2, y = Top(b) + 1 + t / 4 % 2;
        RGB face = new(255, 225, 205);
        Fill(b, cx - 7, cx + 8, Max(0, y - 1), Min(b.Height, y + 14), Black);
        b.Sprite(["....gg.....", "...yggy....", "...gggg....", "rrwwwwwwwrr", "rrrwwwwwrrr", "rwwbwwwbwwr", "rwwbwwwbwwr", ".wwwwnwwww.", ".wwwnnnwww.", ".wrwwnwwrw.", ".wwrrrrrww.", "..wwrrrww..", "...wwwww..."],
            cx - 5, y, new("gyrwbn", Leaf, Gold, Orange, face, t % 16 < 2 ? face : Blue, Red));
    });

    // Ostern

    private static void Egg(PixelBuffer b, int cx, int ground, int i)
    {
        int[] half = [1, 2, 3, 3, 4, 4, 4, 4, 3, 2];
        var c = Pick(i % 5, Pink, Cyan, Gold, new(130, 90, 255), new(90, 220, 90));
        for (var y = 0; y < half.Length; y++) for (var x = -half[y]; x < half[y]; x++)
        {
            var mark = (i % 5) switch
            {
                0 => y is 3 or 6,
                1 => (x + y + 40) % 4 == 0,
                2 => y == 5 && x % 2 == 0 || y == 4 && x % 2 != 0,
                3 => (x + 8) % 3 == 0 && y % 3 == 1,
                _ => y is 4 or 5,
            };
            b.Set(cx + x, ground - 9 + y, mark ? White : c.Scaled(x >= half[y] - 1 ? 0.6 : 1));
        }
    }
    private static void Grass(PixelBuffer b)
    {
        for (var x = 0; x < b.Width; x++) { b.Set(x, b.Height - 1, Leaf.Scaled(0.6)); if (Rnd(x, 31) % 3 != 0) b.Set(x, b.Height - 2, Leaf); }
    }
    private static Frame[] EasterText(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        Lines(b, "Frohe|Ostern", [Gold, new(120, 230, 90)], b.Width / 2);
        foreach (var (k, dx) in new[] { -26, 26 }.Index()) Egg(b, b.Width / 2 + dx, Top(b) + 13 - Pick((t / 3 + k * 2) % 4, 0, 1, 2, 1), k * 3);
    });
    private static Frame[] Eggs(DisplaySize s) => Loop(s, 30, (b, t) =>
    {
        for (var i = 0; i < 5; i++)
        {
            var p = (t + 30 - i * 3) % 30;
            Egg(b, b.Width / 2 - 24 + i * 12, b.Height - 2 - (p < 7 ? Pick(p, 0, 1, 2, 3, 2, 1, 0) : 0), i);
        }
        Grass(b);
    });
    private static Frame[] Bunny(DisplaySize s) => Loop(s, (s.Width + 16) / 2, (b, t) =>
    {
        for (var i = 0; i < 5; i++) Egg(b, b.Width * (2 * i + 1) / 10, b.Height + 3, i);
        Grass(b);
        b.Sprite([".....w.w..", ".....wpwp.", ".....wpwp.", ".....wwww.", ".wwwwwkwww", "wwwwwwwwwp", "Wwwwwwwww.", ".wwwwwwww.", ".ww...ww.."],
            t * 2 - 12, b.Height - 11 - Pick(t % 6, 0, 2, 4, 4, 2, 0), new("wWpk", new(225, 215, 205), White, Pink, new(40, 20, 20)));
    });
    private static Frame[] Chick(DisplaySize s) => Loop(s, 48, (b, t) =>
    {
        Grass(b);
        foreach (var (k, dx) in new[] { -20, 0, 20 }.Index())
        {
            int cx = b.Width / 2 + dx, ground = b.Height - 2, p = (t + 48 - k * 5) % 48;
            if (p < 16)
            {
                Egg(b, cx + (p > 6 ? Pick(p % 4, 0, 1, 0, -1) : 0), ground, k);
                if (p > 10) for (var i = -3; i < 3; i++) b.Set(cx + i, ground - 5 - Abs(i % 2), Black);
            }
            else
            {
                b.Sprite(["..yyy...", ".yykyy..", ".yyyyoo.", "yyyyyy..", "yyYYyy..", ".yyyy...", "..o.o..."], cx - 4, ground - 7 - (p < 44 ? p / 3 % 2 : 0),
                    new("yYko", Gold, new(220, 150, 0), Black, Orange));
                var shell = Pick(k, Pink, Cyan, Gold);
                for (var i = -4; i < 4; i++) { b.Set(cx + i, ground, shell); if (i % 2 == 0) b.Set(cx + i, ground - 1, shell); }
            }
        }
    });

    // Frühling und Sommer

    private static Frame[] Meadow(DisplaySize s) => Loop(s, 32, (b, t) =>
    {
        for (var i = 0; i < b.Width / 9; i++)
        {
            int h = 5 + Rnd(i, 41) % 4, x = 4 + i * 9, sway = (int)(Wave(t, 32, 1, i) * 1.2).Rounded(), y = b.Height - 2 - h;
            for (var k = 0; k < h; k++) b.Set(x + (k > h / 2 ? sway : 0), b.Height - 2 - k, Leaf.Scaled(0.8));
            b.Set(x + 1, b.Height - 4, Leaf);
            b.Sprite([".cc.", "cyyc", "cyyc", ".cc."], x + sway - 1, y - 2, new("cy", Pick(i % 5, Red, White, Pink, new(150, 90, 255), Orange), Gold));
        }
        Grass(b);
        for (var k = 0; k < 2; k++)
        {
            var a = t / 32.0 * 2 * PI + k * 2.5;
            int x = b.Width / 2 + (int)(Cos(a) * b.Width * 0.36), y = Top(b) + 3 + (int)(Sin(a * 2) * 2).Rounded();
            b.Sprite((t + k) % 4 < 2 ? ["c.c", "ckc", "c.c"] : [".c.", ".k.", ".c."], x, y, new("ck", k == 0 ? Cyan : Gold, White));
        }
    });
    private static Frame[] Rain(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int cx = b.Width / 2, ground = b.Height - 1;
        for (var i = 0; i < b.Width / 3; i++)
        {
            int x = i * 3 + Rnd(i, 51) % 3, y = 3 + (Rnd(i, 52) + t * (i % 2 == 0 ? 1 : 2)) % 24 * Max(1, b.Height / 16);
            if (Abs(x - cx) > 5 || y < ground - 10) { b.Set(x, y, Blue); b.Set(x, y - 1, Blue.Scaled(0.4)); }
        }
        for (var x = 0; x < b.Width; x++) b.Set(x, ground, Blue.Scaled(Rnd(x, t / 3) % 4 == 0 ? 1 : 0.35));
        foreach (var (i, x) in new[] { -31, -9, 14 }.Index())
            b.Sprite(["....www.......", "..wwwwwwww....", ".wwwwwwwwwwww.", "wwwwwwwwwwwwww"], cx + x + (int)(Wave(t, 24, 1, i) * 1.4).Rounded(), Top(b) - 1, new("w", new RGB(130, 145, 170)));
        b.Sprite([".....r.....", "...rrrrr...", ".rrrwrwrrr.", "rrrrwrwrrrr", "r...r.r...r"], cx - 5, ground - 10, new("rw", Red, Gold));
        for (var y = 5; y < 10; y++) b.Set(cx, ground - 10 + y, new(200, 200, 200));
        b.Set(cx + 1, ground - 1, new(200, 200, 200));
    }, 0.08);
    private static void Water(PixelBuffer b, int t, int n, int from)
    {
        for (var x = 0; x < b.Width; x++)
        {
            var y1 = from + (int)(0.6 + 0.8 * Sin(x / 16.0 * 2 * PI + (double)t / n * 2 * PI)).Rounded();
            for (var y = Max(0, y1); y < b.Height; y++) b.Set(x, y, y == y1 ? new(150, 220, 255) : new(0, (byte)(70 + y % 2 * 20), 190));
        }
    }
    private static Frame[] Sea(DisplaySize s) => Loop(s, 32, (b, t) =>
    {
        int y = Top(b), sx = b.Width / 2 - 20;
        for (var a = 0; a < 8; a++)
        {
            var w = (a + t / 4 % 2 / 2.0) / 8 * 2 * PI;
            for (var r = 5; r <= 6; r++) b.Set(sx + (int)(Cos(w) * r).Rounded(), y + 6 + (int)(Sin(w) * r).Rounded(), Orange);
        }
        Disc(b, sx, y + 6, 3, Gold);
        b.Sprite(["...w....", "...ww...", "...www..", "...wwww.", "...b....", "bbbbbbbb", ".bbbbbb."], b.Width / 2 + 6 + (int)(Wave(t, 32, 1) * 5).Rounded(), y + 5 + t / 8 % 2, new("wb", White, Red));
        foreach (var (i, x) in new[] { -4, 22 }.Index()) b.Sprite(t / 4 % 2 == i ? ["w...w", ".w.w."] : [".....", "wwwww"], b.Width / 2 + x, y + 2 + i, new("w", new RGB(180, 190, 210)));
        Water(b, t, 32, y + 11);
    });
    private static Frame[] Palms(DisplaySize s)
    {
        string[][] crown = [[".ggg...ggg.", "gg.gg.gg.gg", "g...ggg...g", "..gggtggg..", ".g...t...g."], ["..gg..ggg..", ".gg.gggg.gg", "gg..ggg...g", "g.gggtggg..", "..g..t..g.."]];
        return Loop(s, 32, (b, t) =>
        {
            var y = Top(b);
            for (var j = 0; j < Max(1, y + 11); j++)
                Fill(b, 0, b.Width, j, Min(b.Height, j + 3), Pick(Min(3, j * 4 / Max(1, y + 11)), new RGB(70, 15, 70), new RGB(110, 25, 65), new RGB(160, 45, 45), new RGB(200, 80, 20)));
            Disc(b, b.Width / 2, y + 9, 5, Gold);
            Water(b, t, 32, y + 11);
            for (var j = y + 13; j < Max(y + 14, b.Height); j++) for (var x = -3; x <= 3; x++) if ((x + j + t / 4) % 2 == 0) b.Set(b.Width / 2 + x, j, Gold);
            foreach (var (k, x) in new[] { 10, 52 }.Index())
            {
                var px = x * b.Width / 64;
                Fill(b, px - 7, px + 8, b.Height - 2, b.Height, new(200, 160, 90));
                for (var j = 4; j < 14; j++) b.Set(px + (j < 8 ? 0 : k == 0 ? -1 : 1), y + j, Brown);
                b.Sprite(crown[(t / 8 + k) % 2], px - 5, y, new("gt", new(0, 120, 40), Brown));
            }
        });
    }

    // Herbst und Halloween

    private static Frame[] Leaves(DisplaySize s)
    {
        string[][] shapes = [["l..", "lll", ".ls"], [".l.", "lll", "s.."], ["..l", "lll", "sl."]];
        var span = s.Height + 4;
        RGB[] c = [new(230, 60, 10), Gold, Orange, new(170, 60, 10)];
        return Loop(s, span * 2, (b, t) =>
        {
            for (var i = 0; i < b.Width * b.Height / 70; i++)
            {
                var p = Rnd(i, 61) + (i % 3 == 0 ? t : t / 2);
                b.Sprite(shapes[i / 4 % 3], (i * 5 + (int)(Sin((double)(p % span) / span * 4 * PI) * 2).Rounded() + b.Width) % b.Width, p % span - 3, new("ls", c[i % 4], Brown));
            }
            for (var x = 0; x < b.Width; x++) { b.Set(x, b.Height - 1, c[Rnd(x, 62) % 4].Scaled(0.7)); if (Rnd(x, 63) % 3 == 0) b.Set(x, b.Height - 2, c[Rnd(x, 64) % 4]); }
        }, 0.12);
    }
    private static readonly string[] Pumpkin = ["......g......", "......gg.....", "..oooqoqooo..", ".ooooqoqoooo.", "oooyooqooyooo", "ooyyyoqoyyyoo", "oooooqyqooooo",
        "oyoooooooooyo", "oyyyyyoyyyyyo", ".oyyoyyyoyyo.", "..ooooooooo.."];
    private static Frame[] Pumpkins(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        Stars(b, t, 24, 60);
        foreach (var (k, dx) in new[] { -21, 0, 21 }.Index())
            b.Sprite(Pumpkin, b.Width / 2 + dx - 6, b.Height - 12 - (k == 1 ? 2 : 0), new("goqy", Leaf, Orange, new(190, 70, 0), Pick(Rnd(k, t / 2) % 3, new(255, 230, 80), Gold, new(200, 130, 0))));
        Fill(b, 0, b.Width, b.Height - 1, b.Height, new(50, 20, 70));
    });
    private static Frame[] Ghosts(DisplaySize s)
    {
        string[] g = ["..wwwww..", ".wwwwwww.", "wwkkwkkww", "wwkkwkkww", "wwwwwwwww", "wwwwkwwww", "wwwwwwwww", "wwwwwwwww"];
        return Loop(s, 32, (b, t) =>
        {
            Stars(b, t, 32);
            foreach (var (k, dx) in new[] { -22, 0, 22 }.Index())
            {
                int x = b.Width / 2 + dx - 4 + (int)(Wave(t, 32, 1, k * 2) * 3).Rounded(), y = Top(b) + 3 + (int)(Wave(t, 32, 2, k) * 2).Rounded();
                b.Sprite([.. g, (t / 4 + k) % 2 == 0 ? "w.ww.ww.w" : ".ww.w.ww."], x, y, new("wk", Pick(k, new RGB(210, 220, 255), new RGB(170, 255, 190), new RGB(230, 190, 255)), Black));
            }
        });
    }
    private static Frame[] Bats(DisplaySize s)
    {
        string[] up = ["p.........p", "pp..p.p..pp", "ppppppppppp", ".ppprprppp.", "....ppp...."], down = ["....p.p....", "..ppppppp..", ".ppprprppp.", "ppp.ppp.ppp", "p.........p"];
        var total = s.Width + 16;
        return Loop(s, total / 2, (b, t) =>
        {
            Stars(b, t, total / 2, 60);
            Disc(b, b.Width / 2, Top(b) + 8, 6, new(255, 225, 130));
            foreach (var (x, y) in new[] { (-2, -2), (2, 1), (-1, 3), (3, -3) }) b.Set(b.Width / 2 + x, Top(b) + 8 + y, new(200, 160, 70));
            for (var k = 0; k < 3; k++)
            {
                int x = (t * 2 + k * total / 3) % total - 13, y = Top(b) + Pick(k, 1, 7, 4) + (int)(Wave(t, total / 2, 2, k) * 2).Rounded();
                b.Sprite((t / 2 + k) % 2 == 0 ? up : down, x, y, new("pr", BatColor, Red));
            }
        });
    }
    private static Frame[] Halloween(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int cx = b.Width / 2, y = Top(b);
        Lines(b, "Happy|Halloween", [new(170, 70, 255), Rnd(3, t) % 5 == 0 ? new(170, 60, 0) : Orange], cx);
        foreach (var side in new[] { -1, 1 })
            b.Sprite(t / 3 % 2 == 0 ? ["p.....p", "ppp.ppp", ".prprp.", "...p..."] : ["..p.p..", ".prprp.", "ppppppp", "p.....p"], cx + side * 24 - 3, y + 1, new("pr", BatColor, Red));
    });

    // Geburtstag und Feiern

    private static void Balloon(PixelBuffer b, int x, int y, RGB c, int sway)
    {
        b.Sprite([".ccc.", "cwccc", "ccccc", "ccccc", ".ccc.", "..c.."], x, y, new("cw", c, White));
        for (var i = 0; i < 4; i++) b.Set(x + 2 + (i > 1 ? sway : 0), y + 6 + i, new(110, 110, 110));
    }
    private static Frame[] AllTheBest(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        Lines(b, "Alles|Gute!", [White, Gold], b.Width / 2);
        foreach (var (k, dx) in new[] { -30, -23, 19, 26 }.Index())
            Balloon(b, b.Width / 2 + dx, Top(b) + 2 + k % 2 * 2 + (int)(Wave(t, 24, 1, k * 1.5) * 1.5).Rounded(), Party[Pick(k, 0, 3, 2, 4)], t / 6 % 2);
    });
    private static Frame[] Cake(DisplaySize s) => Loop(s, s.Height * 2, (b, t) =>
    {
        Confetti(b, t, 24);
        int cx = b.Width / 2, ground = b.Height - 1;
        Fill(b, cx - 14, cx + 15, Max(0, ground - 15), ground + 1, Black);
        Fill(b, cx - 13, cx + 14, ground, ground + 1, new(160, 170, 190));
        Fill(b, cx - 11, cx + 12, ground - 4, ground, new(150, 80, 40));
        Fill(b, cx - 8, cx + 9, ground - 8, ground - 4, new(170, 95, 50));
        for (var x = -11; x <= 11; x++) { b.Set(cx + x, ground - 4, Pink); if (Rnd(x, 71) % 2 == 0) b.Set(cx + x, ground - 3, Pink); }
        for (var x = -8; x <= 8; x++) { b.Set(cx + x, ground - 8, White); if (Rnd(x, 72) % 2 == 0) b.Set(cx + x, ground - 7, White); }
        foreach (var (i, x) in new[] { -6, -2, 2, 6 }.Index())
        {
            for (var y = 9; y <= 11; y++) b.Set(cx + x, ground - y, Pick(i, Blue, Leaf, Red, Cyan));
            b.Set(cx + x, ground - 12, Gold); b.Set(cx + x + Pick(Rnd(i, t / 2) % 4, 0, 0, 1, -1), ground - 13, Orange);
        }
    });
    private static Frame[] Balloons(DisplaySize s)
    {
        var span = s.Height + 12;
        return Loop(s, span, (b, t) =>
        {
            for (var i = 0; i < Max(6, b.Width / 9); i++) Balloon(b, 2 + i * 9, b.Height - (Rnd(i, 81) + t) % span, Party[i % 6], (t + i) / 4 % 2);
        });
    }
    private static Frame[] Disco(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int cx = b.Width / 2, cy = Top(b) + 5;
        for (var x = 0; x < b.Width / 4 + 1; x++) for (var y = 0; y < 2; y++)
            Fill(b, x * 4, x * 4 + 3, b.Height - 5 + y * 3, b.Height - 3 + y * 3, Party[Rnd(x + y * 40, t / 3) % 6].Scaled(0.8));
        for (var k = 0; k < 4; k++)
        {
            var w = 0.35 + k * 0.8 + Wave(t, 24, 1) * 0.3;
            for (var r = 6; r < b.Width / 2; r++) { var y = cy + (int)(Sin(w) * r * 0.8); if (y < b.Height - 6 && r % 2 == 0) b.Set(cx + (int)(Cos(w) * r), y, Party[(k + t / 6) % 6].Scaled(0.6)); }
        }
        for (var y = 0; y < Max(1, cy - 3); y++) b.Set(cx, y, new(120, 120, 120));
        Disc(b, cx, cy, 4, new(150, 160, 190));
        for (var y = -4; y <= 4; y++) for (var x = -4; x <= 4; x++)
            if (x * x + y * y <= 16 && (x + y + t / 2 + 40) % 3 == 0) b.Set(cx + x, cy + y, Rnd(x + 9, y + 9 + t / 3) % 3 == 0 ? White : new(80, 90, 130));
    }, 0.12);
    private static Frame[] Thanks(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        HueText(b, Localization.Say("Danke!")[0], b.Width / 2, Top(b) + 4, t / 24.0);
        foreach (var (k, side) in new[] { -1, 1 }.Index()) DrawHeart(b, (t + k * 6) % 12 < 4 ? MidHeart : SmallHeart, b.Width / 2 + side * 25, Top(b) + 8);
    });

    // Alltag

    private static Frame[] Welcome(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        HueText(b, Localization.Say("Willkommen")[0], b.Width / 2, Top(b) + 4, t / 24.0);
        for (var x = 0; x < b.Width; x++) if ((x + t / 2) % 4 < 2) { b.Set(x, Top(b), new(90, 90, 110)); b.Set(b.Width - 1 - x, Top(b) + 15, new(90, 90, 110)); }
    });
    private static Frame[] Coffee(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int x0 = b.Width / 2 - 30, y = Top(b) + 8;
        for (var k = 0; k < 3; k++) for (var j = 0; j < 6; j++)
        {
            var a = j * 1.1 + k + t / 24.0 * 4 * PI;
            b.Set(x0 + 2 + k * 3 + (int)Sin(a).Rounded(), y - 2 - j, new RGB(150, 160, 180).Scaled(1 - j / 7.0));
        }
        b.Sprite(["wwwwwwwww..", "wbbbbbbbwww", "wwwwwwwww.w", "wwwwwwwww.w", "wwwwwwwwww.", ".wwwwwww...", "..wwwww...."], x0, y, new("wb", new(230, 230, 240), new(120, 60, 20)));
        Lines(b, "Kaffee|Pause", [new(220, 140, 60), White], b.Width / 2 + 10);
    });
    private static Frame[] BackSoon(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int cx = b.Width / 2 - 22, cy = Top(b) + 7;
        Disc(b, cx, cy, 7, Cyan); Disc(b, cx, cy, 6, new(10, 20, 40));
        foreach (var (dx, dy) in new[] { (0, -5), (5, 0), (0, 5), (-5, 0) }) b.Set(cx + dx, cy + dy, White);
        for (var r = 0; r <= 4; r++) { var w = t / 24.0 * 2 * PI - PI / 2; b.Set(cx + (int)(Cos(w) * r).Rounded(), cy + (int)(Sin(w) * r).Rounded(), Gold); }
        for (var r = 0; r <= 3; r++) b.Set(cx + r * 2 / 3, cy + r / 2, White);
        Lines(b, "Gleich|zurück", [White, Cyan], b.Width / 2 + 10);
    });
    private static Frame[] Quiet(DisplaySize s) => Loop(s, 16, (b, t) =>
    {
        int x = b.Width / 2 - 28, y = Top(b) + 3;
        b.Sprite(["....w", "...ww", "wwwww", "wwwww", "wwwww", "wwwww", "wwwww", "...ww", "....w"], x, y, new("w", new RGB(200, 205, 220)));
        var c = t < 10 ? Red : Red.Scaled(0.35);
        for (var i = 0; i < 5; i++) { b.Set(x + 7 + i, y + 2 + i, c); b.Set(x + 11 - i, y + 2 + i, c); }
        Lines(b, "Bitte|Ruhe", [White, new(255, 80, 70)], b.Width / 2 + 8);
    });
    private static Frame[] OnAir(DisplaySize s) => Loop(s, 16, (b, t) =>
    {
        var on = t < 10;
        int cx = b.Width / 2, y = Top(b);
        var c = on ? White : new(120, 90, 90);
        Fill(b, cx - 30, cx + 30, y + 1, y + 15, on ? new(230, 0, 0) : new(70, 0, 0));
        foreach (var (px, py) in new[] { (-30, 1), (29, 1), (-30, 14), (29, 14) }) b.Set(cx + px, y + py, Black);
        b.Sprite([".ww.", ".ww.", ".ww.", "wwww", ".ww.", "..w.", ".www"], cx - 25, y + 4, new("w", c));
        b.Text("ON AIR", cx - 14, y + 4, c);
    });
    private static Frame[] Beer(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        int x = b.Width / 2 - 29, y = Top(b) + 3;
        b.Sprite([".wwwwwww...", "wwwwwwwww..", "wwwwwwwwwgg", "gyyyyyyyg.g", "gyyyyyyyg.g", "gyyyyyyyg.g", "gyyyyyyyg.g", "gyyyyyyyggg", "gyyyyyyyg..", "gyyyyyyyg..", "ggggggggg.."],
            x, y, new("wgy", White, new(170, 190, 210), new(255, 170, 0)));
        for (var i = 0; i < 4; i++) b.Set(x + 1 + i * 2, y + 9 - (t / 2 + Rnd(i, 91)) % 6, new(255, 235, 150));
        Lines(b, "Feier|abend", [Gold, White], b.Width / 2 + 9);
    });

    // Effekte

    private static Frame[] Fire(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        for (var x = 0; x < b.Width; x++)
        {
            var h = (0.55 + 0.16 * Sin(x * 0.55 + t / 12.0 * 2 * PI) + 0.14 * Sin(x * 0.3 - t / 8.0 * 2 * PI) + Rnd(x / 2, t) % 5 * 0.05) * b.Height;
            for (var y = 0; y < (int)h; y++)
                b.Set(x, b.Height - 1 - y, Pick(Min(4, (int)(y / h * 5)), new RGB(255, 245, 180), new RGB(255, 200, 40), new RGB(255, 120, 0), new RGB(220, 40, 0), new RGB(110, 10, 0)));
        }
    }, 0.08);
    private static Frame[] Aquarium(DisplaySize s)
    {
        var total = s.Width + 14;
        var n = total / 2;
        return Loop(s, n, (b, t) =>
        {
            Fill(b, 0, b.Width, 0, b.Height, new(0, 10, 45));
            for (var x = 0; x < b.Width; x++) b.Set(x, b.Height - 1, new(170, 130, 60));
            for (var i = 0; i < b.Width / 10; i++) for (var j = 0; j < 4 + Rnd(i, 95) % 4; j++)
                b.Set(5 + i * 10 + (int)(Sin(j * 0.8 + (double)t / n * 4 * PI) * 1.1).Rounded(), b.Height - 2 - j, new(0, 140, 60));
            for (var i = 0; i < 4; i++) b.Set(9 + i * b.Width / 4, b.Height - 2 - (t + Rnd(i, 96)) % n, new(120, 190, 255));
            var y = Top(b);
            b.Sprite(["y...oooo..", "yy.oowooo.", "yyooowoook", "yyooowoooo", "yy.oowooo.", "y...oooo.."], (t * 2 + 30) % total - 11, y + 2, new("yowk", Gold, Orange, White, Black));
            foreach (var (k, o) in new[] { 0, 9, 52 }.Index())
                b.Sprite(["c..cc.", "ccccck", "c..cc."], (t * 2 + o) % total - 8, y + Pick(k, 10, 7, 9), new("ck", Pick(k, Cyan, Pink, new(150, 255, 80)), Black));
        }, 0.15);
    }
    private static Frame[] Rainbow(DisplaySize s) => Loop(s, 24, (b, t) =>
    {
        for (var y = 0; y < b.Height; y++) for (var x = 0; x < b.Width; x++) b.Set(x, y, Hue((x + y) / 64.0 - t / 24.0));
    });
    private static Frame[] Matrix(DisplaySize s)
    {
        var n = s.Height * 2;
        return Loop(s, n, (b, t) =>
        {
            for (var x = 0; x < b.Width; x++)
            {
                if (Rnd(x, 97) % 3 == 0) continue;
                var head = (Rnd(x, 98) + t * (1 + Rnd(x, 99) % 2)) % n;
                for (var k = 0; k < 8; k++) b.Set(x, head - k, k == 0 ? new(200, 255, 200) : new RGB(0, 230, 60).Scaled(1 - k / 8.0));
            }
        }, 0.08);
    }
    private static Frame[] Starflight(DisplaySize s) => Loop(s, 32, (b, t) =>
    {
        for (var i = 0; i < b.Width * b.Height / 18; i++)
        {
            double p = (Rnd(i, 101) + t) % 32 / 32.0, r = p * p * b.Width * 0.6, w = Rnd(i, 102) % 360 * PI / 180;
            b.Set(b.Width / 2 + (int)(Cos(w) * r), b.Height / 2 + (int)(Sin(w) * r), Pick(i % 3, White, new(170, 200, 255), new(255, 220, 170)).Scaled(0.4 + Floor(p * 3) / 5));
        }
    }, 0.06);
    private static Frame[] Equalizer(DisplaySize s) => Loop(s, 32, (b, t) =>
    {
        for (var i = 0; i < (b.Width + 1) / 4; i++)
        {
            var v = 0.5 + 0.2 * Wave(t, 32, 2 + i % 3, i) + 0.18 * Wave(t, 32, 5 - i % 2, i * i) + 0.1 * Wave(t, 32, 7, i * 2);
            for (var y = 0; y < Max(1, (int)(v * b.Height)); y++)
            {
                var f = (double)y / b.Height;
                Fill(b, i * 4, i * 4 + 3, b.Height - 1 - y, b.Height - y, f > 0.72 ? Red : f > 0.48 ? Gold : new(0, 210, 70));
            }
        }
    }, 0.08);
}
