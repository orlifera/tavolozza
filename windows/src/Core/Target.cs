namespace Tavolozza.Core;

/// The user's folders. A development copy has its own.
public sealed record Places(string Home, string Roaming, string Local)
{
    public static Places Inside(string home) => new(home, Path.Combine(home, "AppData", "Roaming"), Path.Combine(home, "AppData", "Local"));
}

/// Something that can wear the theme.
public abstract record Target(string Id, string Name, string Hint)
{
    public static readonly IReadOnlyList<Target> All = [new TerminalTarget(), .. OwnFile.All];
    /// Returns whether anything changed.
    public abstract bool Write(Scheme s, Places p, string data);
    public abstract void Remove(Places p, string data);
    /// Something the user should know although all went well.
    public virtual string? Note(Places p, string data) => null;
}
/// A message for the person at the PC.
public sealed class Trouble(string message) : Exception(message);

/// A program that reads a file of Tavolozza's own. Its settings are never edited: the user adds the line in Hint, once.
public sealed record OwnFile(string Id, string Name, string Hint, string Shown, Func<Places, string> Path, Func<Scheme, string> Render) : Target(Id, Name, Hint)
{
    public const string Mark = "# Written by Tavolozza. Changes here are replaced.";
    static readonly string[] names = ["black", "red", "green", "yellow", "blue", "magenta", "cyan", "white"];
    static string Text(IEnumerable<string> l) => string.Join('\n', l.Prepend(Mark)) + "\n";
    static string In(string folder, params string[] parts) => System.IO.Path.Combine([folder, .. parts]);

    public static new readonly IReadOnlyList<OwnFile> All = [
        new("wezterm", "WezTerm", "config.color_scheme = \"tavolozza\"", @"%USERPROFILE%\.config\wezterm\colors\tavolozza.toml", p => In(p.Home, ".config", "wezterm", "colors", "tavolozza.toml"), s =>
        {
            string List(int from) => string.Join(", ", s.Ansi.Skip(from).Take(8).Select(c => $"\"{c.Hex}\""));
            return Text(["[colors]", $"background = \"{s.Background.Hex}\"", $"foreground = \"{s.Text.Hex}\"", $"cursor_bg = \"{s.Accent.Hex}\"", $"cursor_border = \"{s.Accent.Hex}\"", $"cursor_fg = \"{s.OnAccent.Hex}\"", $"selection_bg = \"{s.Border.Hex}\"", $"selection_fg = \"{s.Text.Hex}\"", $"ansi = [{List(0)}]", $"brights = [{List(8)}]", "", "[metadata]", "name = \"tavolozza\""]);
        }),
        new("alacritty", "Alacritty", "general.import = [\"~/AppData/Roaming/alacritty/tavolozza.toml\"]", @"%APPDATA%\alacritty\tavolozza.toml", p => In(p.Roaming, "alacritty", "tavolozza.toml"), s =>
        {
            IEnumerable<string> Block(string n, int from) => names.Select((x, i) => $"{x} = \"{s.Ansi[from + i].Hex}\"").Prepend($"[colors.{n}]").Prepend("");
            return Text(["[colors.primary]", $"background = \"{s.Background.Hex}\"", $"foreground = \"{s.Text.Hex}\"", "", "[colors.cursor]", $"text = \"{s.OnAccent.Hex}\"", $"cursor = \"{s.Accent.Hex}\"", "", "[colors.selection]", $"text = \"{s.Text.Hex}\"", $"background = \"{s.Border.Hex}\"", .. Block("normal", 0), .. Block("bright", 8)]);
        }),
        new("warp", "Warp", "Settings > Appearance > Themes > Tavolozza", @"%APPDATA%\warp\Warp\data\themes\tavolozza.yaml", p => In(p.Roaming, "warp", "Warp", "data", "themes", "tavolozza.yaml"), s =>
        {
            IEnumerable<string> Block(int from) => names.Select((x, i) => $"    {x}: '{s.Ansi[from + i].Hex}'");
            return Text(["name: Tavolozza", $"accent: '{s.Accent.Hex}'", $"cursor: '{s.Accent.Hex}'", $"background: '{s.Background.Hex}'", $"foreground: '{s.Text.Hex}'", $"details: {(s.Background.Luminance < 0.18 ? "darker" : "lighter")}", "terminal_colors:", "  normal:", .. Block(0), "  bright:", .. Block(8)]);
        }),
        new("fzf", "fzf in PowerShell", ". \"$HOME\\.config\\tavolozza\\fzf.ps1\"", @"%USERPROFILE%\.config\tavolozza\fzf.ps1", p => In(p.Home, ".config", "tavolozza", "fzf.ps1"), s =>
        {
            var c = string.Join(',', new[] { ("fg", s.Text), ("hl", s.Accent), ("fg+", s.Text), ("bg+", s.Surface), ("hl+", s.Accent), ("info", s.Subtext), ("prompt", s.Accent), ("pointer", s.Accent), ("marker", s.Ansi[2]), ("spinner", s.Accent), ("header", s.Subtext), ("border", s.Border) }.Select(x => $"{x.Item1}:{x.Item2.Hex}"));
            return Text([$"$env:FZF_DEFAULT_OPTS = \"$env:FZF_DEFAULT_OPTS --color={c}\""]);
        })];

    /// A file that someone else wrote is never replaced.
    public override bool Write(Scheme s, Places p, string data)
    {
        string file = Path(p), text = Render(s);
        if (File.Exists(file))
        {
            var old = File.ReadAllText(file); if (!old.StartsWith(Mark, StringComparison.Ordinal)) throw new Trouble($"{Shown} already exists and is not Tavolozza's, so it was left alone");
            if (old == text) return false;
        }
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!); Files.Write(file, text); return true;
    }
    public override void Remove(Places p, string data)
    {
        var file = Path(p); if (File.Exists(file) && File.ReadAllText(file).StartsWith(Mark, StringComparison.Ordinal)) File.Delete(file);
    }

    /// For VS Code, Cursor and their relatives: the part to paste into settings.json.
    public static string Editor(Scheme s)
    {
        var a = s.Ansi.Select(c => c.Hex).ToArray(); var up = names.Select(n => char.ToUpperInvariant(n[0]) + n[1..]).ToArray();
        (string, string)[] ui = [("editor.background", s.Background.Hex), ("editor.foreground", s.Text.Hex), ("editorCursor.foreground", s.Accent.Hex), ("editor.selectionBackground", s.Border.Hex), ("editor.lineHighlightBackground", s.Surface.Hex), ("editorLineNumber.foreground", s.Muted.Hex), ("editorLineNumber.activeForeground", s.Text.Hex),
            ("sideBar.background", s.Surface.Hex), ("sideBar.foreground", s.Subtext.Hex), ("activityBar.background", s.Surface.Hex), ("activityBar.foreground", s.Accent.Hex), ("titleBar.activeBackground", s.Surface.Hex), ("titleBar.activeForeground", s.Text.Hex), ("statusBar.background", s.Surface.Hex), ("statusBar.foreground", s.Subtext.Hex),
            ("tab.activeBackground", s.Background.Hex), ("tab.inactiveBackground", s.Surface.Hex), ("tab.activeBorderTop", s.Accent.Hex), ("button.background", s.Accent.Hex), ("button.foreground", s.OnAccent.Hex), ("focusBorder", s.Accent.Hex), ("panel.border", s.Border.Hex), ("terminal.background", s.Background.Hex), ("terminal.foreground", s.Text.Hex),
            .. up.Concat(up.Select(n => "Bright" + n)).Zip(a, (n, c) => ("terminal.ansi" + n, c))];
        (string, string)[] code = [("comments", s.Muted.Hex), ("strings", a[2]), ("keywords", a[5]), ("numbers", a[3]), ("types", a[6]), ("functions", a[4]), ("variables", s.Text.Hex)];
        static string Block((string, string)[] l) => string.Join(",\n", l.Select(x => $"    \"{x.Item1}\": \"{x.Item2}\""));
        return $"\"workbench.colorCustomizations\": {{\n{Block(ui)}\n}},\n\"editor.tokenColorCustomizations\": {{\n{Block(code)}\n}}\n";
    }
}
