using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Kit;
using Tavolozza.Core;

namespace Tavolozza;

/// The wallpaper of Windows: reads it, changes it and puts the user's own back. How a picture fits is never changed.
static class Desktop
{
    /// Told to a running Tavolozza after the command changed the wallpaper.
    public const string Changed = "app.tavolozza.wallpaper";
    sealed class Service : IDisposable
    {
        public readonly Native.IDesktopWallpaper It = (Native.IDesktopWallpaper)new Native.DesktopWallpaperClass();
        public void Dispose() => Marshal.ReleaseComObject(It);
    }
    /// The displays that are on: what Windows calls them, and where they are.
    public static List<(string Id, Native.RECT Bounds)> Displays() { using var s = new Service(); return Displays(s.It); }
    static List<(string Id, Native.RECT Bounds)> Displays(Native.IDesktopWallpaper w)
    {
        var l = new List<(string, Native.RECT)>();
        for (uint i = 0, n = w.GetMonitorDevicePathCount(); i < n; i++)
            if (w.GetMonitorDevicePathAt(i) is { Length: > 0 } id && w.GetMonitorRECT(id, out var r) == 0 && r.Width > 0) l.Add((id, r));
        return l;
    }
    public static Look Read() { using var s = new Service(); return Read(s.It); }
    static Look Read(Native.IDesktopWallpaper w)
    {
        var walls = Displays(w).Select(d => new Wall(d.Id, w.GetWallpaper(d.Id) ?? "")).ToList(); if (walls.Count == 0) walls.Add(new("", w.GetWallpaper(null) ?? ""));
        var look = new Look { Colour = w.GetBackgroundColor(), Walls = walls }; if ((w.GetStatus() & 2) == 0) return look;
        try
        {
            var a = w.GetSlideshow(); var files = Enumerable.Range(0, (int)a.GetCount()).Select(i => a.GetItemAt((uint)i).GetDisplayName(0x80058000 /* a path */)).ToList();
            w.GetSlideshowOptions(out var o, out var t); return files.Count == 0 ? look : look with { Slides = files, SlideOptions = o, SlideTime = t };
        }
        catch (Exception e) when (e is COMException or ArgumentException) { Host.Log($"slide show: {e.Message}"); return look; }
    }
    /// What gives the colours: the picture on that display or on the main one, or the plain background colour.
    public static (string? File, Ink Colour) Source(string? display)
    {
        using var s = new Service(); var all = Displays(s.It); var one = all.FirstOrDefault(d => d.Id == display); if (one.Id == null) one = all.FirstOrDefault(d => d.Bounds is { Left: 0, Top: 0 });
        var file = s.It.GetWallpaper(one.Id ?? (all.Count > 0 ? all[0].Id : null)); var c = s.It.GetBackgroundColor(); // blue, green, red
        if (file is { Length: > 0 } && !File.Exists(file) && File.Exists(Transcoded)) file = Transcoded; // the original is gone, Windows shows its own copy
        return (string.IsNullOrEmpty(file) ? null : file, new Ink((c & 255) << 16 | (c & 0xff00) | c >> 16 & 255));
    }
    static string Transcoded => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Themes", "TranscodedWallpaper");

    /// Puts a picture on one display, or on all. A plain colour also becomes the background colour, for fits that leave a border.
    public static void Show(string file, Ink? colour, string? display, string data)
    {
        using var s = new Service(); var w = s.It; var now = Read(w); var last = Before.Load(data);
        var old = Keep(Before.Remember(last, now), data); new Before { Old = old, Ours = last?.Ours ?? new Look { Colour = now.Colour } }.Save(data);
        if (display != null && Displays(w).All(d => d.Id != display)) display = null;
        uint back = colour is { } c ? (uint)(c.B << 16 | c.G << 8 | c.R) : old.Colour; if (back != now.Colour) w.SetBackgroundColor(back);
        w.SetWallpaper(display, file);
        // On the other displays nothing changed: only what we put there, now or before, is ours.
        var ours = now.Walls.Where(x => display == null || x.Id == display).Select(x => new Wall(x.Id, file)).ToList(); ours.AddRange(last?.Ours.Walls.Where(o => ours.All(x => x.Id != o.Id)) ?? []);
        new Before { Old = old, Ours = new Look { Colour = back, Walls = ours } }.Save(data);
        Settle(w, l => l.Walls.All(x => (display != null && x.Id != display) || Same(x.Path, file)));
    }
    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    /// Windows says yes at once and changes the wallpaper a little later.
    static void Settle(Native.IDesktopWallpaper w, Func<Look, bool> done) { for (int i = 0; i < 80 && !done(Read(w)); i++) System.Threading.Thread.Sleep(50); }
    /// Copies the pictures, because Windows deletes some of them, such as those of Spotlight.
    static Look Keep(Look l, string data)
    {
        var folder = Path.Combine(data, "Before"); Directory.CreateDirectory(folder);
        var walls = l.Walls.Select(w =>
        {
            if (w.Path == "" || (w.Copy != null && File.Exists(w.Copy))) return w;
            var from = File.Exists(w.Path) ? w.Path : l.Walls.All(x => x.Path == w.Path) ? Transcoded : ""; if (!File.Exists(from)) return w;
            var ext = Path.GetExtension(from); var to = Path.Combine(folder, "wallpaper-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(w.Path)))[..12].ToLowerInvariant() + (ext == "" ? ".jpg" : ext));
            try { File.Copy(from, to, true); File.SetAttributes(to, FileAttributes.Normal); return w with { Copy = to }; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Host.Log($"no copy of the wallpaper: {e.Message}"); return w; }
        }).ToList();
        foreach (var f in Directory.GetFiles(folder, "wallpaper-*")) if (walls.All(w => w.Copy != f)) try { File.Delete(f); } catch (IOException) { }
        return l with { Walls = walls };
    }
    public static bool CanRestore(string data) => Before.Load(data) is { } b && b.Shows(Read());
    /// Puts back what the user had before Tavolozza changed it.
    public static void Restore(string data)
    {
        if (Before.Load(data) is not { } b) return;
        // What the user has changed on one display since then stays.
        using var s = new Service(); var w = s.It; var old = Before.Remember(b, Read(w)); if (w.GetBackgroundColor() != old.Colour) w.SetBackgroundColor(old.Colour);
        var slides = old.Slides?.Where(f => File.Exists(f) || Directory.Exists(f)).ToList();
        if (slides is { Count: > 0 }) { Slides(w, slides); w.SetSlideshowOptions(old.SlideOptions, old.SlideTime); }
        else
        {
            var walls = old.Walls.Select(x => (x.Id, File: x.Path == "" || File.Exists(x.Path) ? x.Path : x.Copy)).Where(x => x.File != null).ToList();
            if (walls.Count == 0) throw new Trouble("Your wallpaper from before is no longer there.");
            if (walls.All(x => x.File == walls[0].File)) { if (walls[0].File == "") Clear(); else w.SetWallpaper(null, walls[0].File!); }
            else foreach (var (id, file) in walls) try { w.SetWallpaper(id, file!); } catch (Exception e) when (e is COMException or ArgumentException) { Host.Log($"{id}: {e.Message}"); } // that display may be gone
            Settle(w, l => l.Walls.All(x => walls.All(o => o.Id != x.Id || Same(o.File!, x.Path))));
        }
        Before.Forget(data);
    }
    static void Clear() { if (!Native.SystemParametersInfo(Native.SPI_SETDESKWALLPAPER, 0, "", 3)) throw new Trouble("Windows did not take the plain background back."); }
    static void Slides(Native.IDesktopWallpaper w, List<string> files)
    {
        var lists = files.Select(f => { Native.SHParseDisplayName(f, 0, out var p, 0, out _); return p; }).ToArray();
        try { Native.SHCreateShellItemArrayFromIDLists((uint)lists.Length, lists, out var a); w.SetSlideshow(a); } finally { foreach (var p in lists) Marshal.FreeCoTaskMem(p); }
    }
}
