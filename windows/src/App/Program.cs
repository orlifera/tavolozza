using System;
using System.IO;
using System.Text;
using Kit;
using Tavolozza.Core;
using Theme = Tavolozza.Core.Theme;
using Forms = System.Windows.Forms;

namespace Tavolozza;

static class Program
{
    public static Store<AppState> Store = null!;
    public static Engine Engine = null!;
    public static Gallery Gallery = null!;

    [STAThread]
    static int Main(string[] a) => a switch { ["palette", var p] => Command(() => Palette(p)), ["set", var p] => Command(() => Set(p)), _ => Host.Run("Tavolozza", Start, MainWindow.Show) };

    static void Start()
    {
        bool first = !File.Exists(Path.Combine(Host.DataFolder, "palette.json"));
        Store = new(Host.DataFolder) { Problem = m => Host.Log("could not save: " + m) }; Engine = new(Store); Gallery = new(Store);
        if (Host.Env("SNAPSHOT") is { } path) { Engine.Start(); Gallery.Refresh(wait: true); Shot.Save(MainWindow.Content(1000, 700), 1040, path); return; }
        Engine.Start(); Gallery.Refresh(); Store.Changed += () => Gallery.Refresh();
        _ = new Tray("\uE790", "Tavolozza", MainWindow.Show, Menu);
        if (first || Host.Env("SHOW") != null) MainWindow.Show();
    }
    static Forms.ContextMenuStrip Menu()
    {
        var m = new Forms.ContextMenuStrip(); m.Items.Add("Open Tavolozza", null, (_, _) => MainWindow.Show()); m.Items.Add("Read the picture again", null, (_, _) => Engine.Check(force: true));
        if (Engine.CanRestore) m.Items.Add("Put my wallpaper back", null, (_, _) => Engine.Restore());
        m.Items.Add(new Forms.ToolStripSeparator()); m.Items.Add("Quit", null, (_, _) => Host.Quit()); return m;
    }

    static string Data => Environment.GetEnvironmentVariable("TAVOLOZZA_DATA") is { Length: > 0 } d ? d : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tavolozza");
    /// `Tavolozza palette <picture>`: prints the theme of a picture and changes nothing.
    static string Palette(string file) => Theme.Of(Path.GetFileNameWithoutExtension(file), Pictures.Swatches(Pictures.Load(file, 440))).ToJson();
    /// `Tavolozza set <picture or #colour>`: changes the wallpaper. A running Tavolozza then follows with the colours.
    static string Set(string what)
    {
        var data = Path.GetFullPath(Data); var colour = Ink.Parse(what); var file = colour is { } c ? Plain.File(c, data) : Path.GetFullPath(what);
        Pictures.Load(file, 440); Desktop.Show(file, colour, new Store<AppState>(data).State.Display, data); // only what can be read as a picture
        Native.PostMessage(Native.HWND_BROADCAST, Native.RegisterWindowMessage(Desktop.Changed), 0, 0); return $"wallpaper -> {Plain.Name(file, data)}";
    }
    static int Command(Func<string> work)
    {
        if (Native.GetStdHandle(-11) == 0) Native.AttachConsole(-1); // typed in a terminal, and not sent on to a file or a program
        try { Say(Console.OpenStandardOutput(), work()); return 0; }
        catch (Exception e) when (e is Trouble or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Runtime.InteropServices.COMException) { Say(Console.OpenStandardError(), e.Message); return 1; }
    }
    static void Say(Stream s, string text) { using (s) s.Write(new UTF8Encoding(false).GetBytes(text + Environment.NewLine)); }
}
