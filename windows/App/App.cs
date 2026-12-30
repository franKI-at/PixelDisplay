using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using PixelDisplay.Core;
using SkiaSharp;
using static PixelDisplay.Core.Localization;

namespace PixelDisplay;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        App.Arguments = args;
        // Nach einem Update oder einer Installation erst starten, wenn die alte App das Display freigegeben hat.
        var wait = Array.IndexOf(args, "--wait");
        if (wait >= 0 && wait + 1 < args.Length && int.TryParse(args[wait + 1], out var pid))
            try { System.Diagnostics.Process.GetProcessById(pid).WaitForExit(30_000); } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject);
        return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }
    /// <summary>Hält den Grund eines Absturzes fest, damit er sich melden lässt. Die Datei bleibt auf dem PC.</summary>
    public static void Crash(object what)
    {
        try { Directory.CreateDirectory(Settings.Folder); File.WriteAllText(Path.Combine(Settings.Folder, "Fehler.txt"), $"{DateTime.Now:u} Pixel Display {App.Version} {Environment.OSVersion}\n{what}"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Das Programm selbst: Fenster, Symbol im Infobereich und die Meldung von Änderungen an alle Seiten.</summary>
sealed class App : Application
{
    public static string[] Arguments = [];
    public static readonly string Version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
    public static bool Demo => !OperatingSystem.IsWindows() || Arguments.Contains("--demo");
    public static MainWindow? Window { get; private set; }
    public static new App Current => (App)Application.Current!;
    private static IClassicDesktopStyleApplicationLifetime Lifetime => Current.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime ?? throw new InvalidOperationException();
    private TrayIcon? tray;
    private string trayKey = "";
    private static bool scheduled, quitting;

    public override void Initialize()
    {
        Name = "Pixel Display";
        // Das reine Schwarz der Vorlage wirkt unter Windows fremd.
        Styles.Add(new FluentTheme { Palettes = { [ThemeVariant.Dark] = new ColorPaletteResources { RegionColor = Avalonia.Media.Color.FromRgb(32, 32, 32) }, [ThemeVariant.Light] = new ColorPaletteResources { RegionColor = Avalonia.Media.Color.FromRgb(249, 249, 249) } } });
        Styles.Add(new StyleInclude(new Uri("avares://PixelDisplay/")) { Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml") });
        foreach (var s in Ui.Styles()) Styles.Add(s);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        // Erst wenn das Programm wirklich läuft, sonst bliebe ein sofortiges Beenden wirkungslos.
        Dispatcher.UIThread.Post(Begin);
    }
    private async void Begin()
    {
        Log.Write($"Pixel Display {Version}, {Environment.OSVersion}");
        Dispatcher.UIThread.UnhandledException += (_, e) => { Program.Crash(e.Exception); };
        Language.Apply();
        if (Arguments.Contains("--uninstall")) { await Installer.Uninstall(); Lifetime.Shutdown(); return; }
        if (!Demo && !Installer.IsInstalled && !await Installer.Offer()) { Lifetime.Shutdown(); return; }
        if (!SingleInstance.Claim(Show, Quit)) { Lifetime.Shutdown(); return; }
        Installer.Refresh();

#if WINDOWS
        Models.Start(Demo ? new DemoTransport() : new WindowsTransport());
#else
        var demo = new DemoTransport();
        Models.Start(demo);
        if (Environment.GetEnvironmentVariable("PIXELDISPLAY_CHECK") is { } folder) Dispatcher.UIThread.Post(() => _ = SelfCheck.Run(demo, folder));
#endif
        tray = new TrayIcon { ToolTipText = "Pixel Display", Icon = MakeIcon(false), IsVisible = true };
        tray.Clicked += (_, _) => Show();
        Lifetime.ShutdownRequested += (_, _) => { quitting = true; Settings.Flush(); };
        Changed();
        Updater.Start();
        if (!Arguments.Contains("--background")) Show();
    }

    /// <summary>Meldet eine Änderung. Mehrere in kurzer Folge führen nur zu einer Aktualisierung.</summary>
    public static void Changed()
    {
        if (scheduled) return;
        scheduled = true;
        Dispatcher.UIThread.Post(() => { scheduled = false; Window?.Refresh(); Current.UpdateTray(); }, DispatcherPriority.Render);
    }
    /// <summary>Baut die Oberfläche nach einem Sprachwechsel neu auf.</summary>
    public static void Rebuild() { Window?.Build(); Current.trayKey = ""; Changed(); }

    public static void Show()
    {
        if (Window == null)
        {
            Window = new MainWindow { Icon = MakeIcon(false) };
            Window.Closing += (_, e) =>
            {
                if (quitting || e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown) return;
                e.Cancel = true; // Die App läuft im Infobereich weiter.
                Hide();
            };
        }
        Window.Show();
        if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
        Window.Activate();
        Window.Refresh();
    }
    private static async void Hide()
    {
        if (!Settings.Get("trayHintShown", false))
        {
            Settings.Set("trayHintShown", true);
            await Dialog.Ask(Window, Tr("Pixel Display läuft weiter"), Tr("Du findest es rechts unten neben der Uhr, eventuell hinter dem kleinen Pfeil. Mit der rechten Maustaste kannst du es dort beenden."), Tr("Verstanden"), cancel: false);
        }
        Models.Link.StopScan();
        Window?.Hide();
    }
    public static void Quit()
    {
        quitting = true;
        Models.Link?.Close();
        Settings.Flush();
        if (Current.tray != null) Current.tray.IsVisible = false; // sonst bleibt ein totes Symbol zurück
        Lifetime.Shutdown();
    }
    public static void Open(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Models.Link.Say(e.Message, true); }
    }

    // Infobereich

    /// <summary>Ein blauer Punkt am Symbol weist auf ein Update hin, auch wenn das Fenster geschlossen ist.</summary>
    private static WindowIcon MakeIcon(bool dot)
    {
        using var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Icon")!;
        using var bitmap = SKBitmap.Decode(source);
        if (dot)
        {
            using var c = new SKCanvas(bitmap);
            using var p = new SKPaint { IsAntialias = true, Color = SKColors.White };
            float w = bitmap.Width, r = w * 0.24f;
            c.DrawCircle(w - r, w - r, r, p);
            p.Color = new SKColor(0, 120, 255);
            c.DrawCircle(w - r, w - r, r * 0.8f, p);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return new WindowIcon(new Bitmap(data.AsStream()));
    }
    private void UpdateTray()
    {
        if (tray == null) return;
        var (link, claude) = (Models.Link, Models.Claude);
        static string P(double? v) => v is { } x ? $"{(int)x.Rounded()} %" : "–";
        var status = link.State switch { LinkState.Connected => Tr("Verbunden: {0}", link.Detail), LinkState.Connecting => Tr("Verbinde mit {0} …", link.Detail), _ => Tr("Kein Display verbunden") };
        var limits = claude.Usage is { } u ? Tr("Claude: 5 Std. {0} · Woche {1}", P(u.Session), P(u.Week)) : null;
        var version = Updater.Release?.Version;
        var key = string.Join('\n', status, limits, version, Updater.IsInstalling, claude.Active, link.IsConnected);
        if (key == trayKey) return; // Ein offenes Menü nicht ohne Grund neu aufbauen
        trayKey = key;

        var menu = new NativeMenu();
        void Add(string text, Action? action, bool enabled = true, bool? check = null)
        {
            var i = new NativeMenuItem(text) { IsEnabled = enabled && action != null };
            if (check is { } on) { i.ToggleType = MenuItemToggleType.CheckBox; i.IsChecked = on; }
            i.Click += (_, _) => action?.Invoke();
            menu.Items.Add(i);
        }
        void Line() => menu.Items.Add(new NativeMenuItemSeparator());
        Add(status, null);
        if (limits != null) Add(limits, null);
        if (version != null) { Line(); Add(Tr("Version {0} installieren …", version), () => { Show(); Updater.Install(); }, !Updater.IsInstalling); }
        Line();
        Add(Tr("Pixel Display öffnen"), Show);
        foreach (var p in MainWindow.Pages) Add(Tr(p.Title), () => { Show(); Window!.Go(p.Title); });
        Line();
        Add(Tr("Claude-Limits auf dem Display"), () =>
        {
            if (claude.Active) claude.TurnOff();
            else if (claude.OverwritesUnknown) { Show(); Window!.Go("Claude-Limits"); } // dort kommt die Rückfrage
            else claude.TurnOn();
        }, claude.Active || link.IsConnected, claude.Active);
        Line();
        Add(Tr("Pixel Display beenden"), Quit);
        tray.Menu = menu;
        tray.ToolTipText = "Pixel Display" + (version != null ? " – " + Tr("Version {0} ist da", version) : "");
        tray.Icon = MakeIcon(version != null);
    }
}

/// <summary>Das Display lässt nur eine Verbindung zu, darum läuft die App nur einmal.</summary>
static class SingleInstance
{
    private static Mutex? mutex;
    private const string Name = @"Local\PixelDisplay.";
    public static bool Claim(Action show, Action quit)
    {
        if (!OperatingSystem.IsWindows() || App.Demo) return true;
        mutex = new Mutex(true, Name + "Running", out var first);
        if (!first) { Signal("Show"); return false; }
        Listen("Show", show); Listen("Quit", quit);
        return true;
    }
    private static void Listen(string name, Action action)
    {
        var e = new EventWaitHandle(false, EventResetMode.AutoReset, Name + name);
        new Thread(() => { while (e.WaitOne()) Dispatcher.UIThread.Post(action); }) { IsBackground = true }.Start();
    }
    public static void Signal(string name)
    {
        if (OperatingSystem.IsWindows() && EventWaitHandle.TryOpenExisting(Name + name, out var e)) using (e) e.Set();
    }
    public static bool IsRunning { get { if (!Mutex.TryOpenExisting(Name + "Running", out var m)) return false; m.Dispose(); return true; } }
}
