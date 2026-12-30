#if !WINDOWS
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using PixelDisplay.Core;

namespace PixelDisplay;

/// <summary>Bedient die App am simulierten Display und legt von jeder Seite ein Bild ab. Nicht in der Windows-Fassung enthalten.</summary>
static class SelfCheck
{
    private static int failed;
    private static void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "ok    " : "FEHLER")} {what}"); if (!ok) failed++; }
    private static async Task<bool> Until(Func<bool> f, int seconds = 15) { for (var i = 0; i < seconds * 20; i++) { if (f()) return true; await Task.Delay(50); } return false; }
    private static async Task Idle() { await Task.Delay(150); await Until(() => Models.Link.Busy == null && !Models.Slots.IsMoving); await Task.Delay(100); }
    private static void Shot(Window w, string file) { using var b = new RenderTargetBitmap(new((int)w.Bounds.Width * 2, (int)w.Bounds.Height * 2), new(192, 192)); b.Render(w); b.Save(file, PngBitmapEncoderOptions.Default); }

    public static async Task Run(DemoTransport display, string folder)
    {
        Directory.CreateDirectory(folder);
        try
        {
            var (l, s) = (Models.Link, Models.Slots);
            var w = App.Window!;
            l.Scan(); Check(await Until(() => l.Found.Count == 1), "Display gefunden");
            l.Connect("DEMO"); Check(await Until(() => l.IsConnected && l.Detected != null && l.Firmware != null), "verbunden, Größe und Firmware erkannt");
            Check(l.Size == new DisplaySize(64, 16), "64 × 16"); await Idle();

            var p = Preset.Groups[0].Presets[0];
            void Fill(int n) { var f = p.Frames(l.Size); l.Send(p.DisplayName, Command.Gif(Gif.Encode(f), n), n, f); }
            Fill(1); await Idle(); Fill(2); await Idle(); Fill(3); await Idle();
            Check(s.HasContent && s[3]?.Gif != null && s.Previews.Count == 3, "drei Plätze belegt");
            display.Log.Clear();
            s.Remove(2); await Task.Delay(400); await Idle(); await Idle();
            Check(s[2]?.Gif != null && s[3] is { Gif: null } && s.NextMove == null, "nach dem Löschen rückt Platz 3 auf");
            Check(display.Log.Any(b => b.Length == 7 && b[2] == 2 && b[3] == 1 && b[6] == 3), "alter Platz auf dem Display gelöscht");
            Check(l.OnScreen == null, "danach alle im Wechsel");

            var events = Models.Events;
            events.Save(new CustomCountdown { Name = "Urlaub", Date = DateOnly.FromDateTime(DateTime.Today.AddDays(12)), Icon = CustomCountdown.Symbol.Palm });
            Check(events.Group.Presets.Count == 1 && Settings.Get<List<CustomCountdown>>("customCountdowns", []) is [var back] && back == events.Items[0], "eigener Countdown gespeichert");
            l.Occupy(3, null); Models.Countdown.Start(events.Group.Presets[0], 3); await Idle();
            Check(s[3]?.Title == "Urlaub" && Settings.Get<string?>("countdownDay", null) != null, "Countdown gesendet und Tag gemerkt");

            Models.Draw.Touch(2, 2, true); Models.Draw.Touch(30, 12, false); Models.Draw.Color = new(0, 200, 255); Models.Draw.Touch(40, 3, true); Models.Draw.Touch(60, 12, false);
            Check(Models.Draw.Canvas[2, 2] != RGB.Black && Models.Draw.CanUndo, "gezeichnet");
            display.Log.Clear(); Models.Draw.SetLive(true); await Until(() => display.Log.Count(b => b[2] == 5) >= 1024, 40);
            Check(display.Log.Count(b => b[2] == 5 && b.Length == 10) == 1024, "Live-Zeichnen überträgt alle Pixel"); Models.Draw.SetLive(false); await Idle();

            await using (var png = new MemoryStream(p.Frames(new(64, 32))[0].Image.Png)) await Models.Media.Load("Motiv.png", png);
            Check(Models.Media.Frames.Length == 1, "Bild geladen");

            if (await Until(() => Models.Claude.Usage != null || Models.Claude.State is ClaudeModel.Status.LoggedOut or ClaudeModel.Status.Missing or ClaudeModel.Status.Failed, 1) is false) { Models.Claude.Refresh(); await Until(() => Models.Claude.State != ClaudeModel.Status.Loading, 60); }
            Console.WriteLine($"       Claude: {Models.Claude.State}");
            Check(Models.Claude.OverwritesUnknown, "Platz 4 ist unbekannt, also Rückfrage"); 
            Models.Claude.TurnOn(); await Task.Delay(300); await Idle(); await Idle();
            if (Models.Claude.Usage != null) Check(s[4]?.Title == "Claude-Limits" && Models.Claude.Slot == 4, "Limits liegen auf Platz 4");
            Models.Claude.TurnOff(); await Task.Delay(400); await Idle();
            Check(!Models.Claude.Active && s[4]?.Gif == null, "Limits wieder entfernt");

            foreach (var (theme, code) in new[] { (ThemeVariant.Light, "de"), (ThemeVariant.Light, "en"), (ThemeVariant.Dark, "de") })
            {
                events.Save(events.Items[0] with { Name = code == "de" ? "Urlaub" : "Vacation" });
                Application.Current!.RequestedThemeVariant = theme; Language.Choice = code; await Task.Delay(500);
                foreach (var (i, page) in MainWindow.Pages.Index()) { w.Go(page.Title); await Task.Delay(page.Title == "Presets" ? 1200 : 600); Shot(w, Path.Combine(folder, $"{code}-{theme}-{i + 1}.png")); }
            }
            foreach (var code in Language.Available) { Language.Choice = code; await Task.Delay(200); w.Go("Einstellungen"); await Task.Delay(300); }
            Language.Choice = "de"; await Task.Delay(300);
            CountdownEditor.Open(events.Items[0]); await Task.Delay(600);
            Shot(w.OwnedWindows[0], Path.Combine(folder, "Countdown.png")); w.OwnedWindows[0].Close();
            _ = Dialog.Ask(w, "Pixel Display installieren?", "Die App wird für dein Benutzerkonto eingerichtet, erscheint im Startmenü und wird danach geöffnet.", "Installieren"); await Task.Delay(400);
            Shot(w.OwnedWindows[0], Path.Combine(folder, "Rueckfrage.png")); w.OwnedWindows[0].Close();
            l.Disconnect(); Check(!l.IsConnected && s.HasContent, "getrennt, Vorschauen bleiben");
        }
        catch (Exception e) { Check(false, e.ToString()); }
        Console.WriteLine(failed == 0 ? "Alles in Ordnung" : $"{failed} Fehler");
        App.Quit();
    }
}
#endif
