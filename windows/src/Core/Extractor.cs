namespace Tavolozza.Core;

/// A colour of the picture and how much of the picture it covers, from 0 to 1.
public readonly record struct Swatch(Lab Color, double Weight);

public static class Extractor
{
    /// The longest side of the small copy that the colours are taken from.
    public const int Size = 112;
    /// From pixels in the order blue, green, red, alpha. Those that are see-through do not count.
    public static List<Swatch> Swatches(byte[] bgra)
    {
        var l = new List<Ink>(bgra.Length / 4);
        for (int k = 0; k + 3 < bgra.Length; k += 4) if (bgra[k + 3] >= 200) l.Add(new Ink((uint)(bgra[k + 2] << 16 | bgra[k + 1] << 8 | bgra[k])));
        return Swatches(l);
    }
    /// Groups the pixels into at most `count` colours, the largest first. No chance is involved: a picture always gives the same colours.
    public static List<Swatch> Swatches(IReadOnlyList<Ink> pixels, int count = 9)
    {
        if (pixels.Count == 0) return [];
        var known = new Dictionary<uint, Lab>(); var points = new Lab[pixels.Count];
        for (int i = 0; i < points.Length; i++) { var p = pixels[i]; if (!known.TryGetValue(p.Rgb, out var v)) known[p.Rgb] = v = new Lab(p); points[i] = v; }
        double n = points.Length; var mean = new Lab(0, 0, 0);
        foreach (var p in points) { mean.L += p.L / n; mean.A += p.A / n; mean.B += p.B / n; }
        var centres = new List<Lab> { mean };
        // Start from colours that are far apart, so that a small bright spot gets a group too.
        var nearest = points.Select(p => p.Distance(mean)).ToArray();
        while (centres.Count < count)
        {
            int far = 0; for (int i = 1; i < nearest.Length; i++) if (nearest[i] > nearest[far]) far = i;
            if (!(nearest[far] > 0.0009)) break;
            centres.Add(points[far]); for (int i = 0; i < points.Length; i++) nearest[i] = Math.Min(nearest[i], points[i].Distance(points[far]));
        }
        var sizes = new int[centres.Count];
        for (int round = 0; round < 14; round++)
        {
            var sum = new Lab[centres.Count]; Array.Clear(sizes);
            foreach (var p in points)
            {
                int best = 0; double d = double.PositiveInfinity;
                for (int i = 0; i < centres.Count; i++) { var x = p.Distance(centres[i]); if (x < d) { d = x; best = i; } }
                sum[best].L += p.L; sum[best].A += p.A; sum[best].B += p.B; sizes[best]++;
            }
            for (int i = 0; i < centres.Count; i++) if (sizes[i] > 0) { double k = sizes[i]; centres[i] = new Lab(sum[i].L / k, sum[i].A / k, sum[i].B / k); }
        }
        return Enumerable.Range(0, centres.Count).Where(i => sizes[i] > 0).Select(i => new Swatch(centres[i], sizes[i] / n)).OrderByDescending(s => s.Weight).ToList();
    }
}
