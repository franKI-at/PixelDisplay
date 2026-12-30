using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32;
using PixelDisplay.Core;
using static PixelDisplay.Core.Localization;

namespace PixelDisplay;

/// <summary>Richtet die App für das eigene Benutzerkonto ein, ohne Administratorrechte: Programmordner, Startmenü und Eintrag unter „Installierte Apps“.</summary>
static class Installer
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Pixel Display");
    public static readonly string Target = Path.Combine(Folder, "Pixel Display.exe");
    private static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Pixel Display.lnk");
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PixelDisplay";
    private static string Self => Environment.ProcessPath!;
    public static bool IsInstalled => string.Equals(Self, Target, StringComparison.OrdinalIgnoreCase);
    public static string? VersionOf(string file) { try { return FileVersionInfo.GetVersionInfo(file).ProductVersion; } catch (IOException) { return null; } }

    /// <summary>Bietet beim ersten Start die Installation an. true: hier weiterlaufen.</summary>
    public static async Task<bool> Offer()
    {
        var old = VersionOf(Target);
        var text = old == null ? Tr("Die App wird für dein Benutzerkonto eingerichtet, erscheint im Startmenü und wird danach geöffnet.")
            : Tr("Installiert ist Version {0}, diese hier ist {1}. Deine Einstellungen bleiben erhalten.", old, App.Version);
        var answer = await Dialog.Choose(null, old == null ? Tr("Pixel Display installieren?") : Tr("Pixel Display aktualisieren?"), text,
            [old == null ? Tr("Installieren") : Tr("Jetzt aktualisieren"), Tr("Nur hier öffnen"), Tr("Abbrechen")]);
        if (answer == 1) return true;
        if (answer != 0) return false;
        try
        {
            SingleInstance.Signal("Quit");
            for (var i = 0; i < 60 && SingleInstance.IsRunning; i++) await Task.Delay(250);
            if (SingleInstance.IsRunning) throw new IOException(Tr("Pixel Display läuft noch. Bitte beende die App und versuche es noch einmal."));
            Directory.CreateDirectory(Folder);
            await Task.Run(() =>
            {
                using (var from = File.OpenRead(Self)) using (var to = File.Create(Target + ".neu")) from.CopyTo(to);
                Swap();
            });
            Register();
            Start();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException or System.ComponentModel.Win32Exception)
        {
            await Dialog.Ask(null, Tr("Die Installation hat nicht geklappt."), e.Message, "OK", cancel: false);
        }
        return false;
    }
    /// <summary>Tauscht die App gegen die daneben liegende „.neu“-Datei. Eine laufende EXE lässt Windows umbenennen, aber nicht löschen.</summary>
    public static void Swap()
    {
        var old = Target + ".alt";
        if (File.Exists(old)) File.Delete(old);
        var had = File.Exists(Target);
        if (had) File.Move(Target, old);
        try { File.Move(Target + ".neu", Target); }
        catch when (had) { File.Move(old, Target); throw; }
    }
    /// <summary>Startet die installierte App, sobald diese hier beendet ist.</summary>
    public static void Start() => Process.Start(new ProcessStartInfo(Target, ["--wait", $"{Environment.ProcessId}"]) { UseShellExecute = false, WorkingDirectory = Folder });

    /// <summary>Räumt nach einem Update auf und hält die Angaben in Windows aktuell.</summary>
    public static async void Refresh()
    {
        if (!OperatingSystem.IsWindows() || !IsInstalled) return;
        try { Register(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException) { }
        for (var i = 0; i < 5 && File.Exists(Target + ".alt"); i++)
        {
            try { File.Delete(Target + ".alt"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Task.Delay(3000); }
        }
    }
    private static void Register()
    {
        if (!OperatingSystem.IsWindows()) return;
        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", "Pixel Display"); k.SetValue("DisplayVersion", VersionOf(Target) ?? App.Version); k.SetValue("Publisher", "franKI-at");
            k.SetValue("DisplayIcon", Target); k.SetValue("InstallLocation", Folder); k.SetValue("UninstallString", $"\"{Target}\" --uninstall");
            k.SetValue("URLInfoAbout", "https://github.com/franKI-at/PixelDisplay");
            k.SetValue("EstimatedSize", (int)(new FileInfo(Target).Length / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        if (File.Exists(Shortcut)) return;
        var link = (IShellLinkW)new ShellLink();
        link.SetPath(Target); link.SetWorkingDirectory(Folder); link.SetIconLocation(Target, 0);
        ((IPersistFile)link).Save(Shortcut, true);
        Marshal.FinalReleaseComObject(link);
    }

    public static async Task Uninstall()
    {
        if (!OperatingSystem.IsWindows() || !IsInstalled) return;
        if (!await Dialog.Ask(null, Tr("Pixel Display entfernen?"), Tr("Deine Einstellungen und Vorschauen bleiben auf dem PC, falls du die App später wieder installierst."), Tr("Entfernen"))) return;
        SingleInstance.Signal("Quit");
        for (var i = 0; i < 40 && SingleInstance.IsRunning; i++) await Task.Delay(250);
        Autostart = false;
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        try { File.Delete(Shortcut); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        // Die laufende EXE löscht sich nicht selbst, das übernimmt kurz danach die Eingabeaufforderung.
        Process.Start(new ProcessStartInfo("cmd.exe") { Arguments = $"/c ping -n 4 127.0.0.1 >nul & del /q \"{Target}\" \"{Target}.alt\" & rmdir \"{Folder}\"", CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }

    /// <summary>Start beim Anmelden, ohne Fenster.</summary>
    public static bool Autostart
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue("Pixel Display") != null;
        }
        set
        {
            if (!OperatingSystem.IsWindows()) return;
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("Pixel Display", $"\"{Target}\" --background"); else k.DeleteValue("Pixel Display", false);
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] private class ShellLink;
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath(IntPtr file, int max, IntPtr data, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription(IntPtr name, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory(IntPtr dir, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments(IntPtr args, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int cmd);
        void SetShowCmd(int cmd);
        void GetIconLocation(IntPtr path, int max, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}

/// <summary>Sucht auf GitHub nach einer neueren Version, lädt sie, prüft sie und tauscht die App aus.</summary>
static class Updater
{
    public static Release? Release { get; private set; }
    public static bool IsChecking { get; private set; }
    public static bool IsInstalling { get; private set; }
    public static bool IsCurrent { get; private set; }
    public static string? Error { get; private set; }
    public static bool Automatic { get => Settings.Get("updateCheck", true); set { Settings.Set("updateCheck", value); if (value) CheckIfDue(); App.Changed(); } }
    /// <summary>Nur dort ersetzen, wo die App dauerhaft liegt, nicht im Ordner „Downloads“.</summary>
    public static bool CanInstall => OperatingSystem.IsWindows() && Installer.IsInstalled;
#if UPDATE_TEST
    private static readonly string Feed = Environment.GetEnvironmentVariable("UPDATE_FEED")!, Key = Environment.GetEnvironmentVariable("UPDATE_KEY")!;
#else
    private const string Feed = "https://api.github.com/repos/franKI-at/PixelDisplay/releases/latest", Key = Release.PublicKey;
#endif
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    public static void Start()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("PixelDisplay");
        Avalonia.Threading.DispatcherTimer.RunOnce(CheckIfDue, TimeSpan.FromSeconds(5));
        Avalonia.Threading.DispatcherTimer.Run(() => { CheckIfDue(); return true; }, TimeSpan.FromHours(1));
    }
    private static void CheckIfDue()
    {
        if (!Automatic || Release != null || (DateTime.UtcNow - Settings.Get("updateChecked", DateTime.MinValue)).Duration() < TimeSpan.FromDays(1)) return;
        Check(true);
    }
    /// <summary>Ohne Auftrag bleibt ein Fehler still, etwa wenn gerade kein Internet da ist.</summary>
    public static async void Check(bool quietly = false)
    {
        if (IsChecking || IsInstalling) return;
        IsChecking = true; IsCurrent = false; Error = null; App.Changed();
        try
        {
            var r = Core.Release.Parse(System.Text.Encoding.UTF8.GetString(await Load(Feed))) ?? throw new IOException(Tr("Die Antwort von GitHub enthält kein Update, das die App selbst installieren kann."));
            Settings.Set("updateChecked", DateTime.UtcNow);
            Release = Core.Release.IsNewer(r.Version, App.Version) ? r : null;
            IsCurrent = Release == null;
        }
        catch (Exception e) when (e is IOException or HttpRequestException or TaskCanceledException) { if (!quietly) Error = e.Message; }
        IsChecking = false; App.Changed();
    }
    private static async Task<byte[]> Load(string url)
    {
        using var r = await Http.GetAsync(url);
        if (!r.IsSuccessStatusCode) throw new IOException(Tr("GitHub antwortet mit Fehler {0}. Versuche es später noch einmal.", (int)r.StatusCode));
        return await r.Content.ReadAsByteArrayAsync();
    }

    public static async void Install()
    {
        if (Release is not { } r || IsInstalling) return;
        if (!CanInstall) { App.Open(r.Page); return; }
        if (Models.Draw.CanUndo && !await Dialog.Ask(App.Window, Tr("Pixel Display neu starten?"), Tr("Deine Zeichnung geht beim Neustart verloren. Sichere sie vorher als PNG, wenn du sie behalten willst."), Tr("Installieren und neu starten"))) return;
        IsInstalling = true; Error = null; App.Changed();
        try
        {
            var file = await Load(r.File);
            var signature = System.Text.Encoding.UTF8.GetString(await Load(r.Signature));
            await Task.Run(() => Replace(file, signature, r.Version));
            // Eine laufende Übertragung noch zu Ende bringen.
            for (var i = 0; i < 40 && Models.Link.Busy != null; i++) await Task.Delay(250);
            Installer.Start();
            App.Quit();
        }
        catch (Exception e) when (e is IOException or HttpRequestException or TaskCanceledException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Error = e.Message; IsInstalling = false; App.Changed();
        }
    }
    /// <summary>Prüft erst die Unterschrift, dann Name und Version. Erst dann wird getauscht.</summary>
    private static void Replace(byte[] file, string signature, string version)
    {
        var bad = new IOException(Tr("Das Update ist beschädigt oder stammt nicht vom Entwickler. Es wurde nicht installiert."));
        if (!Core.Release.IsGenuine(file, signature, Key)) throw bad;
        var next = Installer.Target + ".neu";
        File.WriteAllBytes(next, file);
        var info = FileVersionInfo.GetVersionInfo(next);
        if (info.ProductName != "Pixel Display" || info.ProductVersion != version || !Core.Release.IsNewer(version, App.Version)) { File.Delete(next); throw bad; }
        Installer.Swap();
    }
}
