using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Avalonia.Threading;
using PixelDisplay.Core;
using static PixelDisplay.Core.Localization;

namespace PixelDisplay;

/// <summary>Lebt unabhängig vom Fenster, damit Verbindung und Claude-Anzeige auch bei geschlossenem Fenster weiterlaufen.</summary>
static class Models
{
    public static readonly SlotStore Slots = new();
    public static readonly EventStore Events = new();
    public static readonly CountdownModel Countdown = new();
    public static readonly ClaudeModel Claude = new();
    public static readonly DrawModel Draw = new();
    public static readonly MediaModel Media = new();
    public static DisplayLink Link { get; private set; } = null!;

    public static void Start(ITransport transport)
    {
        Link = new(transport);
        Link.ConnectionChanged += () => { Draw.ConnectionChanged(); Claude.ConnectionChanged(); Countdown.Retry(); };
        Link.SizeChanged += () => { Draw.Resize(Link.Size); Media.Render(); Claude.Show(); Countdown.Retry(); };
        // Auf eigenen Plätzen laufen Claude-Anzeige und Countdown nebeneinander. Es endet nur, was überschrieben wird,
        // und „Nur anzeigen“ endet mit jedem anderen Inhalt.
        Link.Occupied += slot =>
        {
            if (Claude.Slot == 0 || Claude.Slot == slot) Claude.SetActive(false);
            if (Countdown.Slot == 0 || Countdown.Slot == slot) Countdown.Stop();
        };
        Link.ScreenChanged += () => { Claude.Show(); Countdown.Retry(); };
        Draw.Resize(Link.Size);
        Countdown.Resume();
        if (Settings.Get("claudeActive", false)) Claude.SetActive(true);
        Link.Start();
    }
    public static Preset? Find(string id) => Preset.Groups.Append(Events.Group).SelectMany(g => g.Presets).FirstOrDefault(p => p.Id == id);
}

/// <summary>Merkt sich je Display, was zuletzt auf welchen Speicherplatz gesendet wurde. Auslesen lässt das Protokoll die Plätze nicht.</summary>
sealed class SlotStore
{
    /// <summary>Ohne Bilddaten gilt der Platz als gelöscht. <c>Windows</c>: die gesendeten Daten, damit der Inhalt unverändert umziehen kann.</summary>
    public sealed record Entry(string Title, DateTime Date, byte[]? Gif = null, IReadOnlyList<byte[]>? Windows = null);

    private static readonly string File_ = Path.Combine(Settings.Folder, "Speicherplaetze.json");
    private readonly Dictionary<string, Dictionary<int, Entry>> entries = Load();
    public Dictionary<int, IReadOnlyList<Frame>> Previews { get; private set; } = [];
    public bool IsMoving { get; private set; }
    /// <summary>Bleibt nach dem Trennen erhalten, damit die Vorschau auch ohne Verbindung sichtbar ist.</summary>
    private string display = Settings.Get("slotsDisplay", "");

    public SlotStore() => Decode();
    private static Dictionary<string, Dictionary<int, Entry>> Load()
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, Dictionary<int, Entry>>>(File.ReadAllBytes(File_)) ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }
    public Entry? this[int n] => entries.GetValueOrDefault(display)?.GetValueOrDefault(n);
    private static IEnumerable<int> All => Enumerable.Range(1, 10);
    private bool? Filled(int n) => this[n] is { } e ? e.Gif != null : null;

    public void Select(string id) { if (id == display) return; display = id; Settings.Set("slotsDisplay", id); Decode(); App.Changed(); }
    public void Stored(int n, string title, IReadOnlyList<Frame> frames, IReadOnlyList<byte[]> windows, string on) { if (n > 0) Set(n, new(title, DateTime.Now, Gif.Encode(frames), windows), on); }
    public void Deleted(IEnumerable<int> slots, string on) { foreach (var n in slots) Set(n, new("Leer", DateTime.Now), on); }

    public (int From, int To)? NextMove => SlotGaps.NextMove(All.Select(Filled));
    public bool HasContent => All.Any(n => Filled(n) == true);
    /// <summary>Ein sicher leerer Platz. Platz 11 bietet keine App zum Speichern an.</summary>
    public int EmptySlot => All.Where(n => Filled(n) == false).FirstOrDefault(11);
    /// <summary>Der nächste freie Platz ohne Lücke davor, oder null, wenn alle belegt sind.</summary>
    public int? NextFree => All.Where(n => Filled(n) != true).Select(n => (int?)n).FirstOrDefault();

    /// <summary>Löscht einen Platz und lässt die folgenden aufrücken.</summary>
    public void Remove(int n)
    {
        // Endet nur, was auf diesem Platz läuft, ein nur angezeigter Inhalt bleibt.
        if (Models.Countdown.RunsOn(n)) Models.Countdown.Stop();
        if (Models.Claude.Active && Models.Claude.Slot == n) Models.Claude.SetActive(false);
        Models.Link.Send(Tr("Platz {0} löschen", n), Command.DeleteSlot(n), true, on =>
        {
            Deleted([n], on);
            if (NextMove != null) CloseGaps(); else if (Models.Link.OnScreen != 0) Models.Link.ShowAll();
        });
    }
    /// <summary>Lässt Inhalte in davorliegende Lücken aufrücken. Der alte Platz wird erst gelöscht, wenn der neue bestätigt ist.</summary>
    public async void CloseGaps()
    {
        if (IsMoving || NextMove == null) return;
        var (link, countdown, claude, id) = (Models.Link, Models.Countdown, Models.Claude, display);
        IsMoving = true; App.Changed();
        try
        {
            while (display == id && NextMove is var (from, to) && this[from] is { Gif: { } gif } e)
            {
                var title = Tr("Platz {0} rückt auf", from);
                Set(to, e, await link.Deliver(title, Command.Moved(e.Windows, to) ?? Command.Gif(gif, to)));
                countdown.Moved(from, to); claude.Moved(from, to);
                Deleted([from], await link.Deliver(title, Command.DeleteSlot(from)));
            }
            link.Say(Tr("Lücken geschlossen"));
        }
        catch (LinkException e) { link.Say(Tr("Aufrücken abgebrochen: {0}", e.Message), true); }
        IsMoving = false; App.Changed();
        // Das Umziehen verdrängt einen nur angezeigten Inhalt.
        if (countdown.Preset != null && countdown.Slot == 0) countdown.Redraw();
        else if (claude.Active && claude.Slot == 0) claude.ConnectionChanged();
        else if (link.IsConnected) link.ShowAll();
    }

    private void Set(int n, Entry e, string on)
    {
        if (!entries.TryGetValue(on, out var all)) entries[on] = all = [];
        all[n] = e;
        if (on == display) Decode();
        try { Settings.WriteSafely(File_, JsonSerializer.SerializeToUtf8Bytes(entries)); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Models.Link.Say(x.Message, true); }
        App.Changed();
    }
    private void Decode()
    {
        Previews = [];
        foreach (var (n, e) in entries.GetValueOrDefault(display) ?? [])
            if (e.Gif != null && SourceMedia.Load(e.Gif) is { } m)
                Previews[n] = [.. m.Frames.Select(f => new Frame(SourceMedia.Fit(f.Image, new(f.Image.Width, f.Image.Height), ScaleMode.Stretch, false), f.Delay))];
    }
}

/// <summary>Die selbst angelegten Countdowns.</summary>
sealed class EventStore
{
    public const string GroupId = "Eigene Countdowns";
    public List<CustomCountdown> Items { get; } = Settings.Get<List<CustomCountdown>>("customCountdowns", []);
    /// <summary>Das nächste Ereignis zuerst, vergangene zum Schluss.</summary>
    public PresetGroup Group => new(GroupId, "CalendarClock", [], [.. Items.OrderBy(c => c.Days() is var d && d < 0 ? 1_000_000 - d : d).Select(c => c.Preset)]);
    public void Save(CustomCountdown c)
    {
        var i = Items.FindIndex(x => x.Id == c.Id);
        if (i < 0) Items.Add(c); else Items[i] = c;
        Persist(); Models.Countdown.Edited(c.PresetId, c.Preset);
    }
    public void Delete(CustomCountdown c) { Items.RemoveAll(x => x.Id == c.Id); Persist(); Models.Countdown.Edited(c.PresetId, null); }
    private void Persist() { Settings.Set("customCountdowns", Items); App.Changed(); }
}

/// <summary>Sendet ein täglich wechselndes Motiv neu, sobald ein neuer Tag beginnt. Klappt das gerade nicht
/// (Ruhezustand, Display getrennt, keine Bestätigung), wird es nachgeholt.</summary>
sealed class CountdownModel
{
    public Preset? Preset { get; private set; }
    public int Slot { get; private set; }
    /// <summary>Der Tag, den das Display zuletzt bestätigt hat.</summary>
    private string? shownDay;
    private long lastTry = long.MinValue / 2;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMinutes(1) };
    public CountdownModel() => timer.Tick += (_, _) => Update();

    /// <summary>Setzt nach einem Neustart der App den laufenden Countdown fort.</summary>
    public void Resume()
    {
        if (Settings.Get<string?>("countdownPreset", null) is not { } id || Models.Find(id) is not { Daily: true } p) return;
        shownDay = Settings.Get<string?>("countdownDay", null);
        Run(p, Settings.Get("countdownSlot", 0));
    }
    public void Start(Preset p, int slot) { Settings.Set<string?>("countdownDay", null); shownDay = null; lastTry = long.MinValue / 2; Run(p, slot); }
    public void Stop()
    {
        if (Preset == null) return;
        Preset = null; timer.Stop();
        Settings.Set<string?>("countdownPreset", null);
        Models.Link.KeepConnected("countdown", false);
        App.Changed();
    }
    public bool RunsOn(int slot) => Preset != null && Slot == slot;
    /// <summary>Der Inhalt ist auf einen anderen Speicherplatz umgezogen.</summary>
    public void Moved(int from, int to) { if (RunsOn(from)) { Slot = to; Settings.Set("countdownSlot", to); } }
    /// <summary>Nach dem Bearbeiten oder Löschen eines eigenen Countdowns.</summary>
    public void Edited(string id, Preset? p) { if (Preset?.Id != id) return; if (p != null) { Preset = p; Redraw(); } else Stop(); }
    public void Redraw() { shownDay = null; Retry(); }
    public void Retry() { lastTry = long.MinValue / 2; Update(); }

    private void Run(Preset p, int slot)
    {
        Preset = p; Slot = slot;
        Settings.Set("countdownPreset", p.Id); Settings.Set("countdownSlot", slot);
        Models.Link.KeepConnected("countdown", true);
        timer.Start();
        Update();
        App.Changed();
    }
    /// <summary>Sendet nur, wenn der bestätigte Tag nicht der heutige ist, und höchstens einmal je Minute.</summary>
    private void Update()
    {
        var link = Models.Link;
        var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (Preset is not { } p || shownDay == today || !link.IsConnected || (link.Detected ?? link.ManualSize) == null || !link.MayUpdate(Slot) || Environment.TickCount64 - lastTry < 50_000) return;
        lastTry = Environment.TickCount64;
        var f = p.Frames(link.Size);
        link.Send(p.DisplayName, Command.Gif(Gif.Encode(f), Slot), Slot, f, true, () => { if (Preset?.Id == p.Id) { shownDay = today; Settings.Set("countdownDay", today); } });
    }
}

/// <summary>Fragt die Limits über Anthropics eigenen Befehl <c>claude -p "/usage"</c> ab. Das verbraucht keine Tokens,
/// und die Anmeldung bleibt bei Claude Code: Diese App liest keine Zugangsdaten.</summary>
sealed class ClaudeModel
{
    public enum Status { Unknown, Loading, Ok, Missing, LoggedOut, Failed }
    public ClaudeUsage? Usage { get; private set; }
    public Status State { get; private set; }
    public DateTime? Updated { get; private set; }
    public bool Active { get; private set; }
    public int Minutes { get; set { field = value; Settings.Set("claudeMinutes", value); if (Active) Schedule(TimeSpan.FromMinutes(value)); } } = Math.Max(1, Settings.Get("claudeMinutes", 5));
    /// <summary>Der belegte Speicherplatz, 0 für „allein anzeigen“.</summary>
    public int Slot { get; private set { field = value; Settings.Set("claudeSlot", value); } } = Settings.Get("claudeSlot", 0);
    /// <summary>Ob die Limits mit den Speicherplätzen wechseln oder allein stehen.</summary>
    public bool Rotates { get; private set { field = value; Settings.Set("claudeRotates", value); } } = Settings.Get("claudeRotates", true);
    private bool isSending, resumesRotation;
    private PixelBuffer? shown;
    private readonly DispatcherTimer timer = new();
    public ClaudeModel() => timer.Tick += (_, _) => Refresh();

    private void Schedule(TimeSpan t) { timer.Stop(); timer.Interval = t; timer.Start(); }
    public void SetActive(bool on)
    {
        if (on == Active) return;
        Active = on; shown = null;
        Settings.Set("claudeActive", on);
        Models.Link.KeepConnected("claude", on);
        if (on) { Show(); Refresh(); } else timer.Stop();
        App.Changed();
    }
    /// <summary>Ob beim Einschalten ein Platz belegt würde, dessen Inhalt die App nicht kennt.</summary>
    public bool OverwritesUnknown => Rotates && Models.Slots.NextFree is { } n && Models.Slots[n] == null;
    public void TurnOn()
    {
        if (Active) return;
        var n = 0;
        if (Rotates)
        {
            if (Models.Slots.NextFree is not { } free) { Models.Link.Say(Tr("Alle 10 Speicherplätze sind belegt. Lösche zuerst einen."), true); return; }
            n = free;
        }
        resumesRotation = n > 0;
        Models.Link.Occupy(n, n > 0 ? null : 0);
        Slot = n;
        SetActive(true);
    }
    /// <summary>Nimmt die Limits auch vom Display.</summary>
    public void TurnOff()
    {
        if (!Active) return;
        SetActive(false);
        if (!Models.Link.IsConnected) Models.Link.Say(Tr("Das Display ist nicht verbunden und zeigt die Limits noch an."), true);
        else if (Slot > 0) Models.Slots.Remove(Slot); else Models.Link.ShowAll();
    }
    public void SetRotates(bool on)
    {
        var was = Active;
        if (was) TurnOff();
        Rotates = on;
        if (was && !OverwritesUnknown) TurnOn();
        App.Changed();
    }
    public void Moved(int from, int to) { if (Active && Slot == from) Slot = to; }

    public async void Refresh()
    {
        if (State == Status.Loading) return;
        if (ClaudeCli.Find() is not { } cli) { State = Status.Missing; App.Changed(); if (Active) Schedule(TimeSpan.FromMinutes(1)); return; }
        State = Status.Loading; App.Changed();
        var json = await ClaudeCli.Run(cli, "-p", "/usage", "--output-format", "json", "--no-session-persistence", "--strict-mcp-config");
        if (ClaudeUsage.Parse(Read(json, "result")?.GetString() ?? "") is { } u) { Usage = u; Updated = DateTime.Now; State = Status.Ok; Show(); }
        else State = Read(await ClaudeCli.Run(cli, "auth", "status"), "loggedIn") is { ValueKind: JsonValueKind.False } ? Status.LoggedOut : Status.Failed;
        // Direkt nach dem Anmelden fehlt oft noch das Netz, dann bald erneut versuchen.
        if (Active) Schedule(TimeSpan.FromMinutes(State == Status.Ok ? Minutes : 1));
        App.Changed();
    }
    private static JsonElement? Read(string json, string key)
    {
        try { var e = JsonDocument.Parse(json).RootElement; return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && (key != "result" || v.ValueKind == JsonValueKind.String) ? v : null; }
        catch (JsonException) { return null; }
    }
    /// <summary>Überträgt nur, wenn sich das Bild geändert hat.</summary>
    public async void Show()
    {
        var link = Models.Link;
        if (!Active || isSending || !link.IsConnected || !link.MayUpdate(Slot) || Usage is not { } u || Models.Slots.IsMoving) return;
        var image = u.Image(link.Size);
        if (image.Equals(shown)) return;
        var n = Slot;
        var command = Command.Png(image.Png, n);
        isSending = true;
        try
        {
            var on = await link.Deliver("Claude-Limits", command);
            Models.Slots.Stored(n, "Claude-Limits", [new(image, 1)], command.Windows, on);
            if (!Active || Slot != n) return;
            shown = image;
            if (resumesRotation) { resumesRotation = false; link.ShowAll(); }
        }
        catch (LinkException e) { link.Say($"{Tr("Claude-Limits")}: {e.Message}", true); }
        finally { isSending = false; }
    }
    /// <summary>Auf einem Platz bleibt das Bild auch ohne Verbindung gespeichert und muss nicht neu übertragen werden.</summary>
    public void ConnectionChanged() { if (Slot == 0 || Models.Slots[Slot]?.Title != "Claude-Limits") shown = null; Show(); }

    /// <summary>Die Anmeldung läuft in einem eigenen Fenster, weil Claude Code dabei Rückfragen stellen kann.</summary>
    public void Login()
    {
        if (ClaudeCli.Find() is not { } cli) { State = Status.Missing; App.Changed(); return; }
        try
        {
            if (!OperatingSystem.IsWindows()) return;
            // Von /k bleibt das äußere Anführungszeichenpaar nicht stehen, darum doppelt.
            Process.Start(new ProcessStartInfo("cmd.exe") { Arguments = $"/k \"\"{cli}\" auth login --claudeai\"", UseShellExecute = true, WorkingDirectory = Path.GetTempPath() });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Models.Link.Say(e.Message, true); }
    }
}

static class ClaudeCli
{
    public static string? Find()
    {
        static string Dir(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        string home = Dir(Environment.SpecialFolder.UserProfile), roaming = Dir(Environment.SpecialFolder.ApplicationData), local = Dir(Environment.SpecialFolder.LocalApplicationData);
        if (!OperatingSystem.IsWindows()) return Environment.GetEnvironmentVariable("PIXELDISPLAY_CLAUDE") ?? new[] { Path.Combine(home, ".local/bin/claude"), "/opt/homebrew/bin/claude", "/usr/local/bin/claude" }.FirstOrDefault(File.Exists);
        var fixedPlaces = new[] { Path.Combine(home, ".local", "bin", "claude.exe"), Path.Combine(local, "Microsoft", "WinGet", "Links", "claude.exe") }
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Where(Path.IsPathFullyQualified).Select(p => Path.Combine(p.Trim(), "claude.exe")))
            .Append(Path.Combine(roaming, "npm", "node_modules", "@anthropic-ai", "claude-code", "bin", "claude.exe"))
            .Append(Path.Combine(roaming, "npm", "claude.cmd"));
        if (fixedPlaces.FirstOrDefault(File.Exists) is { } hit) return hit;
        // Die Claude-Desktop-App bringt den Befehl mit: claude-code\<Version>\…\claude.exe
        var packages = Path.Combine(local, "Packages");
        var roots = new List<string> { Path.Combine(roaming, "Claude", "claude-code") };
        try { if (Directory.Exists(packages)) roots.AddRange(Directory.GetDirectories(packages, "Claude_*").Select(p => Path.Combine(p, "LocalCache", "Roaming", "Claude", "claude-code"))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        foreach (var root in roots.Where(Directory.Exists))
        {
            try
            {
                foreach (var v in Directory.GetDirectories(root).OrderByDescending(d => Version.TryParse(Path.GetFileName(d), out var n) ? n : new Version(0, 0)))
                    if (Directory.EnumerateFiles(v, "claude.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 }).FirstOrDefault() is { } exe) return exe;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return null;
    }
    public static Task<string> Run(string path, params string[] args) => Task.Run(async () =>
    {
        var info = new ProcessStartInfo(path, args)
        {
            CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath(),
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
        };
        try
        {
            using var p = Process.Start(info)!;
            p.StandardInput.Close();
            _ = p.StandardError.ReadToEndAsync();
            var text = p.StandardOutput.ReadToEndAsync();
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            try { await p.WaitForExitAsync(limit.Token); } catch (OperationCanceledException) { p.Kill(true); return ""; }
            return await text;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return ""; }
    });
}

enum Tool { Pen, Eraser, Fill, Pick }

sealed class DrawModel
{
    public PixelBuffer Canvas { get; private set; } = new(64, 16);
    public Tool Tool = Tool.Pen;
    public RGB Color = new(255, 89, 31);
    public int Brush = 1;
    public bool Live { get; private set; }
    private readonly List<PixelBuffer> history = [];
    private (int X, int Y)? last;
    public bool CanUndo => history.Count > 0;

    public void Resize(DisplaySize s)
    {
        if (s.Width == Canvas.Width && s.Height == Canvas.Height) return;
        var n = new PixelBuffer(s);
        for (var y = 0; y < Math.Min(n.Height, Canvas.Height); y++) for (var x = 0; x < Math.Min(n.Width, Canvas.Width); x++) n[x, y] = Canvas[x, y];
        Canvas = n; history.Clear(); Live = false;
        App.Changed();
    }
    private void Remember() { history.Add(Canvas); if (history.Count > 100) history.RemoveAt(0); }
    private void Apply(PixelBuffer n)
    {
        if (Live)
        {
            Models.Link.Occupy(0, 0);
            var diff = Enumerable.Range(0, n.Pixels.Length).Where(i => n.Pixels[i] != Canvas.Pixels[i]).Select(i => KeyValuePair.Create(i, n.Pixels[i])).ToList();
            if (diff.Count > 0) Models.Link.SendPixels(diff, n.Width);
        }
        Canvas = n;
        App.Changed();
    }
    public void Undo() { if (!CanUndo) return; var p = history[^1]; history.RemoveAt(history.Count - 1); Apply(p); }
    public void Replace(PixelBuffer b) { Remember(); Apply(b); }
    public void Clear() => Replace(new(Canvas.Width, Canvas.Height));

    public void SetLive(bool on)
    {
        if (on == Live) return;
        Live = on && Models.Link.IsConnected;
        App.Changed();
        if (!Models.Link.IsConnected) return;
        Models.Link.Send("Live-Zeichnen", Command.DrawMode(on), !on);
        // Auch schwarze Pixel, falls das Display den alten Inhalt stehen lässt.
        if (on) Models.Link.SendPixels(Canvas.Pixels.Select((c, i) => KeyValuePair.Create(i, c)), Canvas.Width);
    }
    public void ConnectionChanged() { if (!Models.Link.IsConnected) Live = false; }

    public void Touch(int x, int y, bool began)
    {
        if (began) { last = null; if (Tool != Tool.Pick) Remember(); }
        switch (Tool)
        {
            case Tool.Pick:
                if (Canvas.Contains(x, y)) { Color = Canvas[x, y]; App.Changed(); }
                break;
            case Tool.Fill:
                if (!began || !Canvas.Contains(x, y) || Canvas[x, y] == Color) return;
                {
                    var n = Canvas.Clone();
                    var from = n[x, y];
                    var stack = new Stack<(int, int)>([(x, y)]);
                    while (stack.TryPop(out var p))
                    {
                        var (a, b) = p;
                        if (!n.Contains(a, b) || n[a, b] != from) continue;
                        n[a, b] = Color;
                        stack.Push((a + 1, b)); stack.Push((a - 1, b)); stack.Push((a, b + 1)); stack.Push((a, b - 1));
                    }
                    Apply(n);
                }
                break;
            default:
                {
                    var n = Canvas.Clone();
                    var c = Tool == Tool.Pen ? Color : RGB.Black;
                    var (x0, y0) = last ?? (x, y);
                    var steps = Math.Max(Math.Max(Math.Abs(x - x0), Math.Abs(y - y0)), 1);
                    for (var s = 0; s <= steps; s++) // Lücken bei schnellen Bewegungen schließen
                    {
                        int cx = x0 + (int)((double)(x - x0) * s / steps).Rounded(), cy = y0 + (int)((double)(y - y0) * s / steps).Rounded();
                        for (var dy = 0; dy < Brush; dy++) for (var dx = 0; dx < Brush; dx++) n.Set(cx + dx - Brush / 2, cy + dy - Brush / 2, c);
                    }
                    last = (x, y);
                    if (!n.Equals(Canvas)) Apply(n);
                }
                break;
        }
    }
}

sealed class MediaModel
{
    public string? Name { get; private set; }
    public string? Error { get; private set; }
    public ScaleMode Mode { get; set { field = value; Render(); } }
    public bool Smooth { get; set { field = value; Render(); } } = true;
    public Frame[] Frames { get; private set; } = [];
    private SourceMedia? source;

    public async Task Load(string name, Stream stream)
    {
        SourceMedia? s = null;
        try
        {
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            s = await Task.Run(() => SourceMedia.Load(copy.ToArray()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (s == null) { Error = Tr("„{0}“ ist kein lesbares Bild.", name); App.Changed(); return; }
        Error = s.Count > SourceMedia.MaxFrames ? Tr("Lange Animation: Es werden nur die ersten {0} Bilder verwendet.", SourceMedia.MaxFrames) : null;
        source = s; Name = name;
        Render();
    }
    public void Render()
    {
        Frames = [.. (source?.Frames ?? []).Select(f => new Frame(SourceMedia.Fit(f.Image, Models.Link.Size, Mode, Smooth), f.Delay))];
        App.Changed();
    }
}

/// <summary>Sprache der Oberfläche und, davon unabhängig, der Texte in den Presets.</summary>
static class Language
{
    public static readonly string[] Available = ["de", "en", "es", "fr", "it", "pt"];
    /// <summary>Leer: wie Windows.</summary>
    public static string Choice { get => Settings.Get("language", ""); set { Settings.Set("language", value); Apply(); App.Rebuild(); } }
    /// <summary>Leer: wie die App.</summary>
    public static string DisplayChoice { get => Settings.Get("displayLanguage", ""); set { Settings.Set("displayLanguage", value); Apply(); App.Rebuild(); } }
    private static string? displayCode;

    public static string Name(string code) { var n = CultureInfo.GetCultureInfo(code).NativeName; return char.ToUpper(n[0]) + n[1..]; }
    public static void Apply()
    {
        var code = Available.Contains(Choice) ? Choice : Localization.Match(System_(), Available);
        Localization.Interface = Table($"{code}.Localizable");
        foreach (var (k, v) in Table($"{code}.Windows")) Localization.Interface[k] = v;
        var display = Available.Contains(DisplayChoice) ? DisplayChoice : code;
        Localization.Display = Table($"{display}.Display");
        // Ein laufender Countdown soll nicht bis Mitternacht in der alten Sprache bleiben.
        if (displayCode != null && displayCode != display) Models.Countdown.Redraw();
        displayCode = display;
    }
    private static IEnumerable<string> System_()
    {
#if WINDOWS
        try { return [.. Windows.System.UserProfile.GlobalizationPreferences.Languages]; } catch (Exception) { }
#endif
        return [CultureInfo.CurrentUICulture.Name];
    }
    private static Dictionary<string, string> Table(string name) => Text(name) is { } t ? Localization.Parse(t) : [];
    public static string? Text(string resource)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource);
        if (s == null) return null;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
