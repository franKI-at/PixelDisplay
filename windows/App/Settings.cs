using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Threading;

namespace PixelDisplay;

/// <summary>Protokoll des letzten Starts, um Verbindungsprobleme nachvollziehen zu können. Es bleibt auf dem PC.</summary>
static class Log
{
    private static readonly object Gate = new();
    private static int lines;
    public static void Write(string text)
    {
        lock (Gate)
        {
            if (lines > 2000) return;
            var file = Path.Combine(Settings.Folder, "Protokoll.txt");
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                var line = $"{DateTime.Now:HH:mm:ss.fff}  {text}\n";
                if (lines++ == 0) File.WriteAllText(file, line); else File.AppendAllText(file, line);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}

/// <summary>Einstellungen als JSON-Datei im Benutzerordner. Die Namen entsprechen denen der Mac-App.</summary>
static class Settings
{
    public static readonly string Folder = Environment.GetEnvironmentVariable("PIXELDISPLAY_DATA")
        ?? (OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pixel Display") : Path.Combine(Path.GetTempPath(), "PixelDisplayPreview"));
    private static readonly string File_ = Path.Combine(Folder, "Einstellungen.json");
    private static readonly JsonObject Values = Load();
    private static bool pending;

    private static JsonObject Load()
    {
        try { return JsonNode.Parse(File.ReadAllText(File_)) as JsonObject ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }
    public static T Get<T>(string key, T fallback)
    {
        try { return Values[key] is { } v ? v.Deserialize<T>()! : fallback; }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return fallback; }
    }
    /// <summary>null entfernt den Eintrag.</summary>
    public static void Set<T>(string key, T value)
    {
        if (value is null) Values.Remove(key); else Values[key] = JsonSerializer.SerializeToNode(value);
        if (pending) return;
        pending = true;
        DispatcherTimer.RunOnce(Flush, TimeSpan.FromMilliseconds(300));
    }
    public static void Flush()
    {
        if (!pending) return;
        pending = false;
        try { WriteSafely(File_, JsonSerializer.SerializeToUtf8Bytes(Values)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    /// <summary>Erst daneben schreiben, dann tauschen: Ein Absturz hinterlässt nie eine halbe Datei.</summary>
    public static void WriteSafely(string path, byte[] data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".neu", data);
        File.Move(path + ".neu", path, true);
    }
}
