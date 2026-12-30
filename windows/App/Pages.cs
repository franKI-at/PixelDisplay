using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using PixelDisplay.Core;
using SkiaSharp;
using static PixelDisplay.Core.Localization;

namespace PixelDisplay;

sealed class TextPage : LiveView
{
    private static readonly string[] Families = [.. SKFontManager.Default.FontFamilies.Where(f => !f.StartsWith('.') && !f.StartsWith('@')).Distinct().Order(StringComparer.CurrentCultureIgnoreCase)];
    private static string Text { get => Settings.Get("text", Tr("Hallo Welt!")); set => Settings.Set("text", value); }
    private static string Font { get => Settings.Get("fontFamily", PixelFont.Large); set => Settings.Set("fontFamily", value); }
    private static bool Bold { get => Settings.Get("bold", false); set => Settings.Set("bold", value); }
    private static double Zoom { get => Settings.Get("scale", 1.0); set => Settings.Set("scale", value); }
    private static int YOffset { get => Settings.Get("yOffset", 0); set => Settings.Set("yOffset", value); }
    private static double Threshold { get => Settings.Get("threshold", 110.0); set => Settings.Set("threshold", value); }
    private static int Speed { get => Settings.Get("speed", 80); set => Settings.Set("speed", value); }
    private static int Rainbow { get => Settings.Get("rainbow", 0); set => Settings.Set("rainbow", value); }
    private static bool AsGraphic { get => Settings.Get("asGraphic", false); set => Settings.Set("asGraphic", value); }
    private static bool UseBackground { get => Settings.Get("useBg", false); set => Settings.Set("useBg", value); }
    private static bool IsSquare => Models.Link.Size == new DisplaySize(32, 32);
    private static int Animation
    {
        get => Settings.Get("animation", 1) is var a && (AsGraphic && a > 2 || a is 3 or 4 && !IsSquare) ? 1 : a;
        set => Settings.Set("animation", value);
    }
    private static RGB Color(string key, int fallback) { var v = Settings.Get(key, fallback); return new((byte)(v >> 16), (byte)(v >> 8), (byte)v); }
    private static void Store(string key, RGB c) => Settings.Set(key, c.R << 16 | c.G << 8 | c.B);
    private static RGB Ink => Color("colorHex", 0xFF5A1F);
    private static RGB? Background_ => UseBackground ? Color("bgHex", 0) : null;

    private object? key;
    private RenderedText? cached;
    private RenderedText Rendered
    {
        get
        {
            var now = (Text, Font, Bold, Zoom, YOffset, (Threshold, Ink, Background_, Models.Link.Size.CharHeight));
            if (cached != null && now.Equals(key)) return cached;
            key = now;
            return cached = new(Text, new(Font, Bold, Zoom, YOffset, Threshold), Models.Link.Size.CharHeight, Ink, Background_);
        }
    }

    public TextPage()
    {
        var preview = new MatrixView();
        Live(() =>
        {
            var (r, size, bg, a, speed) = (Rendered, Models.Link.Size, Background_ ?? RGB.Black, Animation, Speed);
            if (a is >= 1 and <= 6 && !MatrixView.ReduceMotion) preview.Show(t => Picture(t, r.Strip, size, bg, a, speed)); else preview.Show(TextGraphic.Still(r.Strip, size, bg));
        });
        var input = new TextBox { FontSize = 18, PlaceholderText = Tr("Text eingeben") }.Named(Tr("Text eingeben"));
        Live(() => { if (input.Text != Text) input.Text = Text; });
        input.TextChanged += (_, _) => { if ((input.Text ?? "") == Text) return; Text = input.Text ?? ""; App.Changed(); };

        var tooLong = Ui.Label(Tr("Der Text ist zu lang für das Display. Bitte kürzen.")); tooLong.Foreground = Ui.Warning;
        var tooWide = Ui.Label(Tr("Der Text ist breiter als das Display. Wähle eine Laufschrift, damit er ganz zu sehen ist."), dim: true);
        Live(() => { tooLong.IsVisible = Rendered.IsTooLong && !AsGraphic; tooWide.IsVisible = !tooLong.IsVisible && Animation == 0 && Rendered.Strip.Width > Models.Link.Size.Width; });

        var font = Choice(Tr("Schriftart"), [(PixelFont.Large, Tr(PixelFont.Large)), (PixelFont.Small, Tr(PixelFont.Small)), .. Families.Select(f => (f, f))], () => Font, v => Font = v);
        // Eigenschaften, die eine Pixelschrift nicht hat
        Control Smooth(Control c) { Live(() => c.IsVisible = !PixelFont.IsPixel(Font)); return c; }
        var offset = Ui.Label("");
        Live(() => offset.Text = Tr("Höhe verschieben: {0}", YOffset));
        var motion = new ContentControl();
        (bool, bool)? shown = null;
        Live(() =>
        {
            if (shown == (AsGraphic, IsSquare)) return;
            shown = (AsGraphic, IsSquare);
            var items = new List<(int, string)> { (0, Tr("Keine")), (1, Tr("Laufschrift nach links")), (2, Tr("Laufschrift nach rechts")) };
            if (!AsGraphic && IsSquare) items.AddRange([(3, Tr("Nach oben")), (4, Tr("Nach unten"))]);
            if (!AsGraphic) items.AddRange([(5, Tr("Blinken")), (6, Tr("Pulsieren")), (7, Tr("Schneeflocken")), (8, Tr("Laser"))]);
            motion.Content = Choice(Tr("Animation"), items, () => Animation, v => Animation = v);
        });
        var back = Ui.Row(Tr("Hintergrund"), null, Paint(Tr("Hintergrund"), () => Color("bgHex", 0), c => Store("bgHex", c)));
        Live(() => back.IsVisible = UseBackground);
        var rainbow = Ui.Row(Tr("Regenbogen-Effekt"), null, Choice(Tr("Regenbogen-Effekt"), [(0, Tr("Aus")), .. Enumerable.Range(1, 9).Select(n => (n, Tr("Effekt {0}", n)))], () => Rainbow, v => Rainbow = v));
        Live(() => rainbow.IsVisible = !AsGraphic);

        Content = WithBar(Scroll(preview, input, tooLong, tooWide,
            Ui.Section(Tr("Schrift"), null,
                Ui.Row(Tr("Schriftart"), null, font),
                Smooth(Ui.Row(Tr("Fett"), null, Switch(Tr("Fett"), () => Bold, v => Bold = v))),
                Smooth(Ui.Row(Tr("Größe"), null, Slide(Tr("Größe"), 0.5, 1.6, () => Zoom, v => Zoom = v, v => $"{(int)(v * 100)} %"))),
                Ui.Row(offset, null, Number(Tr("Höhe verschieben: {0}", ""), -10, 10, () => YOffset, v => YOffset = v)),
                Smooth(Ui.Row(Tr("Strichstärke"), null, Slide(Tr("Strichstärke"), 30, 225, () => 255 - Threshold, v => Threshold = 255 - v)))),
            Ui.Section(Tr("Darstellung"), null,
                Ui.Row(Tr("Textfarbe"), null, Paint(Tr("Textfarbe"), () => Ink, c => Store("colorHex", c))),
                Ui.Row(Tr("Hintergrundfarbe"), null, Switch(Tr("Hintergrundfarbe"), () => UseBackground, v => UseBackground = v)),
                back,
                Ui.Row(Tr("Animation"), null, motion),
                Ui.Row(Tr("Tempo"), null, Slide(Tr("Tempo"), 0, 100, () => Speed, v => Speed = (int)v, v => $"{(int)v}", () => Animation != 0)),
                rainbow,
                Ui.Row(Tr("Als Grafik senden"), Tr("Falls dein Display Text oder Emoji falsch anzeigt. Überträgt langsamer."), Switch(Tr("Als Grafik senden"), () => AsGraphic, v => AsGraphic = v)))),
            SendBar(() => Text.Length > 0 && (AsGraphic || !Rendered.IsTooLong), Send));
    }

    private void Send(int slot)
    {
        var (r, bg, size, a) = (Rendered, Background_ ?? RGB.Black, Models.Link.Size, Animation);
        var letters = new StringInfo(Text);
        var title = Tr("Text „{0}“", letters.LengthInTextElements > 40 ? letters.SubstringByTextElements(0, 40) + "…" : Text);
        // Zugleich die Vorschau für den Speicherplatz. Sondereffekte des Displays zeigt sie als stehenden Text.
        Frame[] frames = a is 1 or 2 ? TextGraphic.Scroll(r.Strip, size, bg, Speed, a == 2) : [new(TextGraphic.Still(r.Strip, size, bg), 1)];
        var command = !AsGraphic ? Command.Text(r, a, Speed, Rainbow, Ink, Background_, slot)
            : frames.Length > 1 ? Command.Gif(Gif.Encode(frames), slot) : Command.Png(frames[0].Image.Png, slot);
        Models.Link.Send(title, command, slot, frames);
    }

    /// <summary>Näherung der Display-Animation. Regenbogen, Schnee und Laser erzeugt erst das Display selbst.</summary>
    private static PixelBuffer Picture(double t, PixelBuffer strip, DisplaySize size, RGB background, int animation, double speed)
    {
        PixelBuffer Still(int? offset = null) => TextGraphic.Still(strip, size, background, offset);
        var rate = 7 + 26 * speed / 100;
        var d = (int)(t * rate % (size.Width + strip.Width));
        switch (animation)
        {
            case 1: return Still(size.Width - d);
            case 2: return Still(d - strip.Width);
            case 3 or 4:
                var still = Still(); var shift = (int)(t * rate % (size.Height * 2)) - size.Height;
                var o = new PixelBuffer(size.Width, size.Height, background);
                for (var y = 0; y < size.Height; y++)
                {
                    var from = animation == 3 ? y + shift : y - shift;
                    if (from >= 0 && from < size.Height) for (var x = 0; x < size.Width; x++) o[x, y] = still[x, from];
                }
                return o;
            case 5: return (int)(t * (1 + speed / 25)) % 2 == 0 ? Still() : new(size.Width, size.Height, background);
            default:
                var b = Still(); var f = 0.5 + 0.5 * Math.Sin(t * (1 + speed / 25));
                for (var i = 0; i < b.Pixels.Length; i++) b.Pixels[i] = b.Pixels[i].Scaled(f);
                return b;
        }
    }
}

sealed class MediaPage : LiveView
{
    public MediaPage()
    {
        var m = Models.Media;
        var empty = Ui.Column(12, Ui.Icon("ImagePlus", 48), Ui.Label(Tr("Bild oder GIF hierher ziehen"), 20, true), Ui.Label(Tr("PNG, JPEG, WebP oder animiertes GIF"), dim: true), Ui.Button(Tr("Datei wählen …"), Pick));
        empty.Margin = new(0, 90, 0, 0);
        foreach (var c in empty.Children) c.HorizontalAlignment = HorizontalAlignment.Center;
        var preview = new MatrixView();
        var name = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var full = Ui.Column(18, preview,
            Ui.Sides(name, Ui.Line_(8, Ui.Button(Tr("Andere Datei …"), Pick), Ui.Button(Tr("Im Editor bearbeiten"), () => { Models.Draw.Replace(m.Frames[0].Image); App.Window!.Go("Zeichnen"); }))),
            Ui.Section(null, null,
                Ui.Row(Tr("Einpassen"), null, Choice(Tr("Einpassen"), [(ScaleMode.Fill, Tr("Füllen (Ränder abschneiden)")), (ScaleMode.Fit, Tr("Ganz zeigen (schwarze Ränder)")), (ScaleMode.Stretch, Tr("Verzerren"))], () => m.Mode, v => m.Mode = v, 280)),
                Ui.Row(Tr("Weich skalieren"), Tr("Für Pixel-Art ausschalten"), Switch(Tr("Weich skalieren"), () => m.Smooth, v => m.Smooth = v))));
        var error = Ui.Label(""); error.Foreground = Ui.Warning;
        Live(() =>
        {
            empty.IsVisible = m.Frames.Length == 0; full.IsVisible = !empty.IsVisible;
            if (full.IsVisible) preview.Show(m.Frames);
            name.Text = m.Name + (m.Frames.Length > 1 ? "  ·  " + Tr("{0} Bilder", m.Frames.Length) : "");
            error.Text = m.Error; error.IsVisible = m.Error != null;
        });
        var drop = new Border { Child = Scroll(empty, full, error), Background = Brushes.Transparent };
        DragDrop.SetAllowDrop(drop, true);
        void Glow(bool on) => drop.Background = on ? new SolidColorBrush(Colors.DodgerBlue, 0.12) : Brushes.Transparent;
        drop.AddHandler(DragDrop.DragOverEvent, (_, e) => { var ok = e.DataTransfer.Contains(DataFormat.File); e.DragEffects = ok ? DragDropEffects.Copy : DragDropEffects.None; Glow(ok); });
        drop.AddHandler(DragDrop.DragLeaveEvent, (_, _) => Glow(false));
        drop.AddHandler(DragDrop.DropEvent, (_, e) => { Glow(false); if (e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>().FirstOrDefault() is { } f) Load(f); });
        Content = WithBar(drop, SendBar(() => m.Frames.Length > 0, slot =>
        {
            var f = m.Frames;
            Models.Link.Send(f.Length > 1 ? "Animation" : "Bild", f.Length > 1 ? Command.Gif(Gif.Encode(f), slot) : Command.Png(f[0].Image.Png, slot), slot, f);
        }));
    }
    private async void Pick()
    {
        var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new() { FileTypeFilter = [new(Tr("Bild & GIF")) { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp", "*.bmp"], AppleUniformTypeIdentifiers = ["public.image"] }] });
        if (files.Count > 0) Load(files[0]);
    }
    private static async void Load(IStorageFile f)
    {
        try { await using var s = await f.OpenReadAsync(); await Models.Media.Load(f.Name, s); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Models.Link.Say(e.Message, true); }
    }
}

sealed class DrawPage : LiveView
{
    private static readonly RGB[] Colors_ = [new(255, 255, 255), new(255, 0, 0), new(255, 120, 0), new(255, 220, 0), new(0, 220, 60), new(0, 200, 255), new(0, 70, 255), new(160, 0, 255), new(255, 0, 150), new(0, 0, 0)];
    public DrawPage()
    {
        var m = Models.Draw;
        var tools = Ui.Line_(4);
        foreach (var (tool, text, icon) in new[] { (Tool.Pen, "Stift", "Pencil"), (Tool.Eraser, "Radierer", "Eraser"), (Tool.Fill, "Füllen", "FormatColorFill"), (Tool.Pick, "Pipette", "Eyedropper") })
        {
            var b = new ToggleButton { Content = Ui.Icon(icon), Padding = new(10, 8) }.Named(Tr(text));
            ToolTip.SetTip(b, Tr(text));
            b.Click += (_, _) => { m.Tool = tool; App.Changed(); };
            Live(() => b.IsChecked = m.Tool == tool);
            tools.Children.Add(b);
        }
        var brush = Ui.Label("");
        Live(() => brush.Text = Tr("Stift: {0} px", m.Brush));
        var undo = Ui.IconButton("Undo", Tr("Widerrufen") + " (Strg + Z)", m.Undo);
        Live(() => undo.IsEnabled = m.CanUndo);
        var top = Ui.Sides(Ui.Line_(16, tools, brush, Number(Tr("Stift: {0} px", ""), 1, 8, () => m.Brush, v => m.Brush = v)),
            Ui.Line_(6, undo, Ui.IconButton("TrashCanOutline", Tr("Leeren"), m.Clear), Ui.IconButton("ContentSaveOutline", Tr("Als PNG sichern"), Save)));

        var colors = Ui.Line_(8, Paint(Tr("Farbe"), () => m.Color, c => m.Color = c));
        foreach (var c in Colors_)
        {
            var ring = new Border { Width = 24, Height = 24, CornerRadius = new(12), Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)) };
            var b = new Button { Content = ring, Padding = new(2), Background = Brushes.Transparent, BorderThickness = default }.Named(Tr("Farbe {0}, {1}, {2}", c.R, c.G, c.B));
            b.Click += (_, _) => { m.Color = c; if (m.Tool != Tool.Fill) m.Tool = Tool.Pen; App.Changed(); };
            Live(() => { var on = m.Color == c; ring.BorderThickness = new(on ? 3 : 1); ring.BorderBrush = on ? Brushes.DodgerBlue : Brushes.Gray; });
            colors.Children.Add(b);
        }
        var live = Switch(Tr("Live zeichnen"), () => m.Live, m.SetLive, () => Models.Link.IsConnected && Models.Link.Size.Width <= 256);
        ToolTip.SetTip(live, Tr("Jeder Strich erscheint sofort auf dem Display"));

        var canvas = new DrawCanvas { Tallest = 900, Inset = 0, VerticalAlignment = VerticalAlignment.Center };
        Live(() => canvas.Show(m.Canvas));
        var grid = new Grid { RowDefinitions = new("Auto,Auto,*"), RowSpacing = 14, Margin = new(24, 8, 24, 20) };
        foreach (var (i, c) in new Control[] { top, Ui.Sides(colors, Ui.Line_(8, Ui.Label(Tr("Live zeichnen")), live)), canvas }.Index()) { Grid.SetRow(c, i); grid.Children.Add(c); }
        Content = WithBar(grid, SendBar(() => true, slot => Models.Link.Send("Zeichnung", Command.Png(m.Canvas.Png, slot), slot, [new(m.Canvas, 1)])));
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Models.Draw.SetLive(false); }
    private async void Save()
    {
        var png = Models.Draw.Canvas.Png;
        try
        {
            if (await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new() { SuggestedFileName = Tr("Pixelbild"), DefaultExtension = "png", FileTypeChoices = [FilePickerFileTypes.ImagePng] }) is not { } f) return;
            await using var s = await f.OpenWriteAsync();
            await s.WriteAsync(png);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Models.Link.Say(e.Message, true); }
    }
}

sealed class PresetsPage : LiveView
{
    private readonly StackPanel groups = new() { Spacing = 14 };
    private readonly List<UniformGrid> grids = [];
    private readonly Dictionary<object, Frame[]> frames = [];
    private object? key;

    public PresetsPage()
    {
        var hint = Ui.Label("", dim: true);
        Live(() => hint.Text = Models.Link.IsConnected ? Tr("Klick auf ein Motiv sendet es an das Display.") : Tr("Kein Display verbunden"));
        groups.SizeChanged += (_, _) => Columns();
        Content = WithBar(Scroll(groups), Ui.Sides(SlotPicker(), hint));
        Live(Fill);
    }
    private void Columns() { foreach (var g in grids) g.Columns = Math.Max(1, (int)((groups.Bounds.Width + 14) / 314)); }

    private static IEnumerable<PresetGroup> All => Preset.Groups.Prepend(Models.Events.Group);
    /// <summary>Von Hand auf- (+) oder zugeklappte (-) Kategorien. Alle anderen richten sich nach der Jahreszeit.</summary>
    private static string[] Marks { get => Settings.Get<string[]>("presetGroups", []); set => Settings.Set("presetGroups", value); }
    private static bool OpensByItself(PresetGroup g) => g.IsInSeason() || g.Id == EventStore.GroupId;
    private static bool IsOpen(PresetGroup g) => Marks.Contains("+" + g.Id) || OpensByItself(g) && !Marks.Contains("-" + g.Id);
    private static void Toggle(PresetGroup g)
    {
        var open = !IsOpen(g);
        var rest = Marks.Where(m => m[1..] != g.Id);
        Marks = [.. open == OpensByItself(g) ? rest : rest.Append((open ? "+" : "-") + g.Id)];
        App.Changed();
    }

    private void Fill()
    {
        var now = (Models.Link.Size, DateTime.Today, string.Join('\n', Marks), string.Join('\n', Models.Events.Items), Models.Countdown.Preset?.Id);
        if (now.Equals(key)) return;
        key = now;
        groups.Children.Clear(); grids.Clear();
        foreach (var g in All)
        {
            var open = IsOpen(g);
            var season = new Border { CornerRadius = new(9), Padding = new(9, 2), Background = new SolidColorBrush(Colors.DodgerBlue, 0.25), Child = Ui.Label(Tr("Passt gerade"), 12), IsVisible = g.IsInSeason() };
            var header = new Button { Classes = { "card" }, Content = Ui.Sides(Ui.Line_(12, Ui.Icon(open ? "ChevronDown" : "ChevronRight", 16), Ui.Icon(g.Icon, 20, Brushes.DodgerBlue), Ui.Label(Tr(g.Id), 17, true), season), Ui.Label($"{g.Presets.Count}", dim: true)) }
                .Named(Tr("{0}, {1} Motive", Tr(g.Id), g.Presets.Count) + ", " + (open ? Tr("aufgeklappt") : Tr("zugeklappt")));
            header.Click += (_, _) => Toggle(g);
            groups.Children.Add(header);
            if (!open) continue;
            var grid = new UniformGrid { ColumnSpacing = 14, RowSpacing = 14 };
            foreach (var p in g.Presets) grid.Children.Add(Card(p));
            if (g.Id == EventStore.GroupId) grid.Children.Add(New());
            grids.Add(grid); groups.Children.Add(grid);
        }
        Columns();
    }
    private Control Card(Preset p)
    {
        var custom = Models.Events.Items.Find(c => c.PresetId == p.Id);
        // Bewegte Motive bleiben gemerkt, sonst kostet jedes Auf- und Zuklappen Zeit.
        object id = (p.Id, custom, Models.Link.Size, p.Daily ? DateTime.Today : default);
        if (!frames.TryGetValue(id, out var f)) frames[id] = f = p.Frames(Models.Link.Size);
        var preview = new MatrixView();
        preview.Show(f);
        var runs = Models.Countdown.Preset?.Id == p.Id;
        var daily = p.Daily ? Ui.Line_(5, Ui.Icon("Autorenew", 13), Ui.Label(runs ? Tr("Läuft, täglich neu") : Tr("Täglich neu"), 12)) : null;
        if (daily != null) { daily.Opacity = runs ? 1 : 0.65; daily.Margin = new(0, 0, custom != null ? 38 : 0, 0); }
        var name = new TextBlock { Text = p.DisplayName, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var row = Ui.Sides(name, null, 8);
        if (daily != null) { Grid.SetColumn(daily, 1); row.Children.Add(daily); }
        var b = new Button { Classes = { "card" }, Content = Ui.Column(8, preview, row) }.Named(p.DisplayName);
        ToolTip.SetTip(b, Tr("An das Display senden"));
        b.Click += (_, _) => Send(p);
        if (custom == null) return b;
        var edit = Ui.IconButton("Pencil", Tr("Bearbeiten"), () => CountdownEditor.Open(custom));
        edit.Padding = new(6); edit.Margin = new(6); edit.HorizontalAlignment = HorizontalAlignment.Right; edit.VerticalAlignment = VerticalAlignment.Bottom;
        return new Panel { Children = { b, edit } };
    }
    private static Control New()
    {
        var text = Ui.Column(6, Ui.Icon("Plus", 26), Ui.Label(Tr("Neuer Countdown"), 15, true), Ui.Label(Tr("Geburtstag, Urlaub, Hochzeit …"), 12, dim: true));
        text.VerticalAlignment = VerticalAlignment.Center;
        foreach (var c in text.Children) c.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Button { Classes = { "card" }, Content = text, MinHeight = 118, VerticalAlignment = VerticalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center }.Named(Tr("Neuer Countdown"));
        b.Click += (_, _) => CountdownEditor.Open(null);
        return b;
    }
    /// <summary>Neu berechnet, damit der Countdown den heutigen Tag zeigt.</summary>
    private static void Send(Preset p)
    {
        var link = Models.Link;
        if (link.Busy != null) return;
        if (!link.IsConnected) { link.Say(Tr("Verbinde zuerst oben rechts ein Display."), true); return; }
        if (p.Daily) { link.Occupy(Slot, Slot > 0 ? null : 0); Models.Countdown.Start(p, Slot); return; }
        var f = p.Frames(link.Size);
        link.Send(p.DisplayName, Command.Gif(Gif.Encode(f), Slot), Slot, f);
    }
}

sealed class CountdownEditor : LiveView
{
    private CustomCountdown item;
    private CountdownEditor(CustomCountdown? c, Action close)
    {
        item = c ?? new();
        var preview = new MatrixView();
        CustomCountdown? drawn = null;
        Live(() => { var s = item.Name.Trim() == "" ? item with { Name = Tr("Name") } : item; if (s != drawn) preview.Show((drawn = s).Frames(Models.Link.Size)); });
        var name = new TextBox { Text = item.Name, MaxLength = CustomCountdown.MaxName, PlaceholderText = Tr("z. B. Geburtstag Mama"), Width = 260 }.Named(Tr("Name"));
        name.TextChanged += (_, _) => Change(item with { Name = name.Text ?? "" });
        var date = new CalendarDatePicker { SelectedDate = item.Date.ToDateTime(default), SelectedDateFormat = CalendarDatePickerFormat.Short, Width = 260 }.Named(Tr("Datum"));
        date.SelectedDateChanged += (_, _) => { if (date.SelectedDate is { } d) Change(item with { Date = DateOnly.FromDateTime(d) }); };
        var save = Ui.Button(Tr("Sichern"), () => { Models.Events.Save(item with { Name = item.Name.Trim() }); close(); }, true);
        save.IsDefault = true;
        Live(() => save.IsEnabled = item.Name.Trim() != "");
        var cancel = Ui.Button(Tr("Abbrechen"), close); cancel.IsCancel = true;
        var symbols = new[] { (CustomCountdown.Symbol.Cake, "Torte"), (CustomCountdown.Symbol.Gift, "Geschenk"), (CustomCountdown.Symbol.Heart, "Herz"), (CustomCountdown.Symbol.Star, "Stern"), (CustomCountdown.Symbol.Palm, "Palme"), (CustomCountdown.Symbol.Plane, "Flugzeug"), (CustomCountdown.Symbol.None, "Kein Symbol") };
        Content = Ui.Column(18, preview,
            Ui.Section(null, null,
                Ui.Row(Tr("Name"), null, name), Ui.Row(Tr("Datum"), null, date),
                Ui.Row(Tr("Jedes Jahr wiederholen"), Tr("Für Geburtstage und Jahrestage"), Switch(Tr("Jedes Jahr wiederholen"), () => item.Yearly, v => Change(item with { Yearly = v }))),
                Ui.Row(Tr("Symbol"), null, Choice(Tr("Symbol"), [.. symbols.Select(s => (s.Item1, Tr(s.Item2)))], () => item.Icon, v => Change(item with { Icon = v }), 260))),
            Ui.Sides(c == null ? new Panel() : Left(Ui.Button(Tr("Löschen"), () => { Models.Events.Delete(c); close(); })), Ui.Line_(8, cancel, save)));
    }
    private static Control Left(Control c) { c.HorizontalAlignment = HorizontalAlignment.Left; return c; }
    private void Change(CustomCountdown c) { item = c; Refresh(); }
    public static async void Open(CustomCountdown? c)
    {
        Window? w = null;
        w = Dialog.Make(c == null ? Tr("Neuer Countdown") : c.Name, new CountdownEditor(c, () => w!.Close()), 520);
        await Dialog.Run(w, App.Window);
    }
}

sealed class ClaudePage : LiveView
{
    public ClaudePage()
    {
        var m = Models.Claude;
        var preview = new MatrixView();
        Live(() => preview.Show((m.Usage ?? ClaudeUsage.Empty).Image(Models.Link.Size)));
        var notice = new Border { Background = Ui.CardFill, CornerRadius = new(8), Padding = new(16) };
        ClaudeModel.Status? shown = null;
        Live(() =>
        {
            if (m.State == ClaudeModel.Status.Loading || m.State == shown) return; // Beim Abfragen nicht flackern
            shown = m.State;
            Control Text(string t, params Control[] buttons) => Ui.Column(12, Ui.Label(Tr(t)), Ui.Line_(8, buttons));
            notice.Child = m.State switch
            {
                ClaudeModel.Status.LoggedOut => Text("Einmalig bei Claude anmelden, damit die App deine Limits abfragen kann. Es öffnet sich ein Fenster der Eingabeaufforderung und danach dein Browser.", Ui.Button(Tr("Anmelden …"), m.Login, true), Ui.Button(Tr("Ich bin angemeldet"), m.Refresh)),
                ClaudeModel.Status.Missing => Text("Claude Code wurde auf diesem PC nicht gefunden. Installiere die Claude-App oder Claude Code.", Ui.Button(Tr("Erneut suchen"), m.Refresh)),
                ClaudeModel.Status.Failed => Text("Claude hat gerade keine Limits geliefert. Die App versucht es weiter.", Ui.Button(Tr("Erneut versuchen"), m.Refresh)),
                _ => null,
            };
            notice.IsVisible = notice.Child != null;
        });
        var note = Ui.Label("", 12, dim: true);
        Live(() => note.Text = m.Active && m.Slot > 0 ? Tr("Liegt auf Platz {0}, aktualisiert sich von selbst und läuft nach einem Neustart weiter.", m.Slot) : Tr("Aktualisiert sich von selbst und läuft nach einem Neustart weiter."));
        var date = Ui.Label("");
        Live(() => date.Text = m.State == ClaudeModel.Status.Loading ? "…" : m.Updated?.ToString("t") ?? Tr("noch keine Daten"));
        var ask = Ui.Button(Tr("Jetzt abfragen"), m.Refresh);
        Live(() => ask.IsEnabled = m.State != ClaudeModel.Status.Loading);
        Content = Scroll(preview, notice, Ui.Section(null, null,
            Ui.Row(Ui.Label(Tr("Auf dem Display anzeigen")), note, Switch(Tr("Auf dem Display anzeigen"), () => m.Active, on => { if (!on) m.TurnOff(); else if (m.OverwritesUnknown) Confirm(); else m.TurnOn(); },
                () => (Models.Link.IsConnected || m.Active) && !Models.Slots.IsMoving)),
            Ui.Row(Tr("Im Wechsel mit den Speicherplätzen"), Tr("Belegt den nächsten freien Platz. Ausgeschaltet stehen die Limits allein auf dem Display, bis du etwas anderes sendest."),
                Switch(Tr("Im Wechsel mit den Speicherplätzen"), () => m.Rotates, on => { var was = m.Active; m.SetRotates(on); if (was && !m.Active && m.OverwritesUnknown) Confirm(); }, () => !Models.Slots.IsMoving && (!m.Active || Models.Link.IsConnected))),
            Ui.Row(Tr("Aktualisieren"), null, Choice(Tr("Aktualisieren"), [.. new[] { 2, 5, 15, 30 }.Select(n => (n, Tr("Alle {0} Minuten", n)))], () => m.Minutes, v => m.Minutes = v)),
            Limit(Tr("5 Stunden"), () => (m.Usage?.Session, m.Usage?.SessionReset)), Limit(Tr("Woche"), () => (m.Usage?.Week, m.Usage?.WeekReset)),
            Ui.Row(Tr("Stand"), null, date, ask)));
        if (m.Usage == null) m.Refresh();
    }
    private Control Limit(string title, Func<(double?, string?)> get)
    {
        var value = Ui.Label(""); var reset = Ui.Label("", 12, dim: true);
        Live(() => { var (v, r) = get(); value.Text = v is { } x ? Tr("{0} % verbraucht", (int)x.Rounded()) : "–"; reset.Text = r == null ? "" : Tr("Beginnt neu: {0}", r); reset.IsVisible = r != null; });
        return Ui.Row(Ui.Label(title), reset, value);
    }
    private static async void Confirm()
    {
        if (await Dialog.Ask(App.Window, Tr("Platz {0} überschreiben?", Models.Slots.NextFree ?? 0), Tr("Die App weiß nicht, ob dort etwas gespeichert ist, zum Beispiel vom iPhone."), Tr("Überschreiben"))) Models.Claude.TurnOn();
        App.Changed();
    }
}

sealed class ToolsPage : LiveView
{
    public ToolsPage()
    {
        var l = Models.Link;
        int Get(string k, int v) => Settings.Get(k, v);
        Control Score(int team, string key)
        {
            var text = Ui.Label("");
            Live(() => text.Text = Tr("Team {0}: {1}", team, Get(key, 0)));
            return Ui.Row(text, null, Number(Tr("Team {0}: {1}", team, ""), 0, 99, () => Get(key, 0), v => Settings.Set(key, v)));
        }
        var all = Ui.Column(18,
            Ui.Section(Tr("Uhr"), null,
                Ui.Row(Tr("Stil"), null, Choice(Tr("Stil"), [.. Enumerable.Range(0, 9).Select(n => (n, Tr("Stil {0}", n + 1)))], () => Get("clockStyle", 1), v => Settings.Set("clockStyle", v))),
                Ui.Row(Tr("Datum anzeigen"), null, Switch(Tr("Datum anzeigen"), () => Settings.Get("clockDate", true), v => Settings.Set("clockDate", v))),
                Ui.Row(Tr("24-Stunden-Format"), null, Switch(Tr("24-Stunden-Format"), () => Settings.Get("clock24", true), v => Settings.Set("clock24", v))),
                Ui.Line_(8, Ui.Button(Tr("Uhr anzeigen"), () =>
                    {
                        l.Send("Uhrzeit stellen", Command.DeviceInfo());
                        l.Send("Uhr", Command.Clock(Get("clockStyle", 1), Settings.Get("clockDate", true), Settings.Get("clock24", true)));
                    }, true), Ui.Button(Tr("Nur Uhrzeit stellen"), () => l.Send("Uhrzeit stellen", Command.DeviceInfo(), true)))),
            Ui.Section(Tr("Stoppuhr"), null, Ui.Line_(8, Ui.Button(Tr("Start"), () => l.Send("Stoppuhr", Command.Stopwatch(1)), icon: "Play"),
                Ui.Button(Tr("Pause"), () => l.Send("Stoppuhr", Command.Stopwatch(2)), icon: "Pause"), Ui.Button(Tr("Stopp"), () => l.Send("Stoppuhr", Command.Stopwatch(0)), icon: "Stop"))),
            Ui.Section(Tr("Spielstand"), null, Score(1, "scoreA"), Score(2, "scoreB"),
                Ui.Line_(8, Ui.Button(Tr("Spielstand anzeigen"), () => l.Send("Spielstand", Command.Scores(Get("scoreA", 0), Get("scoreB", 0)))),
                    Ui.Button(Tr("Zurücksetzen"), () => { Settings.Set("scoreA", 0); Settings.Set("scoreB", 0); App.Changed(); }))));
        Live(() => all.IsEnabled = l.IsConnected);
        Content = Scroll(Hint(), all);
    }
}

sealed class SlotsPage : LiveView
{
    private static bool Ready => Models.Link.IsConnected && !Models.Slots.IsMoving;
    public SlotsPage()
    {
        var (l, s) = (Models.Link, Models.Slots);
        Button When(Button b, Func<bool>? also = null) { Live(() => b.IsEnabled = Ready && (also?.Invoke() ?? true)); return b; }
        var rows = Enumerable.Range(1, 10).Select(n =>
        {
            var place = new ContentControl { Width = 230 };
            var name = Ui.Label(""); name.MaxLines = 2; var date = Ui.Label("", 12, dim: true);
            var text = Ui.Column(2, name, date); text.VerticalAlignment = VerticalAlignment.Center;
            object? shown = this;
            Live(() =>
            {
                var e = s[n]; var f = s.Previews.GetValueOrDefault(n);
                name.Text = e?.Gif == null ? "" : Tr(e.Title); date.Text = e?.Gif == null ? "" : $"{e.Date:d} {e.Date:t}";
                if (ReferenceEquals(shown, e)) return;
                shown = e;
                if (f is { Count: > 0 }) { var v = new MatrixView(); v.Show(f); place.Content = v; }
                else place.Content = new Border { Height = 72, CornerRadius = new(10), Background = Ui.CardFill, Child = Center(Ui.Label(e == null ? Tr("Unbekannt") : Tr("Leer"), dim: true)) };
            });
            var label = Ui.Label(Tr("Platz {0}", n)); label.Width = 76;
            var left = new Grid { ColumnDefinitions = new("Auto,Auto,*"), ColumnSpacing = 14 };
            foreach (var (i, c) in new Control[] { label, place, text }.Index()) { Grid.SetColumn(c, i); left.Children.Add(c); }
            return Ui.Sides(left, Ui.Line_(8,
                When(Ui.Button(Tr("Anzeigen"), () => { l.Occupy(0, n); l.Send(Tr("Platz {0}", n), Command.ShowSlot(n), true); })), When(Ui.Button(Tr("Löschen"), () => Delete(n)))));
        });
        var gaps = Ui.Row(Tr("Zwischen den Plätzen ist eine Lücke"), Tr("Die nachfolgenden Inhalte rücken auf."), When(Ui.Button(Tr("Lücken schließen"), s.CloseGaps)));
        Live(() => gaps.IsVisible = s.NextMove != null);
        Content = Scroll(Hint(), Ui.Section(null, Tr("Beim Senden wählst du unten links einen Platz. Der Inhalt bleibt dann im Display gespeichert, auch ohne PC. Die Vorschau zeigt, was zuletzt von diesem PC kam: Das Display lässt sich nicht auslesen, Änderungen vom iPhone erscheinen hier nicht."),
            [.. rows, Ui.Row(Tr("Das Display zeigt alle belegten Plätze nacheinander"), null, When(Ui.Button(Tr("Alle im Wechsel zeigen"), l.ShowAll), () => s.HasContent)), gaps]));
    }
    private static Control Center(Control c) { c.HorizontalAlignment = HorizontalAlignment.Center; return c; }
    private static async void Delete(int n)
    {
        if (await Dialog.Ask(App.Window, Tr("Platz {0} auf dem Display löschen?", n), Tr("Nachfolgende Inhalte rücken auf, soweit die App sie kennt."), Tr("Löschen"))) Models.Slots.Remove(n);
    }
}

sealed class SettingsPage : LiveView
{
    public SettingsPage()
    {
        var l = Models.Link;
        (string, string)[] names = [.. Language.Available.Select(c => (c, Language.Name(c)))];
        // Erst senden, wenn der Regler kurz ruht.
        var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        later.Tick += (_, _) => { later.Stop(); l.Send("Helligkeit", Command.Brightness(Settings.Get("brightness", 60)), true); };
        var display = Ui.Section(Tr("Display"), null,
            Ui.Row(Tr("Anzeige"), null, Ui.Button(Tr("Einschalten"), () => l.Send("Einschalten", Command.Power(true), true)), Ui.Button(Tr("Ausschalten"), () => l.Send("Ausschalten", Command.Power(false), true))),
            Ui.Row(Tr("Helligkeit"), null, Slide(Tr("Helligkeit"), 1, 100, () => Settings.Get("brightness", 60), v => { Settings.Set("brightness", (int)v); later.Stop(); later.Start(); }, v => $"{(int)v} %")),
            Ui.Row(Tr("Ausrichtung"), null, Choice(Tr("Ausrichtung"), [.. Enumerable.Range(0, 4).Select(n => (n, Tr("Position {0}", n + 1)))], () => Settings.Get("orientation", 0), v => { Settings.Set("orientation", v); l.Send("Ausrichtung", Command.Orientation(v), true); })));
        Live(() => display.IsEnabled = l.IsConnected);
        Control Fact(string title, Func<string?> get) { var v = Ui.Label(""); var r = Ui.Row(title, null, v); Live(() => { v.Text = get(); r.IsVisible = l.IsConnected && v.Text != null; }); return r; }
        var clear = Ui.Button(Tr("Display-Speicher löschen …"), Clear);
        Live(() => clear.IsEnabled = l.IsConnected);

        Content = Scroll(
            Ui.Section(Tr("Sprache"), null,
                Ui.Row(Tr("App"), null, Choice(Tr("App"), [("", Tr("Automatisch (wie Windows)")), .. names], () => Language.Choice, v => Language.Choice = v)),
                Ui.Row(Tr("Texte der Presets"), null, Choice(Tr("Texte der Presets"), [("", Tr("Wie die App")), .. names], () => Language.DisplayChoice, v => Language.DisplayChoice = v))),
            display,
            Ui.Section(Tr("Gerät"), Tr("Ohne verbundenes Display nutzt die Vorschau 64 × 16."),
                Ui.Row(Tr("Displaygröße"), null, Choice<DisplaySize?>(Tr("Displaygröße"), [(null, Tr("Automatisch erkennen")), .. DisplaySize.All.Select(s => ((DisplaySize?)s, s.Label))], () => l.ManualSize, v => l.ManualSize = v)),
                Fact(Tr("Erkannt"), () => l.Detected?.Label ?? Tr("unbekannt")), Fact(Tr("Gerätetyp"), () => l.DeviceType?.ToString()), Fact(Tr("Firmware"), () => l.Firmware)),
            Ui.Section(Tr("Autostart"), null, Ui.Row(Tr("Beim Anmelden automatisch starten"), Installer.IsInstalled ? null : Tr("Installiere die App zuerst. Beim nächsten Öffnen der heruntergeladenen Datei bietet sie es an."),
                Switch(Tr("Beim Anmelden automatisch starten"), () => Installer.Autostart, SetAutostart, () => Installer.IsInstalled))),
            Ui.Section(Tr("Zurücksetzen"), null, Ui.Line_(0, clear)),
            Updates(), Legal());
    }
    private static void SetAutostart(bool on)
    {
        try { Installer.Autostart = on; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Models.Link.Say(Tr("Autostart") + ": " + e.Message, true); }
    }
    private static async void Clear()
    {
        if (!await Dialog.Ask(App.Window, Tr("Gesamten Display-Speicher löschen?"), Tr("Alle gespeicherten Inhalte und Einstellungen im Display gehen verloren. Das lässt sich nicht rückgängig machen."), Tr("Alles löschen"))) return;
        for (var n = 1; n <= 10; n++) Models.Link.Occupy(n, null);
        Models.Link.Send("Speicher löschen", Command.ClearAll, true, on => Models.Slots.Deleted(Enumerable.Range(1, 10), on));
    }
    private Control Updates()
    {
        var title = Ui.Label(""); var note = Ui.Label("", 12);
        var search = Ui.Button(Tr("Jetzt suchen"), () => Updater.Check()); var install = InstallButton();
        Live(() =>
        {
            title.Text = Updater.Release is { } r ? Tr("Version {0} ist da", r.Version) : Tr("Installiert: Version {0}", App.Version);
            note.Text = Updater.Error ?? (Updater.IsCurrent ? Tr("Das ist die neueste Version.") : ""); note.IsVisible = note.Text != "";
            if (Updater.Error != null) note.Foreground = Ui.Warning; else note.ClearValue(TextBlock.ForegroundProperty);
            search.IsVisible = Updater.Release == null; search.IsEnabled = !Updater.IsChecking; install.IsVisible = Updater.Release != null;
        });
        return Ui.Section(Tr("Updates"), null, Ui.Row(title, note, search, install),
            Ui.Row(Tr("Automatisch nach Updates suchen"), Tr("Einmal am Tag bei GitHub. Installiert wird erst, wenn du zustimmst."), Switch(Tr("Automatisch nach Updates suchen"), () => Updater.Automatic, v => Updater.Automatic = v)));
    }
    private static Control Legal() => Ui.Section(Tr("Info und Rechtliches"), null,
        Ui.Row(Tr("Version"), null, Ui.Label(App.Version)), Ui.Row(Tr("Urheber"), null, Ui.Label("© 2026 franKI-at")),
        Ui.Row("GitHub", null, Ui.Button("github.com/franKI-at", () => App.Open("https://github.com/franKI-at"))),
        Ui.Row(Tr("Lizenzen"), Tr("Pixel Display steht unter der MIT-Lizenz und wird ohne Gewähr bereitgestellt. Enthalten sind Teile von pypixelcolor (MIT, © 2025 Lucas Balmès) und Adafruit GFX (BSD, © 2012 Adafruit Industries)."), Ui.Button(Tr("Lizenztexte anzeigen"), Licenses)),
        Ui.Row(Tr("Unabhängiges Projekt"), Tr("Pixel Display ist weder mit dem Hersteller der Displays oder von „iPixel Color“ noch mit Anthropic verbunden. Genannte Namen und Marken gehören ihren Inhabern und dienen nur der Beschreibung.")),
        Ui.Row(Tr("Datenschutz"), Tr("Die App sammelt keine Daten. Inhalte gehen per Bluetooth direkt an das Display, Einstellungen und Vorschauen bleiben auf diesem PC. Das Internet brauchen nur zwei Funktionen: Die Suche nach Updates fragt GitHub, das dabei wie jede Website deine IP-Adresse sieht. Für die Claude-Limits startet die App Claude Code, das sie bei Anthropic abfragt.")));
    private static async void Licenses()
    {
        var text = string.Join("\n\n", new[] { "LICENSE", "THIRD_PARTY_LICENSES", "THIRD_PARTY_LICENSES_WINDOWS" }.Select(Language.Text));
        var w = Dialog.Make(Tr("Lizenzen"), new ScrollViewer { Height = 480, Content = new SelectableTextBlock { Text = text, FontFamily = new("Consolas, Menlo, monospace"), FontSize = 12, TextWrapping = TextWrapping.Wrap } }, 760);
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        await Dialog.Run(w, App.Window);
    }
}
