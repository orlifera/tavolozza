using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Kit;
using Tavolozza.Core;
using Theme = Tavolozza.Core.Theme;

namespace Tavolozza;

/// Follows the wallpaper, makes the theme and hands it to the programs that were switched on.
sealed class Engine
{
    /// Told to other apps after palette.json changed.
    public const string Changed = "app.tavolozza.palette";
    /// A development copy may change the real desktop only with TAVOLOZZA_DESKTOP=1.
    static bool Real => Host.CustomData == null || Host.Env("DESKTOP") != null;

    readonly Store<AppState> store; readonly string data = Host.DataFolder;
    public Theme? Theme { get; private set; }
    public BitmapSource? Picture { get; private set; }
    public string? Problem { get; private set; }
    /// The file the colours come from.
    public string? Source { get; private set; }
    /// The plain colour in use, chosen here or in Settings.
    public Ink? Colour { get; private set; }
    /// True while Windows is changing the wallpaper.
    public bool Working { get; private set; }
    public bool CanRestore { get; private set; }
    /// By target id.
    public readonly Dictionary<string, string> Problems = [], Notes = [];
    public event Action? Updated;
    (string Key, DateTime Date)? seen; Action? next; bool dark;

    public Engine(Store<AppState> store) => this.store = store;
    public static Places Places => Host.CustomData is { } d ? Places.Inside(Path.Combine(Path.GetFullPath(d), "home"))
        : new(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    public bool Dark => store.State.Appearance switch { Appearance.Dark => true, Appearance.Light => false, _ => Kit.Theme.Dark };
    public Scheme? Scheme => Theme is { } t ? Dark ? t.Dark : t.Light : null;

    public void Start()
    {
        dark = Dark; Check();
        store.Changed += () => { dark = Dark; Check(); Apply(); Updated?.Invoke(); };
        // Spotlight and slide shows change the picture without telling anyone.
        Host.Every(15, () => Check());
        Messages.Watch((IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) => { if (m == Native.WM_SETTINGCHANGE) Soon(); return IntPtr.Zero; });
        Messages.On(Desktop.Changed, () => { if (Host.CustomData == null) { store.Update(s => s with { Picture = null }); Check(); } });
    }
    System.Windows.Threading.DispatcherTimer? soon;
    /// Windows tells of one change several times.
    void Soon()
    {
        soon ??= new() { Interval = TimeSpan.FromSeconds(0.4) }; soon.Tick -= Heard; soon.Tick += Heard; soon.Stop(); soon.Start();
    }
    void Heard(object? s, EventArgs e) { soon!.Stop(); Check(); if (dark != Dark) { dark = Dark; Apply(); Updated?.Invoke(); } }

    /// Makes this the wallpaper. The colours follow.
    public void Use(string file)
    {
        if (!Real) { store.Update(s => s with { Picture = file }); return; } // a development copy leaves the desktop alone
        var display = store.State.Display; Change(() => Desktop.Show(file, Plain.Colour(file, data), display, data));
    }
    public void Use(Ink c) { try { Use(Plain.File(c, data)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Problem = e.Message; Updated?.Invoke(); } }
    public void Restore() { if (Real) Change(() => Desktop.Restore(data)); }

    /// Windows can take a second, so it happens in the background. Of several clicks the last one counts.
    async void Change(Action work)
    {
        next = work; if (Working) return; Working = true; string? trouble = null; Updated?.Invoke();
        while (next is { } n)
        {
            next = null; trouble = null;
            try { await Task.Run(n); } catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or Trouble or ArgumentException) { trouble = e is COMException ? $"Windows did not change the wallpaper: {e.Message}" : e.Message; Host.Log(e.ToString()); }
        }
        Working = false; if (trouble == null) store.Update(s => s with { Picture = null });
        Check(); if (trouble != null) Problem = trouble; Updated?.Invoke();
    }

    /// Reads the picture again if it is another one than last time.
    public void Check(bool force = false)
    {
        string? file = store.State.Picture; Ink colour = default;
        try { if (file == null) (file, colour) = Desktop.Source(store.State.Display); bool r = Real && Desktop.CanRestore(data); if (r != CanRestore) { CanRestore = r; Updated?.Invoke(); } }
        catch (Exception e) when (e is COMException or ArgumentException) { if (file == null) { Host.Log($"wallpaper: {e.Message}"); return; } } // Explorer is starting
        var date = file == null ? default : File.GetLastWriteTimeUtc(file); var key = file ?? colour.Hex;
        if (!force && seen == (key, date)) return;
        seen = (key, date); Source = file == null ? null : Path.GetFullPath(file); Colour = file == null ? colour : Plain.Colour(file, data);
        try
        {
            if (file == null) { Picture = null; Theme = Theme.Of(colour.Hex, Extractor.Swatches([colour])); }
            else { var p = Pictures.Load(file, 1600); Theme = Theme.Of(Plain.Name(file, data), Pictures.Swatches(p)); Picture = p; }
            Problem = null; Publish(); Apply();
        }
        catch (Trouble) { Problem = "Windows cannot read this wallpaper as a picture, so its colours are not known. Choose a picture or a plain colour below."; }
        Updated?.Invoke();
    }
    /// The file that other apps read, and a message to those that are running.
    void Publish()
    {
        try { Files.Write(Path.Combine(data, "palette.json"), Theme!.ToJson() + "\n"); if (Host.CustomData == null) Messages.Post(Changed); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Problem = e.Message; Host.Log($"palette.json: {e.Message}"); }
    }
    void Apply()
    {
        if (Scheme is not { } s) return; var places = Places;
        foreach (var t in Target.All)
        {
            Problems.Remove(t.Id); Notes.Remove(t.Id);
            try { if (store.State.Targets.Contains(t.Id)) { if (t.Write(s, places, data)) Host.Log($"{t.Id} written"); if (t.Note(places, data) is { } n) Notes[t.Id] = n; } else t.Remove(places, data); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or Trouble) { Problems[t.Id] = e.Message; Host.Log($"{t.Id}: {e.Message}"); }
        }
    }
}

/// The gallery: small pictures and their themes, read in the background.
sealed class Gallery(Store<AppState> store)
{
    public sealed record Item(BitmapSource? Image, Theme? Theme, DateTime Date);
    public List<string> Pictures { get; private set; } = [];
    public readonly Dictionary<string, Item> Looks = new(StringComparer.OrdinalIgnoreCase);
    public event Action? Changed; public event Action<string>? Loaded;
    CancellationTokenSource? work;

    static readonly string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Wallpapers"), windows = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Web", "Wallpaper");
    /// The folder in use. Without a choice, Pictures\Wallpapers if there is one, or else the pictures that come with Windows.
    public string Folder => store.State.Folder ?? (Directory.Exists(own) ? own : windows);

    public void Refresh(bool wait = false)
    {
        var folder = Folder; List<string> now; try { now = Shelf.Pictures(folder, store.State.Added, deep: folder == windows); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { now = []; Host.Log($"gallery: {e.Message}"); }
        if (!now.SequenceEqual(Pictures)) { Pictures = now; Changed?.Invoke(); }
        work?.Cancel(); var stop = work = new();
        var todo = now.Where(f => !Looks.TryGetValue(f, out var o) || o.Date != File.GetLastWriteTimeUtc(f)).ToList();
        if (wait) { foreach (var f in todo) Looks[f] = Read(f); return; }
        Task.Run(() =>
        {
            foreach (var f in todo) { if (stop.IsCancellationRequested) return; var i = Read(f); Application.Current?.Dispatcher.BeginInvoke(() => { Looks[f] = i; Loaded?.Invoke(f); }); }
        });
    }
    static Item Read(string f)
    {
        var date = File.GetLastWriteTimeUtc(f);
        try { var p = Tavolozza.Pictures.Load(f, 440); return new(p, Theme.Of(Path.GetFileNameWithoutExtension(f), Tavolozza.Pictures.Swatches(p)), date); } catch (Trouble) { return new(null, null, date); }
    }
}
