namespace Tavolozza.Core;

public enum Appearance { System, Dark, Light }

/// What the app remembers. A key that is missing from the file keeps its default.
public sealed record AppState
{
    /// Takes the colours from this picture and leaves the desktop alone. null follows the wallpaper.
    public string? Picture { get; init; }
    public Appearance Appearance { get; init; }
    /// Ids of the programs that get the colours. None, until someone asks for it.
    public List<string> Targets { get; init; } = [];
    /// Where the gallery looks for wallpapers. null is Pictures\Wallpapers.
    public string? Folder { get; init; }
    /// Pictures and plain colours that were added by hand.
    public List<string> Added { get; init; } = [];
    public List<string> Colours { get; init; } = [];
    /// The display that gets the wallpaper and gives the colours. null is all of them, with the colours of the main one.
    public string? Display { get; init; }

    public AppState Target(string id, bool on) { var l = Targets.Where(t => t != id).ToList(); if (on) l.Add(id); return this with { Targets = l }; }
    public AppState Add(IEnumerable<string> files) => this with { Added = Added.Concat(files.Where(Shelf.Takes)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() };
}
