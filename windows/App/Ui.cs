using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Material.Icons;
using PixelDisplay.Core;
using static PixelDisplay.Core.Localization;

namespace PixelDisplay;

/// <summary>Bausteine der Oberfläche.</summary>
static class Ui
{
    private static readonly IBrush Fill = new SolidColorBrush(Color.FromArgb(26, 128, 128, 128)), Line = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128));
    public static readonly IBrush Warning = new SolidColorBrush(Color.FromRgb(224, 130, 20)), Good = new SolidColorBrush(Color.FromRgb(40, 170, 80));
    public static IBrush CardFill => Fill;
    public static IBrush Separator => Line;

    public static IEnumerable<Style> Styles()
    {
        // Karten zum Anklicken: ruhig, heller unter dem Mauszeiger.
        var card = new Style(x => x.OfType<Button>().Class("card")) { Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(10)), new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(10)),
            new Setter(Layoutable.HorizontalAlignmentProperty, HorizontalAlignment.Stretch), new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), new Setter(TemplatedControl.BackgroundProperty, Fill) } };
        yield return card;
    }

    public static Control Icon(string name, double size = 18, IBrush? color = null)
    {
        var i = new PathIcon { Data = Geometry.Parse(MaterialIconDataProvider.GetData(Enum.Parse<MaterialIconKind>(name))), Width = size, Height = size };
        if (color != null) i.Foreground = color;
        return i;
    }
    public static TextBlock Label(string text, double size = 14, bool bold = false, bool dim = false) =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Opacity = dim ? 0.65 : 1, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    public static StackPanel Column(double gap, params Control?[] items) => Fill_(new StackPanel { Spacing = gap }, items);
    public static StackPanel Line_(double gap, params Control?[] items) => Fill_(new StackPanel { Spacing = gap, Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }, items);
    private static StackPanel Fill_(StackPanel p, Control?[] items) { foreach (var i in items) if (i != null) p.Children.Add(i); return p; }

    /// <summary>Links dehnbar, rechts fest.</summary>
    public static Grid Sides(Control left, Control? right, double gap = 16)
    {
        var g = new Grid { ColumnDefinitions = new("*,Auto") };
        g.Children.Add(left);
        if (right != null) { Grid.SetColumn(right, 1); right.Margin = new(gap, 0, 0, 0); g.Children.Add(right); }
        return g;
    }
    public static Control Row(string title, string? note, params Control[] right) => Row(Label(title), note == null ? null : Label(note, 12, dim: true), right);
    public static Control Row(Control title, Control? note, params Control[] right) => Sides(Middle(Column(2, title, note)), right.Length == 0 ? null : Line_(8, right));

    private static Control Middle(Control c) { c.VerticalAlignment = VerticalAlignment.Center; return c; }

    /// <summary>Überschrift, darunter die Zeilen in einem Kasten.</summary>
    public static Control Section(string? title, string? footer, params Control?[] rows)
    {
        var box = new StackPanel();
        foreach (var r in rows)
            if (r != null) box.Children.Add(new Border { Child = r, Padding = new(16, 11), MinHeight = 48, BorderBrush = Line, BorderThickness = new(0, box.Children.Count == 0 ? 0 : 1, 0, 0), [!Visual.IsVisibleProperty] = r[!Visual.IsVisibleProperty] });
        return Column(8, title == null ? null : Label(title, 15, true), new Border { Background = Fill, CornerRadius = new(8), Child = box }, footer == null ? null : Label(footer, 12, dim: true));
    }
    public static Button Button(string text, Action action, bool accent = false, string? icon = null)
    {
        var b = new Button { Content = icon == null ? text : Line_(8, Icon(icon, 16), new TextBlock { Text = text }) };
        if (accent) b.Classes.Add("accent");
        b.Click += (_, _) => action();
        return b;
    }
    public static Button IconButton(string icon, string help, Action action)
    {
        var b = new Button { Content = Icon(icon), Padding = new(8) };
        ToolTip.SetTip(b, help); Avalonia.Automation.AutomationProperties.SetName(b, help);
        b.Click += (_, _) => action();
        return b;
    }
    /// <summary>Text der Bedienhilfe, wenn die Beschriftung daneben steht.</summary>
    public static T Named<T>(this T c, string name) where T : Control { Avalonia.Automation.AutomationProperties.SetName(c, name); return c; }

    /// <summary>LED-Raster als Bild: schwarze Pixel leuchten schwach, wie auf einem echten Display.</summary>
    public static WriteableBitmap Leds(PixelBuffer b, int cell, WriteableBitmap? reuse)
    {
        var size = new PixelSize(b.Width * cell, b.Height * cell);
        var o = reuse?.PixelSize == size ? reuse : new WriteableBitmap(size, new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        // Deckung je Punkt einer Zelle: abgerundetes Quadrat mit schmaler Fuge
        var mask = new byte[cell * cell];
        double gap = cell > 4 ? cell * 0.14 : 0, half = (cell - gap) / 2, radius = gap * 1.5;
        for (var y = 0; y < cell; y++) for (var x = 0; x < cell; x++)
        {
            double dx = Math.Max(0, Math.Abs(x + 0.5 - cell / 2.0) - (half - radius)), dy = Math.Max(0, Math.Abs(y + 0.5 - cell / 2.0) - (half - radius));
            mask[y * cell + x] = gap == 0 ? (byte)255 : (byte)(255 * Math.Clamp(radius - Math.Sqrt(dx * dx + dy * dy) + 0.5, 0, 1));
        }
        using var f = o.Lock();
        var row = new int[size.Width];
        for (var y = 0; y < size.Height; y++)
        {
            for (var x = 0; x < size.Width; x++)
            {
                var c = b[x / cell, y / cell];
                if (c == RGB.Black) c = new(28, 28, 28);
                var m = mask[y % cell * cell + x % cell];
                row[x] = unchecked((int)0xFF000000) | c.R * m / 255 << 16 | c.G * m / 255 << 8 | c.B * m / 255;
            }
            System.Runtime.InteropServices.Marshal.Copy(row, 0, f.Address + y * f.RowBytes, row.Length);
        }
        return o;
    }
}

/// <summary>LED-Vorschau im Seitenverhältnis des Displays, auch bewegt.</summary>
class MatrixView : Control
{
    private static readonly HashSet<MatrixView> Visible = [];
    private static DispatcherTimer? timer;
    /// <summary>Wer in Windows Animationen abschaltet, sieht ein Standbild.</summary>
    public static readonly bool ReduceMotion = OperatingSystem.IsWindows() && SystemParametersInfo(0x1042, 0, out var on, 0) && on == 0;
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);

    protected PixelBuffer Shown = new(64, 16);
    private IReadOnlyList<Frame>? frames;
    private double total;
    private Func<double, PixelBuffer>? live;
    private WriteableBitmap? bitmap;
    private bool dirty = true;
    public double Inset { get; init; } = 10;
    public double Tallest { get; init; } = 280;

    public MatrixView() => this.Named(Tr("Vorschau des Displays"));
    public void Show(PixelBuffer b) { frames = null; live = null; Put(b); }
    public void Show(IReadOnlyList<Frame> f)
    {
        if (ReferenceEquals(f, frames) || f.Count == 0) return;
        live = null; frames = f; total = f.Sum(x => x.Delay);
        Put(f[ReduceMotion ? f.Count / 2 : 0].Image);
    }
    /// <summary>Berechnet das Bild zu jedem Zeitpunkt neu (Sekunden).</summary>
    public void Show(Func<double, PixelBuffer> at) { frames = null; live = at; Put(at(Now)); }
    private static double Now => Environment.TickCount64 / 1000.0;
    private void Put(PixelBuffer b)
    {
        if (b.Width != Shown.Width || b.Height != Shown.Height) InvalidateMeasure();
        else if (b.Equals(Shown)) return;
        Shown = b; dirty = true; InvalidateVisual();
    }
    private void Advance()
    {
        if (live != null) { Put(live(Now)); return; }
        if (frames is not { Count: > 1 } f) return;
        var rest = Now % total;
        foreach (var x in f) { if (rest < x.Delay) { Put(x.Image); return; } rest -= x.Delay; }
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Visible.Add(this);
        if (timer != null || ReduceMotion) return;
        timer = new(TimeSpan.FromMilliseconds(33), DispatcherPriority.Background, (_, _) =>
        {
            if (App.Window is not { IsVisible: true } w || w.WindowState == WindowState.Minimized) return;
            // Weggescrollte Vorschauen ruhen.
            foreach (var v in Visible.ToArray())
                if (v.IsEffectivelyVisible && (v.TranslatePoint(default, w) is not { } p || p.Y < w.Bounds.Height && p.Y + v.Bounds.Height > 0)) v.Advance();
        });
        timer.Start();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Visible.Remove(this); }

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? 600 : available.Width, ratio = (double)Shown.Height / Shown.Width;
        var h = Math.Min((w - 2 * Inset) * ratio, Math.Min(Tallest, double.IsInfinity(available.Height) ? double.MaxValue : available.Height - 2 * Inset));
        return new(w, Math.Max(0, h) + 2 * Inset);
    }
    /// <summary>Wo die Punkte liegen, mittig in der schwarzen Fläche.</summary>
    protected Rect Area
    {
        get
        {
            var k = Math.Max(0.1, Math.Min((Bounds.Width - 2 * Inset) / Shown.Width, (Bounds.Height - 2 * Inset) / Shown.Height));
            var s = new Size(Shown.Width * k, Shown.Height * k);
            return new(new Point((Bounds.Width - s.Width) / 2, (Bounds.Height - s.Height) / 2), s);
        }
    }
    public override void Render(DrawingContext c)
    {
        var a = Area;
        c.DrawRectangle(Brushes.Black, null, new(Bounds.Size), 10, 10);
        var cell = Math.Clamp((int)Math.Ceiling(a.Width * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1) / Shown.Width), 2, 24);
        if (dirty || bitmap == null || bitmap.PixelSize.Width != cell * Shown.Width) { bitmap = Ui.Leds(Shown, cell, bitmap); dirty = false; }
        using (c.PushRenderOptions(new() { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality })) c.DrawImage(bitmap, a);
    }
}

/// <summary>Zeichenfläche: meldet, welche Pixel die Maus berührt.</summary>
sealed class DrawCanvas : MatrixView
{
    private bool drawing;
    public DrawCanvas() { Cursor = new(StandardCursorType.Cross); this.Named(Tr("Zeichenfläche")); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return; drawing = true; e.Pointer.Capture(this); Touch(e, true); }
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (drawing) Touch(e, false); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); drawing = false; }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); drawing = false; }
    private void Touch(PointerEventArgs e, bool began)
    {
        var (p, a) = (e.GetPosition(this), Area);
        Models.Draw.Touch((int)Math.Floor((p.X - a.X) / a.Width * Shown.Width), (int)Math.Floor((p.Y - a.Y) / a.Height * Shown.Height), began);
    }
}

/// <summary>Seite oder Leiste, die sich nach jeder Änderung selbst auffrischt.</summary>
abstract class LiveView : UserControl
{
    private readonly List<Action> live = [];
    /// <summary>Läuft sofort und nach jeder Änderung.</summary>
    protected void Live(Action a) { a(); live.Add(a); }
    public virtual void Refresh() { foreach (var a in live.ToArray()) a(); }

    protected ToggleSwitch Switch(string name, Func<bool> get, Action<bool> set, Func<bool>? enabled = null)
    {
        var t = new ToggleSwitch { OnContent = null, OffContent = null, MinWidth = 0, Margin = new(0, 0, -12, 0) }.Named(name);
        t.Click += (_, _) => { set(t.IsChecked == true); App.Changed(); };
        Live(() => { t.IsChecked = get(); t.IsEnabled = enabled?.Invoke() ?? true; });
        return t;
    }
    protected ComboBox Choice<T>(string name, IReadOnlyList<(T Value, string Text)> items, Func<T> get, Action<T> set, double width = 240)
    {
        var c = new ComboBox { ItemsSource = items.Select(i => i.Text).ToList(), MinWidth = width, MaxDropDownHeight = 420 }.Named(name);
        var busy = false;
        Live(() => { busy = true; var now = get(); c.SelectedIndex = items.ToList().FindIndex(i => Equals(i.Value, now)); busy = false; });
        c.SelectionChanged += (_, _) => { if (busy || c.SelectedIndex < 0) return; set(items[c.SelectedIndex].Value); App.Changed(); };
        return c;
    }
    protected Control Slide(string name, double from, double to, Func<double> get, Action<double> set, Func<double, string>? text = null, Func<bool>? enabled = null)
    {
        var s = new Slider { Minimum = from, Maximum = to, Width = 230 }.Named(name);
        var l = new TextBlock { Width = 48, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var busy = false;
        Live(() => { busy = true; s.Value = get(); busy = false; l.Text = text?.Invoke(get()); s.IsEnabled = enabled?.Invoke() ?? true; });
        s.ValueChanged += (_, e) => { if (busy) return; set(e.NewValue); App.Changed(); };
        return Ui.Line_(8, s, text == null ? null : l);
    }
    protected NumericUpDown Number(string name, int from, int to, Func<int> get, Action<int> set)
    {
        var n = new NumericUpDown { Minimum = from, Maximum = to, Increment = 1, FormatString = "0", Width = 130 }.Named(name);
        var busy = false;
        Live(() => { busy = true; n.Value = get(); busy = false; });
        n.ValueChanged += (_, e) => { if (busy || e.NewValue is not { } v) return; set((int)v); App.Changed(); };
        return n;
    }
    protected ColorPicker Paint(string name, Func<RGB> get, Action<RGB> set)
    {
        var p = new ColorPicker { IsAlphaEnabled = false, IsAlphaVisible = false }.Named(name);
        var busy = false;
        Live(() => { var c = get(); busy = true; p.Color = Color.FromRgb(c.R, c.G, c.B); busy = false; });
        p.ColorChanged += (_, e) => { if (busy) return; set(new(e.NewColor.R, e.NewColor.G, e.NewColor.B)); App.Changed(); };
        return p;
    }
    protected static Control Scroll(params Control?[] items) => new ScrollViewer { Content = new Border { Padding = new(24, 8, 24, 24), Child = Ui.Column(18, items) } };
    protected static Control WithBar(Control page, Control bar)
    {
        var d = new DockPanel();
        var b = new Border { Child = bar, Padding = new(24, 12), BorderBrush = Ui.Separator, BorderThickness = new(0, 1, 0, 0) };
        DockPanel.SetDock(b, Dock.Bottom);
        d.Children.Add(b); d.Children.Add(page);
        return d;
    }
    protected Control SlotPicker() => Ui.Line_(10, Ui.Label(Tr("Speichern auf")),
        Choice(Tr("Speichern auf"), [(0, Tr("Nur anzeigen")), .. Enumerable.Range(1, 10).Select(n => (n, Tr("Platz {0}", n)))], () => Slot, v => Settings.Set("saveSlot", v), 150));
    protected static int Slot => Math.Clamp(Settings.Get("saveSlot", 0), 0, 10);

    /// <summary>Senden, wahlweise dauerhaft auf einen Speicherplatz.</summary>
    protected Control SendBar(Func<bool> can, Action<int> send)
    {
        var button = Ui.Button(Tr("Senden"), () => send(Slot), true, "Send");
        button.HotKey = new(Key.Enter, KeyModifiers.Control);
        ToolTip.SetTip(button, "Strg + Enter");
        var hint = Ui.Label(Tr("Kein Display verbunden"), dim: true);
        Live(() => { hint.IsVisible = !Models.Link.IsConnected; button.IsEnabled = Models.Link.IsConnected && Models.Link.Busy == null && can(); });
        return Ui.Sides(SlotPicker(), Ui.Line_(14, hint, button));
    }
    /// <summary>Knopf zum Installieren, solange die App an ihrem Platz liegt, sonst zur Seite mit dem Download.</summary>
    protected Control InstallButton()
    {
        var b = Ui.Button("", Updater.Install, true);
        Live(() => { b.IsEnabled = !Updater.IsInstalling; b.Content = Updater.IsInstalling ? Tr("Update wird installiert …") : Updater.CanInstall ? Tr("Installieren und neu starten") : Tr("Download öffnen …"); });
        return b;
    }
    protected Control Hint()
    {
        var h = new Border { Background = Ui.CardFill, CornerRadius = new(8), Padding = new(14, 10), Child = Ui.Label(Tr("Verbinde zuerst oben rechts ein Display.")) };
        Live(() => h.IsVisible = !Models.Link.IsConnected);
        return h;
    }
}

/// <summary>Rückfragen und kleine Fenster.</summary>
static class Dialog
{
    public static async Task<bool> Ask(Window? owner, string title, string text, string ok, bool cancel = true) => await Choose(owner, title, text, cancel ? [ok, Tr("Abbrechen")] : [ok]) == 0;
    /// <summary>Liefert die Nummer des Knopfs, -1 beim Schließen. Der erste ist hervorgehoben, der letzte liegt auf Esc.</summary>
    public static async Task<int> Choose(Window? owner, string title, string text, string[] buttons)
    {
        var answer = -1;
        Window? w = null;
        var row = Ui.Line_(8);
        row.HorizontalAlignment = HorizontalAlignment.Right;
        foreach (var (i, b) in buttons.Index())
        {
            var button = Ui.Button(b, () => { answer = i; w!.Close(); }, i == 0);
            button.IsDefault = i == 0; button.IsCancel = i == buttons.Length - 1;
            row.Children.Add(button);
        }
        w = Make(title, Ui.Column(16, Ui.Label(title, 17, true), Ui.Label(text), row), 460);
        await Run(w, owner);
        return answer;
    }
    public static Window Make(string title, Control content, double width) => new()
    {
        Title = title, Width = width, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = new Border { Padding = new(24), Child = content },
    };
    /// <summary>Zeigt ein Fenster und wartet, bis es geschlossen ist.</summary>
    public static async Task Run(Window w, Window? owner)
    {
        if (owner is { IsVisible: true }) { await w.ShowDialog(owner); return; }
        var closed = new TaskCompletionSource();
        w.Closed += (_, _) => closed.SetResult();
        w.WindowStartupLocation = WindowStartupLocation.CenterScreen; w.ShowInTaskbar = true;
        w.Show(); w.Activate();
        await closed.Task;
    }
}
