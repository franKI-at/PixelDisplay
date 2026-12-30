using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PixelDisplay.Core;
using static PixelDisplay.Core.Localization;

namespace PixelDisplay;

sealed class MainWindow : Window
{
    public static readonly (string Title, string Icon, Func<LiveView> Make)[] Pages =
    [
        ("Text", "FormatFont", () => new TextPage()), ("Bild & GIF", "ImageOutline", () => new MediaPage()), ("Zeichnen", "Brush", () => new DrawPage()),
        ("Presets", "Creation", () => new PresetsPage()), ("Claude-Limits", "Gauge", () => new ClaudePage()), ("Uhr & Extras", "ClockOutline", () => new ToolsPage()),
        ("Speicherplätze", "LayersOutline", () => new SlotsPage()), ("Einstellungen", "CogOutline", () => new SettingsPage()),
    ];
    private readonly ListBox list = new() { Background = Brushes.Transparent, Margin = new(8, 12) };
    private readonly ContentControl host = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly TextBlock title = Ui.Label("", 24, true);
    private Frame_? frame;
    private LiveView? page;

    public MainWindow()
    {
        Title = "Pixel Display"; Width = 1060; Height = 760; MinWidth = 900; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        list.SelectionChanged += (_, _) => { if (list.SelectedIndex >= 0) Open(list.SelectedIndex); };
        KeyDown += (_, e) => { if (e.Key == Key.Z && e.KeyModifiers == KeyModifiers.Control && page is DrawPage && e.Source is not TextBox) { Models.Draw.Undo(); e.Handled = true; } };
        // Damit Datumsangaben auch um Mitternacht stimmen.
        DispatcherTimer.Run(() => { if (IsVisible) Refresh(); return true; }, TimeSpan.FromMinutes(1));
        Build();
    }
    /// <summary>Baut alles neu auf, etwa nach einem Sprachwechsel.</summary>
    public void Build()
    {
        host.Content = null; page = null;
        list.ItemsSource = Pages.Select(p => (object)Ui.Line_(12, Ui.Icon(p.Icon, 18), new TextBlock { Text = Tr(p.Title) })).ToList();
        (host.Parent as Panel)?.Children.Remove(host); (title.Parent as Panel)?.Children.Remove(title); (list.Parent as Panel)?.Children.Remove(list);
        frame = new Frame_(list, title, host);
        Content = frame;
        list.SelectedIndex = Math.Max(0, Array.FindIndex(Pages, p => p.Title == Settings.Get("page", "Text")));
    }
    private void Open(int i)
    {
        Settings.Set("page", Pages[i].Title);
        title.Text = Tr(Pages[i].Title);
        host.Content = page = Pages[i].Make();
    }
    public void Go(string name) => list.SelectedIndex = Array.FindIndex(Pages, p => p.Title == name);
    public void Refresh() { frame?.Refresh(); page?.Refresh(); }

    /// <summary>Alles rund um die Seite: Auswahl, Verbindung, Update-Hinweis, Statuszeile.</summary>
    private sealed class Frame_ : LiveView
    {
        private readonly DevicesView devices = new();
        private readonly Flyout flyout;
        public Frame_(Control list, Control title, Control host)
        {
            flyout = new Flyout { Content = devices, Placement = PlacementMode.BottomEdgeAlignedRight };
            flyout.Opened += (_, _) => { Models.Link.Scan(); devices.Refresh(); };
            flyout.Closed += (_, _) => Models.Link.StopScan();
            var dot = new Border { Width = 9, Height = 9, CornerRadius = new(5) };
            var text = new TextBlock();
            var connect = new Button { Content = Ui.Line_(8, dot, text), Flyout = flyout };
            Live(() =>
            {
                var l = Models.Link;
                dot.Background = l.IsConnected ? Ui.Good : Brushes.Gray;
                text.Text = l.State switch { LinkState.Connected => $"{l.Detail} · {l.Size.Label}", LinkState.Connecting => Tr("Verbinde mit {0} …", l.Detail), _ => Tr("Display verbinden") };
            });
            var right = new DockPanel();
            void Dock_(Control c, Dock d) { DockPanel.SetDock(c, d); right.Children.Add(c); }
            Dock_(Banner(), Dock.Top);
            Dock_(new Border { Padding = new(24, 16, 24, 10), Child = Ui.Sides(title, connect) }, Dock.Top);
            Dock_(Status(), Dock.Bottom);
            right.Children.Add(host);
            var side = new Border { Child = new Panel { Children = { list } }, BorderBrush = Ui.Separator, BorderThickness = new(0, 0, 1, 0), Width = 214 };
            var all = new DockPanel();
            DockPanel.SetDock(side, Dock.Left);
            all.Children.Add(side); all.Children.Add(right);
            Content = all;
        }
        public override void Refresh() { base.Refresh(); if (flyout.IsOpen) devices.Refresh(); }

        private Control Status()
        {
            var bar = new ProgressBar { Width = 160 };
            var ok = Ui.Icon("CheckCircle", 16, Ui.Good); var bad = Ui.Icon("Alert", 16, Ui.Warning);
            var text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            var icons = Ui.Line_(0, bar, ok, bad);
            var grid = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 10 };
            Grid.SetColumn(text, 1); grid.Children.Add(icons); grid.Children.Add(text);
            var box = new Border { Child = grid, Padding = new(24, 0), Height = 36, Background = Ui.CardFill };
            Live(() =>
            {
                var l = Models.Link;
                box.IsVisible = l.Busy != null || l.Message != null;
                bar.IsVisible = l.Busy != null; bar.IsIndeterminate = l.Progress <= 0; bar.Value = l.Progress * 100;
                ok.IsVisible = l.Busy == null && l.Message is { IsError: false }; bad.IsVisible = l.Busy == null && l.Message is { IsError: true };
                text.Text = l.Busy ?? l.Message?.Text;
                ToolTip.SetTip(text, text.Text);
            });
            return box;
        }
        private Control Banner()
        {
            var name = Ui.Label("", bold: true); var error = Ui.Label(""); error.Foreground = Ui.Warning;
            var news = Ui.Button(Tr("Was ist neu?"), () => App.Open(Updater.Release!.Page));
            var box = new Border { Padding = new(24, 8), Background = Ui.CardFill, Child = Ui.Sides(Ui.Line_(12, Ui.Icon("DownloadCircle", 18, Brushes.DodgerBlue), name, error, news), InstallButton()) };
            Live(() =>
            {
                box.IsVisible = Updater.Release != null;
                name.Text = Updater.Release is { } r ? Tr("Version {0} ist da", r.Version) : "";
                error.Text = Updater.Error; error.IsVisible = Updater.Error != null; news.IsVisible = Updater.Error == null;
            });
            return box;
        }
    }
}

sealed class DevicesView : LiveView
{
    private bool showAll;
    private string key = "";
    public DevicesView() { Width = 340; Refresh(); }
    public override void Refresh()
    {
        var l = Models.Link;
        var devices = l.Found.Where(f => showAll || f.Name.Contains("LED", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        // Nur bei Änderungen neu aufbauen, sonst verfehlt ein Klick sein Ziel.
        var now = $"{l.State} {l.Detail} {l.Size} {showAll} {string.Join('|', devices)}";
        if (now == key) return;
        key = now;
        Content = l.State switch
        {
            LinkState.Off => Ui.Label(Tr(l.Detail)),
            LinkState.Connected => Ui.Column(10, Ui.Label(l.Detail, 16, true), Ui.Label(l.Size.Label, dim: true), Ui.Button(Tr("Trennen"), l.Disconnect)),
            LinkState.Connecting => Ui.Column(10, Ui.Label(Tr("Verbinde mit {0} …", l.Detail)), new ProgressBar { IsIndeterminate = true }, Ui.Button(Tr("Abbrechen"), l.Disconnect)),
            _ => Nearby(devices),
        };
    }
    private Control Nearby(List<DisplayLink.Device> devices)
    {
        var all = new CheckBox { Content = Tr("Alle Bluetooth-Geräte zeigen"), IsChecked = showAll };
        all.IsCheckedChanged += (_, _) => { showAll = all.IsChecked == true; Refresh(); };
        Control found = devices.Count == 0
            ? Ui.Label(Tr("Noch nichts gefunden. Das Display lässt nur eine Verbindung zu. Schließe deshalb die App auf dem iPhone."), dim: true)
            : new ScrollViewer { MaxHeight = 240, Content = Ui.Column(4, [.. devices.Select(d =>
              {
                  var b = new Button { Classes = { "card" }, Content = Ui.Sides(new TextBlock { Text = d.Name, TextTrimming = TextTrimming.CharacterEllipsis }, Ui.Label($"{d.Rssi} dBm", dim: true)) }.Named(d.Name);
                  b.Click += (_, _) => Models.Link.Connect(d.Id);
                  return (Control)b;
              })]) };
        return Ui.Column(12, Ui.Label(Tr("Displays in der Nähe"), 16, true), new ProgressBar { IsIndeterminate = true }, found, all);
    }
}
