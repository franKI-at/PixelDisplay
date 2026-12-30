using System.Text;
using System.Text.RegularExpressions;

namespace PixelDisplay.Core;

/// <summary>Übersetzungen. Schlüssel ist immer der deutsche Text aus dem Code, fehlt einer, erscheint er auf Deutsch.</summary>
public static partial class Localization
{
    public static Dictionary<string, string> Interface = [];
    /// <summary>Texte der Presets. „|“ trennt die Zeilen auf dem Display.</summary>
    public static Dictionary<string, string> Display = [];

    [GeneratedRegex("""/\*.*?\*/|"((?:[^"\\]|\\.)*)"\s*=\s*"((?:[^"\\]|\\.)*)"\s*;""", RegexOptions.Singleline)]
    private static partial Regex Entry();
    /// <summary>Liest eine .strings-Datei, dieselben Dateien wie die Mac-App.</summary>
    public static Dictionary<string, string> Parse(string text)
    {
        static string Plain(string s) => Regex.Replace(s, @"\\(.)", m => m.Groups[1].Value == "n" ? "\n" : m.Groups[1].Value);
        var d = new Dictionary<string, string>();
        foreach (Match m in Entry().Matches(text)) if (m.Groups[1].Success) d[Plain(m.Groups[1].Value)] = Plain(m.Groups[2].Value);
        return d;
    }
    /// <summary>Erste gewünschte Sprache, die es gibt, sonst Englisch. „de-AT“ passt auch auf „de“.</summary>
    public static string Match(IEnumerable<string> wanted, IReadOnlyCollection<string> available)
    {
        foreach (var w in wanted)
        {
            var hit = available.FirstOrDefault(a => a.Equals(w, StringComparison.OrdinalIgnoreCase))
                ?? available.FirstOrDefault(a => a.Equals(w.Split('-', '_')[0], StringComparison.OrdinalIgnoreCase));
            if (hit != null) return hit;
        }
        return "en";
    }
    /// <summary>Übersetzt einen Text der Oberfläche. {0}, {1} … stehen für die Werte.</summary>
    public static string Tr(string key, params object[] values)
    {
        var s = Interface.GetValueOrDefault(key, key);
        for (var i = 0; i < values.Length; i++) s = s.Replace($"{{{i}}}", values[i].ToString());
        return s;
    }
    /// <summary>Text eines Motivs in der Sprache des Displays, je Zeile ein Eintrag.</summary>
    internal static string[] Say(string key, params (string, int)[] values)
    {
        var s = Display.GetValueOrDefault(key, key);
        foreach (var (k, v) in values) s = s.Replace($"{{{k}}}", v.ToString());
        return s.Split('|');
    }
}
