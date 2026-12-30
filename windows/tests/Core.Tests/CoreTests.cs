using System.Text.Json;
using Xunit;
using Tavolozza.Core;

public class CoreTests
{
    static Theme Of(params (uint, int)[] c) => Theme.Of("t", Extractor.Swatches(c.SelectMany(x => Enumerable.Repeat(new Ink(x.Item1), x.Item2)).ToList()));
    static readonly (uint, int)[][] samples = [
        [(0x1b2748, 600), (0xf2ecdc, 300), (0x9cc3dd, 100)], [(0xb0432e, 500), (0x5f8fd0, 400), (0xf0ecd5, 100)],
        [(0x000000, 100)], [(0xffffff, 100)], [(0x808080, 100)], [(0xffff00, 100)], [(0x0000ff, 100)], [(0x00ff00, 50), (0xff00ff, 50)]];
    static string Temporary() => Directory.CreateTempSubdirectory().FullName;
    static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", name));

    /// mac-themes.json was written by the Mac app's own code. The pixels are runs of a colour, such as "1b2748*600".
    [Fact] public void ThemesEqualTheMacs()
    {
        using var d = JsonDocument.Parse(Fixture("mac-themes.json")); int n = 0;
        foreach (var c in d.RootElement.EnumerateArray())
        {
            var text = c.GetProperty("pixels").GetString()!;
            var s = Extractor.Swatches(text.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(r => Enumerable.Repeat(Ink.Parse(r[..6])!.Value, int.Parse(r[7..]))).ToList());
            var want = c.GetProperty("swatches").EnumerateArray().Select(x => x.EnumerateArray().Select(y => y.GetDouble()).ToArray()).ToArray();
            Assert.Equal(want.Length, s.Count);
            for (int i = 0; i < want.Length; i++) foreach (var (a, b) in want[i].Zip([s[i].Color.L, s[i].Color.A, s[i].Color.B, s[i].Weight])) Assert.Equal(a, b, 1e-9);
            var name = c.GetProperty("theme").GetProperty("name").GetString()!;
            Assert.Equal(Theme.Parse(c.GetProperty("theme").GetRawText()).ToJson(), Theme.Of(name, s).ToJson()); n++;
        }
        Assert.Equal(221, n);
    }
    [Fact] public void ThePaletteFileHasTheMacsShape()
    {
        var file = Fixture("palette.json"); var t = Theme.Parse(file);
        Assert.Equal("#caac7f", t.Dark.Accent.Hex); Assert.Equal(16, t.Light.Ansi.Count); Assert.Equal("great-wave", t.Name); Assert.Equal(1, t.Version);
        static string Tight(string s) => string.Concat(s.Where(c => !char.IsWhiteSpace(c))); Assert.Equal(Tight(file), Tight(t.ToJson())); // the order of the keys too
        Assert.ThrowsAny<JsonException>(() => Theme.Parse(file.Replace("#caac7f", "red"))); Assert.ThrowsAny<JsonException>(() => Theme.Parse("{}"));
    }
    [Fact] public void FilesEqualTheMacs()
    {
        var mac = JsonSerializer.Deserialize<Dictionary<string, string>>(Fixture("mac-files.json"))!; var t = Of(samples[0]);
        foreach (var id in new[] { "alacritty", "warp" }) { var f = OwnFile.All.Single(x => x.Id == id); Assert.Equal(mac[id], f.Render(t.Dark)); Assert.Equal(mac[id + "-light"], f.Render(t.Light)); }
        Assert.Equal(mac["editor"], OwnFile.Editor(t.Dark));
        string Colours(string s) => s[s.IndexOf("--color=")..].TrimEnd('\n', '"'); Assert.Equal(Colours(mac["fzf"]), Colours(OwnFile.All.Single(x => x.Id == "fzf").Render(t.Dark)));
    }
    [Fact] public void ColoursSurviveTheRoundTrip()
    {
        foreach (uint v in new uint[] { 0x000000, 0xffffff, 0x1b2748, 0xb0432e, 0x7fb08f, 0x00ff00 })
        {
            var l = new Lab(new Ink(v)); foreach (var (a, b) in new Lch(l.L, l.Chroma, l.Hue).Ink.Channels.Zip(new Ink(v).Channels)) Assert.Equal(a, b, 0.012);
        }
        Assert.Equal(21, new Ink(0).Contrast(new Ink(0xffffff)), 0.01);
    }
    [Fact] public void SwatchesAreStableAndKeepSmallSpots()
    {
        var p = Enumerable.Repeat(new Ink(0x1b2748), 980).Concat(Enumerable.Repeat(new Ink(0xd96b5c), 20)).ToList(); var s = Extractor.Swatches(p);
        Assert.Equal(s, Extractor.Swatches(p)); Assert.Equal(2, s.Count); Assert.Equal(1, s.Sum(x => x.Weight), 0.0001); Assert.Equal(0.98, s[0].Weight, 0.0001); Assert.Empty(Extractor.Swatches(new List<Ink>()));
        Assert.Equal(new Lab(new Ink(0x102030)).L, Extractor.Swatches([0x30, 0x20, 0x10, 255, 1, 2, 3, 10]).Single().Color.L, 1e-9); // blue first, and see-through pixels do not count
    }
    static void Readable(Theme t, string w)
    {
        foreach (var s in new[] { t.Dark, t.Light })
        {
            Assert.Equal(16, s.Ansi.Count); Assert.True(s.Text.Contrast(s.Background) >= 7, w); Assert.True(s.Subtext.Contrast(s.Background) >= 4.5, w); Assert.True(s.Muted.Contrast(s.Background) >= 3, w);
            Assert.True(s.Accent.Contrast(s.Background) >= 4.5, w); Assert.True(s.OnAccent.Contrast(s.Accent) >= 4.5, w);
            foreach (var k in Enumerable.Range(1, 6).Concat(Enumerable.Range(9, 6))) Assert.True(s.Ansi[k].Contrast(s.Background) >= 4.5, $"{w} {k}");
        }
    }
    [Fact] public void EveryThemeCanBeRead() { for (int i = 0; i < samples.Length; i++) Readable(Of(samples[i]), $"sample {i}"); Readable(Theme.Of("t", []), "no pixels"); }
    [Fact] public void TerminalColoursKeepTheirMeaning()
    {
        foreach (var c in samples) for (int i = 0; i < 6; i++) Assert.True(Math.Abs(Theme.Turn(Theme.Hues[i], new Lab(Of(c).Dark.Ansi[i + 1]).Hue)) < 24);
        Assert.Equal(20, Theme.Turn(350, 10)); Assert.Equal(-20, Theme.Turn(10, 350));
    }
    [Fact] public void TargetsWriteOnlyTheirOwnFiles()
    {
        var home = Temporary(); var p = Places.Inside(home); var s = Of(samples[0]).Dark; Assert.Equal(OwnFile.All.Count, OwnFile.All.Select(t => t.Path(p)).Distinct().Count());
        foreach (var t in OwnFile.All)
        {
            var f = t.Path(p); Assert.Contains("tavolozza", f[home.Length..]); Assert.EndsWith(Path.GetFileName(f), t.Shown);
            Assert.True(t.Write(s, p, home)); Assert.False(t.Write(s, p, home)); t.Remove(p, home); Assert.False(File.Exists(f));
            File.WriteAllText(f, "mine"); Assert.StartsWith("%", Assert.Throws<Trouble>(() => t.Write(s, p, home)).Message); t.Remove(p, home); Assert.Equal("mine", File.ReadAllText(f));
        }
    }
    [Fact] public void EditorSettingsAreValid()
    {
        using var d = JsonDocument.Parse("{" + OwnFile.Editor(Of(samples[1]).Light) + "}"); Assert.Equal(16, d.RootElement.GetProperty("workbench.colorCustomizations").EnumerateObject().Count(x => x.Name.StartsWith("terminal.ansi")));
    }
    [Fact] public void PlainColours()
    {
        var d = Temporary(); Assert.Equal(new Ink(0x1b2748), Ink.Parse("#1b2748")); Assert.Equal(new Ink(0x1b2748), Ink.Parse("1B2748")); foreach (var bad in new[] { "", "#12345", "#gggggg", "1b27481", "+12345" }) Assert.Null(Ink.Parse(bad));
        foreach (var c in Plain.Offered.Select(x => new Ink(x)))
        {
            var f = Plain.File(c, d); Assert.Equal(f, Plain.File(c, d)); Assert.Equal(c, Plain.Colour(f, d)); Assert.Equal(c.Hex, Plain.Name(f, d)); Assert.Equal([0x89, 0x50, 0x4e, 0x47], File.ReadAllBytes(f)[..4]);
            Readable(Theme.Of(c.Hex, Extractor.Swatches([c])), c.Hex);
        }
        Assert.Null(Plain.Colour("/x/1b2748.png", d)); Assert.Equal("1b2748", Plain.Name("/x/1b2748.png", d));
    }
    [Fact] public void TheShelf()
    {
        var d = Temporary(); Directory.CreateDirectory(Path.Combine(d, "in")); foreach (var n in new[] { "b10.jpg", "b2.PNG", "notes.txt", ".hidden.png", "in/a.webp" }) File.WriteAllText(Path.Combine(d, n), "");
        string[] Names(IEnumerable<string> l) => l.Select(f => Path.GetFileName(f)).ToArray();
        Assert.Equal(["b2.PNG", "b10.jpg", "notes.txt"], Names(Shelf.Pictures(d, [Path.Combine(d, "b2.PNG"), "/gone.png", Path.Combine(d, "notes.txt")])));
        Assert.Equal(["a.webp", "b2.PNG", "b10.jpg"], Names(Shelf.Pictures(d, [], deep: true))); Assert.Empty(Shelf.Pictures(null, [])); Assert.Empty(Shelf.Pictures("/no/such", []));
        var s = new AppState().Add(["a.png", "A.PNG", "a.txt"]); Assert.Equal(["a.png"], s.Added); Assert.Equal(["x"], s.Target("x", true).Target("x", true).Targets); Assert.Empty(s.Target("x", true).Target("x", false).Targets);
    }
    [Fact] public void SettingsAreKept()
    {
        var d = Temporary(); int told = 0; var s = new Store<AppState>(d); s.Changed += () => told++;
        s.Update(x => x with { Appearance = Appearance.Dark, Targets = ["warp"] }); s.Update(x => x with { Appearance = Appearance.Dark }); Assert.Equal(1, told);
        Assert.Equal(["warp"], new Store<AppState>(d).State.Targets); Assert.Contains("\"dark\"", File.ReadAllText(Path.Combine(d, "state.json")));
        File.WriteAllText(Path.Combine(d, "state.json"), """{"folder":"x"}"""); Assert.Equal("x", new Store<AppState>(d).State.Folder); Assert.Empty(new Store<AppState>(d).State.Targets);
        var f = Path.Combine(d, "state.json"); File.WriteAllText(f, "oops"); Assert.Null(new Store<AppState>(d).State.Folder); Assert.Equal("oops", File.ReadAllText(f + ".damaged"));
    }
    [Fact] public void ALinkedFileStaysALink()
    {
        var d = Temporary(); string real = Path.Combine(d, "real"), link = Path.Combine(d, "link"); File.WriteAllText(real, "a");
        try { File.CreateSymbolicLink(link, real); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; } // Windows can forbid it
        Files.Write(link, "b"); Assert.NotNull(new FileInfo(link).LinkTarget); Assert.Equal("b", File.ReadAllText(real)); Assert.Equal(2, Directory.GetFiles(d).Length);
    }

    static Wall W(string id, string path, string? copy = null) => new(id, path, copy);
    [Fact] public void TheWallpaperFromBeforeIsRemembered()
    {
        var now = new Look { Colour = 5, Walls = [W("a", "x.jpg"), W("b", "y.jpg")] }; Assert.Same(now, Before.Remember(null, now));
        var b = new Before { Old = now with { Walls = [W("a", "x.jpg", "copy"), W("b", "y.jpg")] }, Ours = new Look { Colour = 9, Walls = [W("a", "t.png"), W("b", "t.png")] } };
        var r = Before.Remember(b, new Look { Colour = 9, Walls = [W("a", "T.png"), W("b", "t.png")] }); Assert.Equal(b.Old.Walls, r.Walls); Assert.Equal(5u, r.Colour); // still ours: the first one counts
        r = Before.Remember(b, new Look { Colour = 7, Walls = [W("a", "new.jpg"), W("b", "t.png"), W("c", "")] }); Assert.Equal([W("a", "new.jpg"), W("b", "y.jpg"), W("c", "")], r.Walls); Assert.Equal(7u, r.Colour); // the user chose another one for one display
        Assert.True(b.Shows(new Look { Walls = [W("a", "z"), W("b", "t.png")] })); Assert.False(b.Shows(now));
        var show = b with { Old = b.Old with { Slides = ["dir"], SlideOptions = 1, SlideTime = 60 } };
        Assert.Equal(["dir"], Before.Remember(show, show.Ours).Slides); Assert.Equal(60u, Before.Remember(show, show.Ours).SlideTime); Assert.Null(Before.Remember(show, now).Slides);
        var running = now with { Slides = ["other"] }; Assert.Same(running, Before.Remember(b, running));
        var d = Temporary(); Assert.Null(Before.Load(d)); show.Save(d); Assert.Equal(show.Old.Walls, Before.Load(d)!.Old.Walls); Assert.Equal(["dir"], Before.Load(d)!.Old.Slides); Before.Forget(d); Assert.Null(Before.Load(d));
        File.WriteAllText(Path.Combine(d, "wallpaper-before.json"), "{}"); Assert.Null(Before.Load(d));
    }
}
