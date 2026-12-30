using System.Text.Json;

namespace Tavolozza.Core;

/// The colours of one appearance. Ansi holds the sixteen terminal colours: eight normal, eight bright.
public sealed record Scheme
{
    // In the order of the alphabet, as the Mac app writes them.
    public required Ink Accent { get; init; }
    public required IReadOnlyList<Ink> Ansi { get; init; }
    public required Ink Background { get; init; }
    public required Ink Border { get; init; }
    public required Ink Muted { get; init; }
    public required Ink OnAccent { get; init; }
    public required Ink Subtext { get; init; }
    public required Ink Surface { get; init; }
    public required Ink Text { get; init; }
}

/// What Tavolozza makes of a picture. It is also the file that other apps read: see docs/palette-file.md.
public sealed record Theme
{
    public required Scheme Dark { get; init; }
    public required Scheme Light { get; init; }
    public required string Name { get; init; }
    public int Version { get; init; } = 1;

    static readonly JsonSerializerOptions json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, NewLine = "\n", Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public string ToJson() => JsonSerializer.Serialize(this, json);
    public static Theme Parse(string s) => JsonSerializer.Deserialize<Theme>(s, json) ?? throw new JsonException("Empty");

    public static Theme Of(string name, IReadOnlyList<Swatch> swatches) => new() { Name = name, Dark = Make(swatches, true), Light = Make(swatches, false) };

    /// Where the terminal colours sit on the wheel: red, green, yellow, blue, magenta, cyan.
    public static readonly double[] Hues = [25, 145, 90, 260, 325, 200];
    /// The way from one hue to another, from -180 to 180 degrees.
    public static double Turn(double from, double to) { var d = (to - from) % 360; return d > 180 ? d - 360 : d < -180 ? d + 360 : d; }

    static Scheme Make(IReadOnlyList<Swatch> s, bool dark)
    {
        var coloured = s.Where(x => x.Color.Chroma > 0.035).ToList();
        // The ground takes the hue of the largest area on its own side of the light.
        var own = s.Where(x => dark ? x.Color.L < 0.55 : x.Color.L > 0.6).Concat(s).ToList();
        var ground = own.Count > 0 ? own[0].Color : new Lab(0.5, 0, 0);
        Lab? star = coloured.Count > 0 ? coloured.MaxBy(Score).Color : null;
        double h = ground.Chroma > 0.008 ? ground.Hue : star?.Hue ?? 260, tint = Math.Min(ground.Chroma, 0.04);
        Lch Grey(double l, double c) => new(l, tint * c, h);

        var background = Grey(dark ? 0.225 : 0.968, dark ? 1 : 0.35).Ink;
        var surface = Grey(dark ? 0.275 : 0.935, dark ? 1 : 0.5).Ink;
        var accent = (star is { } st ? new Lch(dark ? 0.76 : 0.52, Math.Min(0.16, Math.Max(0.07, st.Chroma)), st.Hue) : Grey(dark ? 0.8 : 0.45, 1)).Readable(background, 4.5);
        // Terminal colours lean towards the picture, but red has to stay red.
        double strength = coloured.Count == 0 ? 0.07 : Math.Min(0.145, Math.Max(0.075, coloured.Aggregate(0.0, (a, x) => a + x.Color.Chroma * x.Weight) / coloured.Aggregate(0.0, (a, x) => a + x.Weight) * 1.15));
        IEnumerable<Ink> Six(double lift) => Hues.Select(b =>
        {
            var near = coloured.Select(x => Turn(b, x.Color.Hue)).Where(x => Math.Abs(x) < 40).DefaultIfEmpty(0).MinBy(Math.Abs);
            return new Lch((dark ? 0.75 : 0.51) + lift, strength, b + Math.Max(-16, Math.Min(16, near * 0.6))).Readable(background, 4.5);
        });
        Ink border = Grey(dark ? 0.38 : 0.86, 1).Ink, muted = Grey(0.6, 0.9).Readable(background, 3), subtext = Grey(dark ? 0.78 : 0.44, 0.7).Readable(background, 4.5), text = Grey(dark ? 0.94 : 0.25, 0.4).Readable(background, 7);
        // "Black" and "white" keep their meaning in both appearances.
        Ink[] ansi = dark ? [border, .. Six(0), subtext, muted, .. Six(0.08), text] : [text, .. Six(0), subtext, muted, .. Six(-0.07), border];
        var onAccent = text.Contrast(accent) > background.Contrast(accent) ? text : background;
        return new Scheme { Background = background, Surface = surface, Border = border, Muted = muted, Subtext = subtext, Text = text, Accent = accent, OnAccent = onAccent, Ansi = ansi };
    }
    /// Strong colours win, and a large area helps a little.
    static double Score(Swatch s) => s.Color.Chroma * Math.Pow(s.Weight, 0.3) * (s.Color.L > 0.3 && s.Color.L < 0.9 ? 1 : 0.6);
}
