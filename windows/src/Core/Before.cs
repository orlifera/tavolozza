using System.Text.Json;

namespace Tavolozza.Core;

/// What one display shows. An empty path is the plain background colour. Copy is ours, in case the picture disappears.
public sealed record Wall(string Id, string Path, string? Copy = null);
/// The desktop at one moment. Slides are the pictures or the folder of a slide show, if one is running.
public sealed record Look
{
    public uint Colour { get; init; }
    public List<Wall> Walls { get; init; } = [];
    public List<string>? Slides { get; init; }
    public int SlideOptions { get; init; }
    public uint SlideTime { get; init; }
}

/// The user's own wallpaper from before Tavolozza changed it, in wallpaper-before.json. Ours is what Tavolozza put there last.
public sealed record Before
{
    public required Look Old { get; init; }
    public required Look Ours { get; init; }

    /// What to remember when the desktop is about to change: anything that is not ours was chosen by the user.
    public static Look Remember(Before? b, Look now)
    {
        if (b == null || now.Slides != null) return now;
        var walls = now.Walls.Select(w => Mine(b, w) ? b.Old.Walls.FirstOrDefault(o => o.Id == w.Id) ?? w : w).ToList();
        // While all of it is still ours, so is the slide show it replaced.
        bool all = now.Walls.All(w => Mine(b, w));
        return now with { Walls = walls, Colour = now.Colour == b.Ours.Colour ? b.Old.Colour : now.Colour, Slides = all ? b.Old.Slides : null, SlideOptions = b.Old.SlideOptions, SlideTime = b.Old.SlideTime };
    }
    static bool Mine(Before b, Wall w) => b.Ours.Walls.Any(o => o.Id == w.Id && string.Equals(o.Path, w.Path, StringComparison.OrdinalIgnoreCase));
    /// Whether any of it is still on the desktop, so that there is something to put back.
    public bool Shows(Look now) => now.Walls.Any(w => Mine(this, w));

    static string File(string data) => Path.Combine(data, "wallpaper-before.json");
    public static Before? Load(string data)
    {
        try { return JsonSerializer.Deserialize<Before>(System.IO.File.ReadAllText(File(data)), Store<AppState>.Json); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
    public void Save(string data) { Directory.CreateDirectory(data); Files.Write(File(data), JsonSerializer.Serialize(this, Store<AppState>.Json)); }
    public static void Forget(string data) { if (System.IO.File.Exists(File(data))) System.IO.File.Delete(File(data)); }
}
