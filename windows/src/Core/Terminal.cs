using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Tavolozza.Core;

/// The changes to the text of Windows Terminal's settings.json: one colour scheme, and its name as the choice for all profiles.
public static class TerminalText
{
    public const string Name = "Tavolozza";
    static readonly string[] names = ["black", "red", "green", "yellow", "blue", "purple", "cyan", "white", "brightBlack", "brightRed", "brightGreen", "brightYellow", "brightBlue", "brightPurple", "brightCyan", "brightWhite"];

    static Node Root(string s)
    {
        var r = Node.Parse(s); if (r.Kind != '{') throw new FormatException("Not an object");
        if (r["schemes"] is { Kind: not '[' } || r["profiles"] is { Kind: not '{' } || r["profiles"]?["defaults"] is { Kind: not '{' }) throw new FormatException("An older or unknown form");
        return r;
    }
    static Node? Chosen(string s) => Root(s)["profiles"]?["defaults"]?["colorScheme"];
    /// The chosen colour scheme, as it is written in the file. It can also be an object with one for dark and one for light.
    public static string? Choice(string s) => Chosen(s)?.Raw(s);
    public static bool IsChosen(string s) => Chosen(s) is { } n && n.Text(s) == Name;
    static Node? Ours(string s) => Root(s)["schemes"]?.Items.LastOrDefault(n => n.Kind == '{' && n["name"]?.Text(s) == Name);

    public static string Scheme(Scheme c)
    {
        var l = new List<(string, string)> { ("name", Name), ("background", c.Background.Hex), ("foreground", c.Text.Hex), ("cursorColor", c.Accent.Hex), ("selectionBackground", c.Border.Hex) };
        l.AddRange(names.Zip(c.Ansi, (n, i) => (n, i.Hex)));
        return "{\n" + string.Join(",\n", l.Select(x => $"    \"{x.Item1}\": \"{x.Item2}\"")) + "\n}";
    }
    public static string Apply(string s, Scheme c, bool choose)
    {
        while (Ours(s) is { } old) s = Root(s)["schemes"]!.Cut(s, old.Start, old.End);
        var r = Root(s); s = r["schemes"] is { } list ? list.Insert(s, Scheme(c)) : r.Insert(s, "\"schemes\": [\n    " + Scheme(c).Replace("\n", "\n    ") + "\n]");
        if (choose)
        {
            string member = $"\"colorScheme\": \"{Name}\""; r = Root(s); var p = r["profiles"]; var d = p?["defaults"];
            if (d?["colorScheme"] is { } n) s = s[..n.Start] + $"\"{Name}\"" + s[n.End..];
            else if (d != null) s = d.Insert(s, member);
            else if (p != null) s = p.Insert(s, $"\"defaults\": {{\n    {member}\n}}");
            else s = r.Insert(s, $"\"profiles\": {{\n    \"defaults\": {{\n        {member}\n    }}\n}}");
        }
        if (Ours(s) == null || (choose && !IsChosen(s))) throw new FormatException("The change did not work"); // never write what cannot be read again
        return s;
    }
    /// Takes our part out. `old` is the choice from before; another choice that the user made since then stays.
    public static string Remove(string s, string? old)
    {
        while (Ours(s) is { } n) s = Root(s)["schemes"]!.Cut(s, n.Start, n.End);
        if (IsChosen(s))
        {
            var d = Root(s)["profiles"]!["defaults"]!; var m = d.Members.Last(x => x.Key == "colorScheme");
            s = old != null ? s[..m.Value.Start] + old + s[m.Value.End..] : d.Cut(s, m.Start, m.Value.End);
        }
        Root(s); return s;
    }
}

/// Windows Terminal has no file that a program can add colours to and select them with, so its settings are edited.
/// The file from before is kept in the data folder, and switching off puts it back.
public sealed record TerminalTarget() : Target("terminal", "Windows Terminal", "Selected for all profiles. New colours show at once.")
{
    sealed record Record(string Hash, string? Old, bool Choose);
    static readonly UTF8Encoding strict = new(false, true);
    static readonly byte[] bom = [0xef, 0xbb, 0xbf];

    /// From the Store, the preview from the Store, and the one from a zip, Scoop or Chocolatey.
    static IEnumerable<(string Key, string File)> Where(Places p) => new[] {
        ("terminal", Path.Combine(p.Local, "Packages", "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "LocalState", "settings.json")),
        ("terminal-preview", Path.Combine(p.Local, "Packages", "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe", "LocalState", "settings.json")),
        ("terminal-unpackaged", Path.Combine(p.Local, "Microsoft", "Windows Terminal", "settings.json")) };
    static string Copy(string data, string key) => Path.Combine(data, "Before", key + "-settings.json");
    static string Notes(string data, string key) => Path.Combine(data, "Before", key + ".json");
    static Record? Load(string data, string key)
    {
        try { return File.Exists(Copy(data, key)) ? JsonSerializer.Deserialize<Record>(File.ReadAllText(Notes(data, key))) : null; } catch (Exception e) when (e is IOException or JsonException) { return null; }
    }
    static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
    static string Read(byte[] b) => strict.GetString(b.AsSpan().StartsWith(bom) ? b.AsSpan(3) : b);
    static byte[] Bytes(string s, byte[] like) => like.AsSpan().StartsWith(bom) ? [.. bom, .. strict.GetBytes(s)] : strict.GetBytes(s);

    public override bool Write(Scheme c, Places p, string data)
    {
        bool any = false, changed = false;
        foreach (var (key, file) in Where(p)) if (File.Exists(file)) { any = true; changed |= Careful(data, key, () => One(key, file, c, data)); }
        return any ? changed : throw new Trouble("Windows Terminal has no settings yet. Open it once, then switch this off and on.");
    }
    static T Careful<T>(string data, string key, Func<T> work)
    {
        try { return work(); }
        catch (Exception e) when (e is FormatException or DecoderFallbackException) { throw new Trouble("Windows Terminal's settings.json could not be understood, so it was left alone." + (File.Exists(Copy(data, key)) ? $" The one from before is in {Copy(data, key)}" : "")); }
    }
    static bool One(string key, string file, Scheme c, string data)
    {
        var now = File.ReadAllBytes(file); var text = Read(now); var r = Load(data, key); bool choose = true; string? old; string clean;
        if (r != null && r.Hash == Hash(now)) { clean = Read(File.ReadAllBytes(Copy(data, key))); old = r.Old; choose = r.Choose; }
        else
        {
            // Never seen, or changed by someone else since: what they wrote, without our part, is the new "before".
            if (r != null) choose = TerminalText.IsChosen(text);
            clean = TerminalText.Remove(text, r?.Old); old = TerminalText.Choice(clean);
        }
        var next = Bytes(TerminalText.Apply(clean, c, choose), now);
        if (r?.Hash == Hash(next) && r.Hash == Hash(now)) return false;
        Directory.CreateDirectory(Path.Combine(data, "Before")); Files.Write(Copy(data, key), Bytes(clean, now)); Files.Write(Notes(data, key), JsonSerializer.Serialize(new Record(Hash(next), old, choose)));
        Files.Write(file, next); return true;
    }
    public override void Remove(Places p, string data)
    {
        foreach (var (key, file) in Where(p)) if (Load(data, key) is { } r) Careful(data, key, () =>
        {
            if (File.Exists(file))
            {
                var now = File.ReadAllBytes(file);
                Files.Write(file, r.Hash == Hash(now) ? File.ReadAllBytes(Copy(data, key)) : Bytes(TerminalText.Remove(Read(now), r.Old), now));
            }
            File.Delete(Notes(data, key)); return true;
        });
    }
    public override string? Note(Places p, string data) =>
        Where(p).Any(w => Load(data, w.Key) is { Choose: false }) ? "Another colour scheme is chosen in its settings. Choose Tavolozza there, or switch this off and on." : null;
}
