using System.Text;
using System.Text.Json;
using Xunit;
using Tavolozza.Core;

public class TerminalTests
{
    static readonly Theme theme = Theme.Of("t", Extractor.Swatches([new Ink(0x1b2748), new Ink(0xf2ecdc)])), other = Theme.Of("o", Extractor.Swatches([new Ink(0xb0432e)]));
    static readonly string Usual = """
        // My settings
        {
            "$schema": "https://aka.ms/terminal-profiles-schema", // where it comes from
            "defaultProfile": "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}",
            /* fonts, sizes */
            "profiles":
            {
                "defaults":
                {
                    // the big one
                    "font": { "face": "Cascadia Code", "size": 13, },
                    "colorScheme": "One Half Dark", // I like this
                },
                "list": [ { "name": "a, \"b\" // not a comment" } ]
            },
            "schemes":
            [
                {
                    "name": "Mine",
                    "background": "#000000"
                }, // mine
            ],
        }

        """.Replace("\r", "");
    static readonly JsonDocumentOptions loose = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
    static JsonElement Json(string s) => JsonDocument.Parse(s, loose).RootElement;

    static readonly string[] all = [
        Usual, Usual.Replace("\n", "\r\n"), Usual.Replace("    ", "\t"), "{}", "{\n}", "{ \"profiles\": {} }", """{"profiles":{"defaults":{},"list":[]},"schemes":[]}""",
        """{ "profiles": { "defaults": { "colorScheme": { "dark": "A", "light": "B" }, "opacity": 90 } }, "schemes": [ {"name":"A"}, {"name":"B"} ] }""",
        "{\n    \"schemes\": [ // none yet\n    ],\n    \"profiles\": {\n        \"list\": [\n        ]\n    }\n}", "{\n  \"profiles\": { // all\n    \"defaults\": { /* empty */ }\n  }\n}",
        "{ // first,\n\"schemes\": [ {\"name\":\"A\"} // last\n ] }"];
    public static TheoryData<string> Files() => new(all);
    [Theory, MemberData(nameof(Files))] public void AppliedAndTakenOut(string s)
    {
        var a = TerminalText.Apply(s, theme.Dark, true); var j = Json(a);
        Assert.Equal("Tavolozza", j.GetProperty("profiles").GetProperty("defaults").GetProperty("colorScheme").GetString());
        var mine = j.GetProperty("schemes").EnumerateArray().Single(x => x.GetProperty("name").GetString() == "Tavolozza"); Assert.Equal(21, mine.EnumerateObject().Count());
        Assert.Equal(theme.Dark.Background.Hex, mine.GetProperty("background").GetString()); Assert.Equal(theme.Dark.Ansi[5].Hex, mine.GetProperty("purple").GetString()); Assert.Equal(theme.Dark.Ansi[15].Hex, mine.GetProperty("brightWhite").GetString());
        // Everything that was there still is, line by line, apart from the choice.
        foreach (var part in s.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("//") || l.Contains("face") || l.Contains("not a comment"))) Assert.Contains(part, a);
        var again = TerminalText.Apply(a, other.Light, true); Assert.Equal(TerminalText.Apply(s, other.Light, true).Length, again.Length); Assert.Single(Json(again).GetProperty("schemes").EnumerateArray(), x => x.GetProperty("name").GetString() == "Tavolozza");
        var back = TerminalText.Remove(a, TerminalText.Choice(s)); Assert.DoesNotContain("Tavolozza", back); Json(back);
        if (s.Contains("\"schemes\"") && s.Contains("colorScheme")) Assert.Equal(s, back); // letter for letter
    }
    [Fact] public void ItLooksHandMade() => Assert.Contains("""
            "schemes":
            [
                {
                    "name": "Tavolozza",
        """.Replace("\r", ""), TerminalText.Apply(Usual, theme.Dark, true));
    [Fact] public void OddFilesAreRefused()
    {
        foreach (var bad in new[] { "", "[]", "{", "{\"a\":}", "{\"a\":1 \"b\":2}", "{'a':1}", "{\"a\":tru}", "{} x", "{\"a\":\"x}", "/* {}", "{\"profiles\":[]}", "{\"schemes\":{}}", "{,}", new string('[', 5000) })
            Assert.Throws<FormatException>(() => TerminalText.Apply(bad, theme.Dark, true));
    }

    static (Places P, string Data, string File) Setup(string text, bool mark = false, bool store = true)
    {
        var d = Directory.CreateTempSubdirectory().FullName; var p = Places.Inside(Path.Combine(d, "home"));
        var f = store ? Path.Combine(p.Local, "Packages", "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "LocalState", "settings.json") : Path.Combine(p.Local, "Microsoft", "Windows Terminal", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, text, new UTF8Encoding(mark)); return (p, d, f);
    }
    static readonly TerminalTarget target = new();
    [Theory, InlineData(true, true), InlineData(false, false)] public void SwitchingOffPutsEveryByteBack(bool mark, bool store)
    {
        foreach (var s in all)
        {
            var (p, d, f) = Setup(s, mark, store); var before = File.ReadAllBytes(f);
            Assert.True(target.Write(theme.Dark, p, d)); Assert.False(target.Write(theme.Dark, p, d)); Assert.True(target.Write(other.Light, p, d)); Assert.Null(target.Note(p, d));
            Assert.Equal(mark, File.ReadAllBytes(f)[0] == 0xef); Assert.Equal(before, File.ReadAllBytes(Directory.GetFiles(Path.Combine(d, "Before"), "*-settings.json").Single()));
            target.Remove(p, d); Assert.Equal(before, File.ReadAllBytes(f)); target.Remove(p, d); Assert.Equal(before, File.ReadAllBytes(f));
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(f)!));
        }
    }
    [Fact] public void WhatTheUserWritesInBetweenStays()
    {
        var (p, d, f) = Setup(Usual); target.Write(theme.Dark, p, d);
        File.WriteAllText(f, File.ReadAllText(f).Replace("\"size\": 13", "\"size\": 15")); target.Write(other.Dark, p, d); Assert.Contains("\"size\": 15", File.ReadAllText(f)); Assert.Contains(other.Dark.Background.Hex, File.ReadAllText(f));
        target.Remove(p, d); Assert.Equal(Usual.Replace("\"size\": 13", "\"size\": 15"), File.ReadAllText(f));
        // Changed right before it is switched off.
        target.Write(theme.Dark, p, d); File.WriteAllText(f, "// new\n" + File.ReadAllText(f)); target.Remove(p, d); Assert.Equal("// new\n" + Usual.Replace("\"size\": 13", "\"size\": 15"), File.ReadAllText(f));
    }
    [Fact] public void AnotherChoiceOfTheUserStays()
    {
        var (p, d, f) = Setup(Usual); target.Write(theme.Dark, p, d); File.WriteAllText(f, File.ReadAllText(f).Replace("\"colorScheme\": \"Tavolozza\"", "\"colorScheme\": \"Mine\""));
        target.Write(other.Dark, p, d); target.Write(theme.Light, p, d); Assert.Equal("\"Mine\"", TerminalText.Choice(File.ReadAllText(f))); Assert.Contains(theme.Light.Background.Hex, File.ReadAllText(f)); Assert.NotNull(target.Note(p, d));
        target.Remove(p, d); Assert.Equal(Usual.Replace("One Half Dark", "Mine"), File.ReadAllText(f));
    }
    [Fact] public void TroubleIsToldAndNothingChanges()
    {
        var d = Directory.CreateTempSubdirectory().FullName; Assert.Contains("Open it once", Assert.Throws<Trouble>(() => target.Write(theme.Dark, Places.Inside(d), d)).Message); target.Remove(Places.Inside(d), d);
        var (p, e, f) = Setup("{ oops"); Assert.Contains("left alone", Assert.Throws<Trouble>(() => target.Write(theme.Dark, p, e)).Message); Assert.Equal("{ oops", File.ReadAllText(f)); target.Remove(p, e);
        File.WriteAllText(f, Usual); target.Write(theme.Dark, p, e); File.WriteAllText(f, "{ oops"); Assert.Contains("from before is in", Assert.Throws<Trouble>(() => target.Remove(p, e)).Message); Assert.Equal("{ oops", File.ReadAllText(f));
        File.Delete(f); target.Remove(p, e); Assert.False(File.Exists(f));
    }
}
