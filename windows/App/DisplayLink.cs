using Avalonia.Threading;
using PixelDisplay.Core;
using static PixelDisplay.Core.Localization;

namespace PixelDisplay;

enum LinkState { Off, Idle, Scanning, Connecting, Connected }

/// <summary>Verbindung zum Display und Warteschlange der Befehle, entspricht Bluetooth.swift. Läuft vollständig auf dem UI-Thread.</summary>
sealed class DisplayLink
{
    public sealed record Device(string Id, string Name, int Rssi);

    public LinkState State { get; private set; } = LinkState.Off;
    /// <summary>Name des Displays oder der Grund, warum Bluetooth nicht bereit ist.</summary>
    public string Detail { get; private set; } = "Bluetooth wird gestartet …";
    public List<Device> Found { get; } = [];
    public DisplaySize? Detected { get; private set; }
    public byte? DeviceType { get; private set; }
    public string? Firmware { get; private set; }
    public string? Busy { get; private set; }
    public double Progress { get; private set; }
    public (string Text, bool IsError)? Message { get; private set; }
    public void Say(string text, bool isError = false) { Message = (text, isError); if (isError) Log.Write(text); App.Changed(); }
    /// <summary>Vom Benutzer festgelegte Größe, hat Vorrang vor der erkannten.</summary>
    public DisplaySize? ManualSize
    {
        get;
        set { if (field == value) return; field = value; Settings.Set("manualSize", value is { } v ? new[] { v.Width, v.Height } : null); SizeChanged?.Invoke(); App.Changed(); }
    } = Settings.Get<int[]?>("manualSize", null) is [> 0 and <= 1024, > 0 and <= 1024] a ? new(a[0], a[1]) : null;

    public DisplaySize Size => ManualSize ?? Detected ?? new(64, 16);
    public bool IsConnected => State == LinkState.Connected;

    /// <summary>Meldet, welcher Platz neu belegt wird, 0 für „Nur anzeigen“. Automatik-Modi beenden sich, wenn es sie betrifft.</summary>
    public event Action<int>? Occupied;
    public event Action? ScreenChanged, ConnectionChanged, SizeChanged;
    /// <summary>Was gerade zu sehen ist: null für alle Plätze im Wechsel, 0 für einen nur angezeigten Inhalt, sonst ein einzelner Platz.</summary>
    public int? OnScreen
    {
        get;
        private set { if (field == value) return; field = value; Settings.Set("onScreen", value); Dispatcher.UIThread.Post(() => ScreenChanged?.Invoke()); }
    } = Settings.Get<int?>("onScreen", null);
    /// <summary>Ein Inhalt auf einem Platz wartet mit seiner Aktualisierung, solange etwas anderes zu sehen ist. Sonst würde er es verdrängen.</summary>
    public bool MayUpdate(int slot) => slot == 0 || OnScreen == null || OnScreen == slot;
    public void Occupy(int slot, int? screen) { Occupied?.Invoke(slot); OnScreen = screen; }

    private readonly HashSet<string> keepers = [];
    /// <summary>Solange ein Modus läuft, wartet die App unbegrenzt auf das zuletzt benutzte Display, statt nach 15 Sekunden aufzugeben.</summary>
    public void KeepConnected(string mode, bool on) { if (on) keepers.Add(mode); else keepers.Remove(mode); }
    private bool StaysConnected => keepers.Count > 0;

    private readonly ITransport transport;
    private string? id;
    private bool ready, wantsScan;
    private int connection;
    private CancellationTokenSource? connecting;
    private bool acked, final;
    private Task tail = Task.CompletedTask;
    private readonly Dictionary<int, RGB> pendingPixels = [];
    private bool pumping;

    public DisplayLink(ITransport t)
    {
        transport = t;
        t.Ready += why => Dispatcher.UIThread.Post(() => OnReady(why));
        t.Found += (id, name, rssi) => Dispatcher.UIThread.Post(() => OnFound(id, name, rssi));
        t.Received += data => Dispatcher.UIThread.Post(() => OnReceived(data));
        t.Lost += () => Dispatcher.UIThread.Post(() =>
        {
            if (State != LinkState.Connected) return;
            Say(Tr("Verbindung zum Display getrennt"), true); Cleanup(); Reconnect();
        });
    }
    public void Start() => transport.Start();

    // Verbindung

    private void OnReady(string? why)
    {
        ready = why == null;
        if (!ready) { if (id != null) Cleanup(); State = LinkState.Off; Detail = why!; App.Changed(); return; }
        if (State != LinkState.Off) return;
        State = LinkState.Idle;
        App.Changed();
        if (Settings.Get<string?>("lastDevice", null) is { } last) Connect(last);
        else if (wantsScan) Scan();
    }
    private void OnFound(string id, string name, int rssi)
    {
        var i = Found.FindIndex(f => f.Id == id);
        if (i < 0) Found.Add(new(id, name, rssi)); else if (Math.Abs(Found[i].Rssi - rssi) > 5 || Found[i].Name != name) Found[i] = new(id, name, rssi); else return;
        App.Changed();
    }
    public void Scan()
    {
        wantsScan = true;
        if (!ready || id != null) return;
        Found.Clear();
        State = LinkState.Scanning;
        transport.Scan(true);
        App.Changed();
    }
    public void StopScan()
    {
        wantsScan = false;
        transport.Scan(false);
        if (State == LinkState.Scanning) { State = LinkState.Idle; App.Changed(); }
    }
    public async void Connect(string target)
    {
        if (id != null || !ready) return;
        var name = Found.Find(f => f.Id == target)?.Name ?? Settings.Get("lastDeviceName", "Display");
        StopScan();
        id = target; State = LinkState.Connecting; Detail = name;
        var mine = ++connection;
        var cancel = connecting = new CancellationTokenSource();
        App.Changed();
        GiveUpLater(mine);
        try
        {
            var real = await transport.Connect(target, cancel.Token);
            if (mine != connection) { if (id == null) transport.Disconnect(); return; }
            State = LinkState.Connected; Detail = real;
            Settings.Set("lastDevice", target); Settings.Set("lastDeviceName", real);
            Models.Slots.Select(target);
            App.Changed();
            ConnectionChanged?.Invoke();
            Greet(mine);
        }
        catch (Exception e)
        {
            if (mine != connection) return;
            Say(e is LinkException ? e.Message : Tr("Verbindung fehlgeschlagen: {0}", e.Message), true);
            if (e is LinkException) Settings.Set<string?>("lastDevice", null);
            Cleanup();
            if (e is not LinkException) Reconnect();
        }
    }
    private async void GiveUpLater(int mine)
    {
        await Task.Delay(TimeSpan.FromSeconds(20));
        if (StaysConnected || mine != connection || State != LinkState.Connecting) return;
        Say(Tr("Keine Verbindung. Ist das Display eingeschaltet und die iPhone-App geschlossen?"), true);
        Cleanup();
    }
    /// <summary>Fragt den Gerätetyp ab und stellt nebenbei die Uhr.</summary>
    private async void Greet(int mine)
    {
        try
        {
            await Perform(Command.DeviceInfo(), null);
            await Task.Delay(300);
            await Perform(Command.FirmwareInfo, null);
        }
        catch (LinkException) { }
        await Task.Delay(3000);
        if (mine == connection && IsConnected && Detected == null && ManualSize == null) Say(Tr("Displaygröße nicht erkannt. Bitte unter „Einstellungen“ auswählen."), true);
    }
    public void Disconnect() { Settings.Set<string?>("lastDevice", null); Cleanup(); }
    /// <summary>Beim Beenden: gibt das Display frei, merkt es sich aber.</summary>
    public void Close() { connecting?.Cancel(); transport.Disconnect(); }
    private async void Reconnect()
    {
        if (!StaysConnected) return;
        await Task.Delay(3000);
        if (StaysConnected && ready && id == null && Settings.Get<string?>("lastDevice", null) is { } last) Connect(last);
    }
    private void Cleanup()
    {
        var was = IsConnected;
        connection++;
        connecting?.Cancel(); connecting = null;
        transport.Disconnect();
        id = null; Detected = null; Firmware = null; DeviceType = null;
        pendingPixels.Clear();
        if (ready) State = LinkState.Idle;
        App.Changed();
        if (was) ConnectionChanged?.Invoke();
        if (wantsScan) Scan();
    }

    // Senden

    /// <summary>Reiht einen Befehl ein und zeigt Fortschritt und Ergebnis an. <c>done</c> läuft nur nach Bestätigung und bekommt die Kennung des Displays.</summary>
    public async void Send(string title, Command command, bool fromMode = false, Action<string>? done = null)
    {
        if (!IsConnected || id is not { } target) { Say(Tr("Kein Display verbunden"), true); return; }
        if (!fromMode) Occupy(0, 0);
        try { await Perform(command, title); Say(Tr("{0}: erledigt", Tr(title))); done?.Invoke(target); }
        catch (LinkException e) { Say($"{Tr(title)}: {e.Message}", true); }
    }
    /// <summary>Sendet einen Inhalt und merkt ihn sich als Vorschau, falls er auf einen Speicherplatz geht.</summary>
    public void Send(string title, Command command, int slot, IReadOnlyList<Frame> preview, bool fromMode = false, Action? done = null)
    {
        if (!fromMode && IsConnected) Occupy(slot, slot > 0 ? null : 0);
        Send(title, command, true, on => { Models.Slots.Stored(slot, title, preview, command.Windows, on); done?.Invoke(); });
    }
    /// <summary>Wie <c>Send</c>, wartet aber auf die Bestätigung und liefert die Kennung des Displays.</summary>
    public async Task<string> Deliver(string title, Command command)
    {
        if (!IsConnected || id is not { } target) throw new LinkException(Tr("Kein Display verbunden"));
        await Perform(command, title);
        return target;
    }
    /// <summary>Zeigt alle belegten Plätze im Wechsel. Das Display macht das von selbst, wenn es einen leeren Platz zeigen soll.</summary>
    public void ShowAll()
    {
        Occupy(0, null);
        if (Models.Slots.HasContent) Send("Alle Plätze im Wechsel", Command.ShowSlot(Models.Slots.EmptySlot), true);
        else Send("Anzeige leeren", Command.Png(new PixelBuffer(Size).Png), true);
    }

    /// <summary>Befehle laufen streng nacheinander, denn Quittungen lassen sich keinem Befehl zuordnen.</summary>
    private Task Perform(Command command, string? title)
    {
        var job = Run(tail);
        tail = job.ContinueWith(_ => { }, TaskScheduler.Default);
        return job;

        async Task Run(Task previous)
        {
            await previous;
            if (title != null) { Busy = Tr(title); Progress = 0; App.Changed(); }
            try
            {
                try { await Transmit(command); }
                // Bleibt die Quittung für einen Inhalt aus, einmal wiederholen.
                catch (LinkException e) when (e.NoReply && command.Ack == AckMode.EachAndFinal) { await Transmit(command); }
            }
            catch (Exception e) when (e is not LinkException) { throw new LinkException(e.Message); }
            finally { if (title != null) { Busy = null; App.Changed(); } }
        }
    }
    private async Task Transmit(Command command)
    {
        if (!IsConnected) throw new LinkException(Tr("Kein Display verbunden"));
        var mine = connection;
        void Check() { if (mine != connection) throw new LinkException(Tr("Verbindung getrennt")); }
        double total = command.Windows.Sum(w => w.Length), sent = 0;
        for (var i = 0; i < command.Windows.Count; i++)
        {
            acked = final = false;
            foreach (var part in command.Windows[i].Chunk(transport.MaxChunk))
            {
                Check();
                await transport.Write(part);
                sent += part.Length;
                if (total > 2000) { Progress = sent / total; App.Changed(); }
            }
            if (command.Ack == AckMode.None) continue;
            var needsFinal = command.Ack == AckMode.EachAndFinal && i == command.Windows.Count - 1;
            var since = Environment.TickCount64;
            while (!(needsFinal ? final : acked))
            {
                Check();
                if (Environment.TickCount64 - since > 10_000) throw new LinkException(Tr("Das Display antwortet nicht. Falls das so bleibt, kurz vom Strom trennen und neu verbinden."), true);
                await Task.Delay(5);
            }
        }
    }

    /// <summary>Live-Zeichnen: mehrfach geänderte Pixel werden zusammengefasst, damit sich nichts aufstaut.</summary>
    public async void SendPixels(IEnumerable<KeyValuePair<int, RGB>> changes, int width)
    {
        if (!IsConnected) return;
        foreach (var (i, c) in changes) pendingPixels[i] = c;
        if (pumping) return;
        pumping = true;
        try
        {
            while (pendingPixels.Count > 0)
            {
                var (i, color) = pendingPixels.First();
                pendingPixels.Remove(i);
                await Perform(Command.Pixel(i % width, i / width, color), null);
            }
        }
        catch (LinkException e) { Say($"{Tr("Live-Zeichnen")}: {e.Message}", true); pendingPixels.Clear(); }
        finally { pumping = false; }
    }

    private void OnReceived(byte[] data)
    {
        switch (Reply.Parse(data))
        {
            case Reply.Ack a: acked = true; final |= a.Final; return;
            case Reply.Info i: Log.Write($"Gerätetyp {i.Type}, {i.Size?.Label}"); DeviceType = i.Type; Detected = i.Size; SizeChanged?.Invoke(); break;
            case Reply.Firmware f: Firmware = $"{f.Mcu} / {f.Radio}"; break;
            default: return;
        }
        App.Changed();
    }
}
