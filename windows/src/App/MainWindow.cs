using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kit;
using Tavolozza.Core;
using Theme = Tavolozza.Core.Theme;
using Forms = System.Windows.Forms;

namespace Tavolozza;

static class MainWindow
{
    static Store<AppState> Store => Program.Store;
    static Engine Engine => Program.Engine;
    static Gallery Gallery => Program.Gallery;
    static Window? window; static Paint look = null!; static Scheme S => look.S;
    static ScrollViewer? left; static double scrolled; static readonly Dictionary<string, Border> tiles = new(StringComparer.OrdinalIgnoreCase);
    static Ink draft = new(0x6b5c94);
    static readonly Theme blank = Theme.Of("", Extractor.Swatches([new Ink(0x2f4550)]));

    public static void Show()
    {
        if (window == null)
        {
            var work = SystemParameters.WorkArea; using var icon = typeof(MainWindow).Assembly.GetManifestResourceStream("app.ico")!;
            window = new Window { Title = "Tavolozza", Width = Math.Min(1016, work.Width - 8), Height = Math.Min(739, work.Height - 8), MinWidth = 860, MinHeight = 480, WindowStartupLocation = WindowStartupLocation.CenterScreen, Icon = BitmapFrame.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad) };
            window.Closing += (_, e) => { e.Cancel = true; window.Hide(); }; window.SourceInitialized += (_, _) => Frame(); window.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.W && e.KeyboardDevice.Modifiers == System.Windows.Input.ModifierKeys.Control) window.Hide(); };
            window.AllowDrop = true; window.Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f) Store.Update(s => s.Add(f)); };
            Engine.Updated += Rebuild; Gallery.Changed += Rebuild; Gallery.Loaded += f => { if (tiles.TryGetValue(f, out var b)) b.Child = Tile(f); };
        }
        Gallery.Refresh(); if (!window.IsVisible) { window.Show(); Rebuild(); }
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal; window.Activate(); Native.SetForegroundWindow(new WindowInteropHelper(window).Handle);
    }
    /// The title bar takes the colour of the theme.
    static void Frame()
    {
        var h = new WindowInteropHelper(window!).Handle; if (h == 0 || look == null) return; int dark = Engine.Dark ? 1 : 0, back = Number(S.Background), text = Number(S.Text);
        Native.DwmSetWindowAttribute(h, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4); Native.DwmSetWindowAttribute(h, Native.DWMWA_CAPTION_COLOR, ref back, 4); Native.DwmSetWindowAttribute(h, Native.DWMWA_TEXT_COLOR, ref text, 4);
        static int Number(Ink i) => i.B << 16 | i.G << 8 | i.R;
    }
    static void Rebuild()
    {
        if (window is not { IsVisible: true }) return;
        var focus = (System.Windows.Input.Keyboard.FocusedElement as UIElement)?.Uid; if (left != null) scrolled = left.VerticalOffset;
        Application.Current.ThemeMode = Engine.Dark ? ThemeMode.Dark : ThemeMode.Light; window.Content = Content(double.NaN, double.NaN); Frame();
        var offset = scrolled; var list = left; if (list != null) list.Loaded += (_, _) => list.ScrollToVerticalOffset(offset);
        if (focus is { Length: > 0 }) window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => Find(window, focus)?.Focus());
    }
    static UIElement? Find(DependencyObject o, string id)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is UIElement u && u.Uid == id) return u; if (Find(c, id) is { } f) return f; }
        return null;
    }

    public static FrameworkElement Content(double width, double height)
    {
        look = new(Engine.Scheme ?? (Engine.Dark ? blank.Dark : blank.Light)); tiles.Clear();
        left = new ScrollViewer { Content = Wallpapers(), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var one = new DockPanel(); var top = Engine.Theme is { } t ? Showcase(t) : Welcome(); DockPanel.SetDock(top, Dock.Top); one.Children.Add(top); one.Children.Add(left);
        var all = new Grid { Width = width, Height = height, Background = Paint.Brush(S.Background) }; all.ColumnDefinitions.Add(new()); all.ColumnDefinitions.Add(new() { Width = Engine.Theme == null ? new(0) : new(350) }); all.Children.Add(one);
        if (Engine.Theme != null) { var c = Controls(); Grid.SetColumn(c, 1); all.Children.Add(c); }
        return all;
    }
    static FrameworkElement Welcome()
    {
        var a = look.Text("Choose a wallpaper", 24, bold: true); var b = look.Text(Engine.Problem ?? "Reading your wallpaper…", faint: true); b.TextAlignment = TextAlignment.Center; b.MaxWidth = 520; a.HorizontalAlignment = HorizontalAlignment.Center;
        var c = look.Button("Take only the colours of a picture…", ChoosePicture); c.HorizontalAlignment = HorizontalAlignment.Center; var p = Ui.Column(10, a, b, c); p.VerticalAlignment = VerticalAlignment.Center; p.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Height = 200, Background = Paint.Brush(S.Surface), Child = p };
    }

    // MARK: the picture, its colours, and how text looks in them

    static FrameworkElement Showcase(Theme t)
    {
        var picture = new Border { Height = 224, ClipToBounds = true }; if (Engine.Picture is { } p) { var b = new ImageBrush(p) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality); picture.Background = b; } else if (Engine.Colour is { } c) picture.Background = Paint.Brush(c);
        picture.Child = new Border { Background = Paint.Brush(S.Background), CornerRadius = new(8), Padding = new(16), Margin = new(16), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Child = Sample() };
        AutomationProperties.SetName(picture, $"The picture {t.Name}");
        var strip = new UniformGrid { Rows = 1, Height = 40 }; string[] names = ["Red", "Green", "Yellow", "Blue", "Magenta", "Cyan"];
        foreach (var (name, ink) in new[] { ("Background", S.Background), ("Surface", S.Surface), ("Border", S.Border), ("Muted", S.Muted), ("Text", S.Text), ("Accent", S.Accent) }.Concat(names.Select((n, i) => (n, S.Ansi[i + 1])))) strip.Children.Add(Chip(name, ink));
        return Ui.Column(0, picture, strip);
    }
    static Button Chip(string name, Ink ink)
    {
        var box = new Border { Background = Paint.Brush(ink) };
        var b = look.Bare(box, $"Copy {name}, {ink.Hex}", () => { Paint.Put(ink.Hex); var tick = Ui.Glyph("\uE73E", 14, ink.Luminance > 0.3 ? Brushes.Black : Brushes.White); tick.HorizontalAlignment = HorizontalAlignment.Center; box.Child = tick; Paint.After(1, () => box.Child = null); });
        b.ToolTip = $"{name} {ink.Hex}: click to copy"; return b;
    }
    static StackPanel Sample()
    {
        var a = S.Ansi; Run T(string s, Ink i) => new(s) { Foreground = Paint.Brush(i) };
        TextBlock Line(params Run[] r) { var t = new TextBlock { FontFamily = new("Cascadia Mono, Consolas, Segoe UI Symbol"), FontSize = 12 }; t.Inlines.AddRange(r); return t; }
        return Ui.Column(5, Line(T(@"~\projects\tavolozza", a[4]), T(" main", a[5])), Line(T("❯", S.Accent), T(" git status --short", S.Text)), Line(T(" M", a[3]), T(" src/Core/Theme.cs", S.Text)), Line(T("??", a[1]), T(" docs/images/", S.Text)), Line(T("✔", a[2]), T(" Every colour can be read ", S.Text), T("(0.18 s)", S.Muted)));
    }

    // MARK: the gallery and the plain colours. A click changes the wallpaper, and the colours follow

    static StackPanel Wallpapers()
    {
        var mine = new Border { Width = 40, Height = 20, CornerRadius = new(6), Background = Paint.Brush(draft), BorderBrush = Paint.Brush(S.Muted), BorderThickness = new(1) };
        var pick = look.Bare(mine, "Your own colour", () =>
        {
            using var d = new Forms.ColorDialog { Color = System.Drawing.Color.FromArgb(draft.R, draft.G, draft.B), FullOpen = true };
            if (d.ShowDialog(new Owner()) == Forms.DialogResult.OK) { draft = new((uint)(d.Color.R << 16 | d.Color.G << 8 | d.Color.B)); mine.Background = Paint.Brush(draft); }
        }, 6);
        var plain = Ui.Between(look.Text("Plain colours", 14, bold: true), look.Text("Your own colour", 13), pick, look.Button("Use it", () => { var k = draft; Store.Update(s => Plain.Offered.Contains(k.Rgb) || s.Colours.Contains(k.Hex) ? s : s with { Colours = [.. s.Colours, k.Hex] }); Engine.Use(k); }));
        var spots = new UniformGrid { Columns = 12, Margin = new(-3, 0, -3, 0) }; foreach (var c in Plain.Offered) spots.Children.Add(Spot(new(c), false)); foreach (var c in Store.State.Colours) if (Ink.Parse(c) is { } i) spots.Children.Add(Spot(i, true));
        var choose = look.Button("Choose folder…", () => { var d = new Microsoft.Win32.OpenFolderDialog { Title = "The folder with your wallpapers" }; if (d.ShowDialog(window) == true) Store.Update(s => s with { Folder = d.FolderName }); }); choose.ToolTip = Gallery.Folder;
        var add = look.Button("Add pictures…", () => { var d = new Microsoft.Win32.OpenFileDialog { RestoreDirectory = true, Filter = Shelf.Filter, Multiselect = true }; if (d.ShowDialog(window) == true) Store.Update(s => s.Add(d.FileNames)); });
        var head = Ui.Between(look.Text(Engine.Working ? "Wallpapers  (changing…)" : "Wallpapers", 14, bold: true), add, choose);
        var grid = new UniformGrid { Columns = 3, Margin = new(-7, -4, -7, 0), VerticalAlignment = VerticalAlignment.Top };
        foreach (var f in Gallery.Pictures) { var b = new Border { Child = Tile(f), Margin = new(4, 4, 4, 8) }; tiles[f] = b; grid.Children.Add(b); }
        var all = Ui.Column(14, plain, spots, head); if (Gallery.Pictures.Count == 0) { var t = look.Text("Choose the folder where you keep wallpapers, or drop pictures here.", faint: true); t.TextAlignment = TextAlignment.Center; t.Margin = new(0, 34, 0, 0); all.Children.Add(t); } else { grid.Margin = new(-7, 10, -7, 0); all.Children.Add(grid); }
        all.Margin = new(24, 20, 24, 24); return all;
    }
    sealed class Owner : Forms.IWin32Window { public IntPtr Handle => window == null ? 0 : new WindowInteropHelper(window).Handle; }

    static ContextMenu Menu(params (string Name, Action Do)[] items)
    {
        var m = new ContextMenu(); foreach (var (name, act) in items) { var i = new MenuItem { Header = name }; i.Click += (_, _) => act(); m.Items.Add(i); }
        return m;
    }
    static Border Ring(UIElement inside, bool on, double radius) => new() { Child = inside, Padding = new(on ? 1 : 3), BorderThickness = new(on ? 2 : 0), BorderBrush = Paint.Brush(S.Accent), CornerRadius = new(radius), Background = Brushes.Transparent };
    static Button Spot(Ink c, bool own)
    {
        bool on = Engine.Colour == c; var box = new Border { Height = 32, CornerRadius = new(8), Background = Paint.Brush(c), BorderBrush = Paint.Brush(S.Border), BorderThickness = new(1) };
        var b = look.Bare(Ring(box, on, 10), $"Plain colour {c.Hex}", () => Engine.Use(c), 10); b.ToolTip = c.Hex; b.Margin = new(0, 0, 0, 4); if (on) AutomationProperties.SetItemStatus(b, "In use");
        b.ContextMenu = own ? Menu(($"Copy {c.Hex}", () => Paint.Put(c.Hex)), ("Remove", () => Store.Update(s => s with { Colours = s.Colours.Where(x => x != c.Hex).ToList() }))) : Menu(($"Copy {c.Hex}", () => Paint.Put(c.Hex))); return b;
    }
    static Button Tile(string file)
    {
        Gallery.Looks.TryGetValue(file, out var i); bool bad = i is { Image: null }, on = string.Equals(Engine.Source, file, StringComparison.OrdinalIgnoreCase); var name = Path.GetFileNameWithoutExtension(file);
        var picture = new Border { Height = 98, CornerRadius = new(8, 8, 0, 0), Background = i?.Image is { } p ? new ImageBrush(p) { Stretch = Stretch.UniformToFill } : Paint.Brush(S.Surface) };
        if (bad) { var t = look.Text("Can’t be read", 13, faint: true); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; picture.Child = t; }
        var strip = new UniformGrid { Rows = 1, Height = 14 };
        if (i?.Theme is { } theme) { var s = Engine.Dark ? theme.Dark : theme.Light; Ink[] all = [s.Background, s.Accent, .. s.Ansi.Skip(1).Take(6), s.Text]; for (int k = 0; k < all.Length; k++) strip.Children.Add(new Border { Background = Paint.Brush(all[k]), CornerRadius = new(0, 0, k == all.Length - 1 ? 8 : 0, k == 0 ? 8 : 0) }); }
        else strip.Children.Add(new Border { Background = Paint.Brush(S.Border), CornerRadius = new(0, 0, 8, 8) });
        var label = look.Text(name, 13); label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis; label.Margin = new(5, 0, 5, 3);
        var b = look.Bare(Ui.Column(6, Ring(Ui.Column(0, picture, strip), on, 11), label), $"Wallpaper {name}", () => Engine.Use(file), 11); b.IsEnabled = !bad; b.VerticalAlignment = VerticalAlignment.Top; if (on) AutomationProperties.SetItemStatus(b, "In use");
        var items = new List<(string, Action)> { ("Take only the colours", () => Store.Update(s => s with { Picture = file })), ("Show in Explorer", () => Host.Reveal(file)) };
        if (Store.State.Added.Contains(file)) items.Add(("Remove from this list", () => Store.Update(s => s with { Added = s.Added.Where(x => x != file).ToList() })));
        b.ContextMenu = Menu([.. items]); return b;
    }
    static void ChoosePicture()
    {
        var d = new Microsoft.Win32.OpenFileDialog { RestoreDirectory = true, Filter = Shelf.Filter, Title = "Take only the colours. Your wallpaper stays as it is" }; if (d.ShowDialog(window) == true) Store.Update(s => s with { Picture = d.FileName });
    }

    // MARK: the right side

    static FrameworkElement Controls()
    {
        var s = Store.State; var all = new StackPanel(); void Add(UIElement e, double gap) { if (e is FrameworkElement f) f.Margin = new(0, gap, 0, 0); all.Children.Add(e); }
        TextBlock Red(string t) { var x = look.Text(t, 13); x.Foreground = Paint.Brush(S.Ansi[1]); return x; }
        bool only = s.Picture != null && Host.CustomData == null;
        var title = look.Text(Engine.Theme!.Name, 24, bold: true); title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis; Add(title, 0);
        Add(look.Text(only ? "Only the colours. Your wallpaper is another one." : "Wallpaper and colours", faint: true), 2);
        if (only) { var b = look.Button("Follow the wallpaper", () => Store.Update(x => x with { Picture = null })); b.HorizontalAlignment = HorizontalAlignment.Left; Add(b, 12); }
        if (Engine.CanRestore) { var b = look.Button("Put my wallpaper back", Engine.Restore); b.ToolTip = "The one you had before you chose one here"; b.HorizontalAlignment = HorizontalAlignment.Left; b.IsEnabled = !Engine.Working; Add(b, 12); }
        if (Engine.Problem is { } p) Add(Red(p), 12);
        var three = new UniformGrid { Rows = 1 }; foreach (var a in Enum.GetValues<Appearance>()) three.Children.Add(look.Choice(a.ToString(), "appearance", s.Appearance == a, () => Store.Update(x => x with { Appearance = a })));
        Add(Ui.Between(look.Text("Appearance"), new Border { CornerRadius = new(6), Background = Paint.Brush(S.Text, 0.07), Padding = new(1), Child = three }), 18);
        Add(look.Text("Colour these programs", 14, bold: true), 20);
        foreach (var t in Target.All) Add(Program_(t), 9);
        var code = look.Copy("Copy settings", OwnFile.Editor(S)); code.ToolTip = "Paste it into settings.json, in %APPDATA%\\Code\\User or %APPDATA%\\Cursor\\User"; Add(Ui.Between(look.Text("VS Code and Cursor"), code), 9);

        var end = new StackPanel(); List<(string Id, Native.RECT Bounds)> displays = []; try { displays = Desktop.Displays(); } catch (System.Runtime.InteropServices.COMException) { }
        if (displays.Count > 1 && Host.Env("SNAPSHOT") == null)
        {
            var options = displays.Select((d, i) => (d.Id, $"Display {i + 1} ({d.Bounds.Width} × {d.Bounds.Height})")).Prepend(("", "All displays")).ToList();
            var c = Ui.Pick("Change the wallpaper on", options, displays.Any(d => d.Id == s.Display) ? s.Display! : "", v => Store.Update(x => x with { Display = v == "" ? null : v })); end.Children.Add(Ui.Between(look.Text("Wallpaper on"), c));
        }
        var login = Ui.Between(look.Text("Open when I sign in"), new Switch(S, "Open when I sign in", Startup.On, v => Startup.On = v)); login.Margin = new(0, 10, 0, 0); end.Children.Add(login);
        var grid = new Grid(); grid.RowDefinitions.Add(new()); grid.RowDefinitions.Add(new() { Height = GridLength.Auto }); Grid.SetRow(end, 1); end.Margin = new(26, 0, 26, 24); all.Margin = new(26, 26, 26, 12);
        grid.Children.Add(new ScrollViewer { Content = all, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }); grid.Children.Add(end); return new Border { Background = Paint.Brush(S.Surface), Child = grid };
    }
    static StackPanel Program_(Target t)
    {
        bool on = Store.State.Targets.Contains(t.Id); var turn = new Switch(S, t.Name, on, v => Store.Update(x => x.Target(t.Id, v))); var name = look.Text(t.Name);
        if (!on) return Ui.Column(3, Ui.Between(name, turn));
        bool bad = Engine.Problems.TryGetValue(t.Id, out var trouble), line = t is OwnFile && t.Id != "warp"; var hint = look.Text(trouble ?? Engine.Notes.GetValueOrDefault(t.Id) ?? t.Hint, line && !bad ? 11 : 12, faint: true); if (bad) hint.Foreground = Paint.Brush(S.Ansi[1]); if (line && !bad) hint.FontFamily = new("Cascadia Mono, Consolas");
        return Ui.Column(3, line ? Ui.Between(name, look.Copy("Copy setup line", t.Hint), turn) : Ui.Between(name, turn), hint);
    }
}
