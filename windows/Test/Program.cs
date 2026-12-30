// Vergleicht den C#-Kern mit den Prüfsummen aus der Mac-App (golden.txt).
// Test GOLDEN RESOURCES [DIR]   Mit DIR schreibt er Bilder, die `golden check` unter macOS prüft.
using System.Globalization;
using PixelDisplay.Core;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = System.Text.Encoding.UTF8;
var lines = new List<string>();
void Print(params object[] v) => lines.Add(string.Join(' ', v.Select(x => x is bool b ? b ? "true" : "false" : x)));
static string Fnv(IEnumerable<byte> bytes)
{
    var h = 0xcbf29ce484222325;
    foreach (var b in bytes) h = unchecked((h ^ b) * 0x100000001b3);
    return h.ToString("x16");
}
static string Hash(params Frame[] f) => Fnv(f.SelectMany(f => (byte[])[.. Bytes.Le((uint)f.Image.Width, 2), .. Bytes.Le((uint)f.Image.Height, 2), .. Bytes.Le((uint)(f.Delay * 1000).Rounded(), 2), .. f.Image.Pixels.SelectMany(c => new[] { c.R, c.G, c.B })]));
static string HashOne(PixelBuffer b) => Hash(new Frame(b, 1));
static string HashCommand(Command c) => $"{Fnv(c.Windows.SelectMany(w => w))} {c.Windows.Count} {char.ToLower(c.Ack.ToString()[0]) + c.Ack.ToString()[1..]}";

DisplaySize[] sizes = [new(64, 16), new(32, 16), new(32, 32), new(64, 20), new(144, 16), new(128, 32), new(320, 32)];
DateTime[] days = [new(2026, 12, 30), new(2026, 12, 31), new(2027, 1, 1), new(2027, 2, 28), new(2028, 2, 29), new(2026, 12, 23), new(2026, 12, 24), new(2026, 12, 25), new(2026, 12, 27)];
foreach (var lang in new[] { "de", "en", "es", "fr", "it", "pt" })
{
    var file = Path.Combine(args[1], lang + ".lproj", "Display.strings");
    Localization.Display = File.Exists(file) ? Localization.Parse(File.ReadAllText(file)) : [];
    foreach (var s in lang == "de" ? sizes : sizes[..1])
    {
        foreach (var p in Preset.Groups.SelectMany(g => g.Presets)) if (!p.Daily && p.Id != "Guten Rutsch") Print("motiv", lang, s.Label, p.Id, Hash(p.Frames(s)));
        foreach (var d in days)
        {
            var n = $"{d.Year}-{d.Month}-{d.Day}";
            Print("tag", lang, s.Label, n, Hash(Preset.NewYear(s, d)), Hash(Preset.NewYearCountdown(s, d)), Hash(Preset.Countdown(s, d)));
            foreach (var (i, icon) in Enum.GetValues<CustomCountdown.Symbol>().Index())
            {
                var e = new CustomCountdown { Date = i % 2 == 0 ? new(2024, 2, 29) : new(2026, 12, 31), Name = i % 3 == 0 ? "Åsa & Zoë – Ünal" : "Oma", Icon = icon, Yearly = i != 3 };
                Print("eigen", lang, s.Label, n, i, e.Days(DateOnly.FromDateTime(d)), Hash(e.Frames(s, DateOnly.FromDateTime(d))));
            }
        }
    }
}
Localization.Display = [];
const string text = "Hallo Welt! ÄÖÜäöüß éèêëáàâãíìîïóòôõúùûñçÉÑ¡¿ „Zitat“ ‚x‘ – … · œŒæÆªº €5 20° ÅåØøŁłŠšČčŽžŐőİıŸÿ 漢 {|}~^_`\\@#$%&*()[]<>";
RGB orange = new(255, 90, 31);
foreach (var h in new[] { 16, 20, 24, 32, 64 }) foreach (var font in new[] { PixelFont.Large, PixelFont.Small }) foreach (var (i, y) in new[] { 0, -3, 4 }.Index())
{
    RGB? bg = i == 1 ? new(1, 2, 3) : null;
    var r = new RenderedText(text, new(font, YOffset: y), h, orange, bg);
    Print("text", h, font == PixelFont.Large ? "gross" : "klein", y, r.Items.Count, HashOne(r.Strip), HashCommand(Command.Text(r, i, 80, i, orange, bg, i)));
    Print("lauf", h, i, Hash(TextGraphic.Scroll(r.Strip, new(64, h), RGB.Black, 40, i == 1)));
}
Command[] c = [Command.DeviceInfo(new(2026, 12, 30, 23, 59, 58)), Command.FirmwareInfo, Command.Power(true), Command.Power(false), Command.Brightness(61), Command.Brightness(300), Command.Orientation(2), Command.ClearAll,
    Command.ShowSlot(7), Command.DeleteSlot(10), Command.Stopwatch(1), Command.Scores(12, 140), Command.DrawMode(true), Command.Pixel(63, 15, new(9, 8, 7)),
    Command.Clock(3, true, false, new(2026, 12, 27)), Command.Clock(8, false, true, new(2027, 1, 4)),
    Command.Png([.. Enumerable.Range(0, 30000).Select(i => (byte)(i * 7))], 3), Command.Gif([.. Enumerable.Range(0, 12288).Select(i => (byte)(i * 3))], 11), Command.Moved(Command.Gif(new byte[20000], 1).Windows, 9)!];
foreach (var (i, x) in c.Index()) Print("befehl", i, HashCommand(x));
string[] reports = ["Current session: 18% used · resets 11:50pm\nCurrent week (all models): 61.5% used · resets Jan 2\nCurrent week (Opus): 99% used", "Current session\n  7% used\nResets 3pm\nCurrent week\n 90 % used", "Current session: 0% used", "nichts"];
static string Num(double? v) => (v ?? -1).ToString("0.0#");
foreach (var (i, r) in reports.Index())
{
    var u = ClaudeUsage.Parse(r);
    Print("limits", i, Num(u?.Session), Num(u?.Week), u?.SessionReset ?? "-", u?.WeekReset ?? "-", string.Join(' ', sizes.Select(s => HashOne((u ?? ClaudeUsage.Empty).Image(s)))));
}
foreach (var o in new bool?[][] { [true, false, true], [false, true], [true, true], [true, null, false, true], [false, false], [true, false, null, true] })
{
    var m = SlotGaps.NextMove(o); Print("luecke", m?.From ?? 0, m?.To ?? 0);
}
foreach (var (a, b) in new[] { ("0.807", "0.806"), ("0.810", "0.807"), ("1.0", "0.999"), ("0.807", "0.807"), ("0.807", "0.807.0"), ("x", "0.1"), ("0.9", "0.10") }) Print("neuer", a, b, Release.IsNewer(a, b));

var golden = File.ReadAllLines(args[0]);
var wrong = golden.Zip(lines).Where(p => p.First != p.Second).ToList();
foreach (var (g, l) in wrong.Take(15)) Console.WriteLine($"FALSCH\n  Mac {g}\n  C#  {l}");
var ok = wrong.Count == 0 && golden.Length == lines.Count;
Console.WriteLine(ok ? $"ok {lines.Count} Vergleiche mit der Mac-App" : $"{wrong.Count} von {golden.Length} falsch, C# hat {lines.Count} Zeilen");
void Check(string name, bool good) { Console.WriteLine((good ? "ok " : "FALSCH ") + name); ok &= good; }

// Was golden.txt nicht abdecken kann, weil es vom System abhängt
var rainbow = new PixelBuffer(64, 16);
for (var i = 0; i < 1024; i++) rainbow.Pixels[i] = new((byte)(i % 64 * 4), (byte)(i / 64 * 16), (byte)(i * 7));
Frame[] many = [new(rainbow, 0.1), new(new PixelBuffer(64, 16, new(1, 2, 3)), 0.2)];
var party = Preset.Groups[0].Presets[1].Frames(sizes[0]);
bool Same(byte[] file, Frame[] want) => SourceMedia.Load(file) is { } m && Hash([.. m.Frames.Select(f => new Frame(SourceMedia.Fit(f.Image, new(f.Image.Width, f.Image.Height), ScaleMode.Stretch, false), f.Delay))]) == Hash(want);
Check("GIF schreiben und lesen", Same(Gif.Encode(party), party));
Check("GIF mit vielen Farben behält Größe und Bilderzahl", SourceMedia.Load(Gif.Encode(many)) is { Count: 2 });
Check("PNG schreiben und lesen", Same(rainbow.Png, [new(rainbow, 0.1)]));
var jpeg = RenderedText.Jpeg(rainbow);
Check("JPEG beginnt mit den Quantisierungstabellen", jpeg[2] == 0xFF && jpeg[3] == 0xDB && SourceMedia.Load(jpeg) != null);
var emoji = new RenderedText("A😀B❤️1", new(), 16, orange, null);
Check("Emoji sind farbige Bilder", emoji.Items.Count(i => i[0] == 8) == 2 && emoji.Strip.Pixels.Distinct().Count() > 20);
Check("Ziffern sind keine Emoji", new RenderedText("123#*", new(), 16, orange, null).Items.All(i => i[0] == 0));
var system = new RenderedText("Größe gjp 漢", new("Arial"), 16, orange, null);
Check("Systemschrift", system.Strip.Pixels.Count(p => p == orange) > 60);
Check("Kaputte Bilder werden abgelehnt", SourceMedia.Load([1, 2, 3]) == null && SourceMedia.Load([]) == null);
var release = """{"tag_name":"v0.900","html_url":"https://x/r","draft":false,"prerelease":false,"assets":[{"name":"A.dmg","browser_download_url":"https://x/d"},{"name":"A.exe","browser_download_url":"https://x/e"},{"name":"A.exe.sig","browser_download_url":"https://x/s"}]}""";
Check("Release lesen", Release.Parse(release) is { Version: "0.900", File: "https://x/e", Signature: "https://x/s" });
Check("Release ohne Unterschrift ablehnen", Release.Parse(release.Replace("A.exe.sig", "B.sig")) == null && Release.Parse("[]") == null && Release.Parse("x") == null);
// Testvektor 2 aus RFC 8032
const string key = "PUAXw+hDiVqStwqnTRt+vJyYLM8uxJaMwM1V8Sr0Zgw=", sign = "kqAJqfDUyrhyDoILXlQvU9Bn28pZNX4UOeCRtRVLvlqmXx5aj4RaL8CnyzMZGrBDW7gYlrIowwQR7gFhFgEpiAA=";
// Gegenprobe mit einer echten, auf dem Mac unterschriebenen Datei, falls sie gerade vorliegt.
if (Directory.Exists("../build") && Directory.GetFiles("../build", "Pixel Display *.sig").Order().ToArray() is [.., var signed])
{
    var real = File.ReadAllBytes(signed[..^4]);
    Check("Unterschrift: echte Veröffentlichung", Release.IsGenuine(real, File.ReadAllText(signed)));
    real[real.Length / 2] ^= 1;
    Check("Unterschrift: ein geändertes Bit fällt auf", !Release.IsGenuine(real, File.ReadAllText(signed)));
}
Check("Unterschrift: kaputte Eingaben ablehnen", !Release.IsGenuine([0x72], sign, key) && !Release.IsGenuine([0x72], "", key) && !Release.IsGenuine([0x72], "%%", key));
Check("Erkennt Sprachen", Localization.Match(["de-AT"], ["de", "en"]) == "de" && Localization.Match(["pl"], ["de", "en"]) == "en");

if (args.Length > 2)
{
    var dir = args[2];
    var list = new List<string>();
    void Save(string name, byte[] data, string hash) { File.WriteAllBytes(Path.Combine(dir, name), data); list.Add($"{name} {hash}"); }
    foreach (var (i, p) in Preset.Groups.SelectMany(g => g.Presets).Index()) { var f = p.Frames(sizes[i % 7]); Save($"{i}.gif", Gif.Encode(f), Hash([.. f.Select(x => x with { Delay = Math.Max(2, (x.Delay * 100).Rounded()) / 100 })])); }
    Save("bild.png", rainbow.Png, Hash(new Frame(rainbow, 0.1)));
    Save("emoji.jpg", emoji.Items.First(i => i[0] == 8)[4..], "-");
    File.WriteAllLines(Path.Combine(dir, "list.txt"), list);
}
return ok ? 0 : 1;
