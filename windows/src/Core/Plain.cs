using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;

namespace Tavolozza.Core;

/// Plain colours. Each becomes a small picture of itself, so that one can be on a single display and the fit does not matter.
public static class Plain
{
    public static readonly uint[] Offered = [0x111214, 0x1b2748, 0x173b3f, 0x2f4a36, 0x4a2636, 0xb0432e, 0xd98f4e, 0xd7b580, 0x7f9c8a, 0x7fa6c4, 0xb7a6cf, 0xe9dfcc];
    public static string Folder(string data) => Path.Combine(Path.GetFullPath(data), "Colours");
    public static string File(Ink c, string data)
    {
        var f = Path.Combine(Folder(data), c.Hex[1..] + ".png"); if (System.IO.File.Exists(f)) return f;
        Directory.CreateDirectory(Folder(data)); Files.Write(f, Png(c, 640, 400)); return f;
    }
    /// The colour, if the file is one of ours.
    public static Ink? Colour(string file, string data) =>
        string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)), Folder(data), StringComparison.OrdinalIgnoreCase) ? Ink.Parse(Path.GetFileNameWithoutExtension(file)) : null;
    public static string Name(string file, string data) => Colour(file, data)?.Hex ?? Path.GetFileNameWithoutExtension(file);

    static byte[] Png(Ink c, int w, int h)
    {
        var row = new byte[1 + w * 3]; for (int x = 0; x < w; x++) { row[1 + x * 3] = c.R; row[2 + x * 3] = c.G; row[3 + x * 3] = c.B; }
        var packed = new MemoryStream(); using (var z = new ZLibStream(packed, CompressionLevel.SmallestSize, true)) for (int y = 0; y < h; y++) z.Write(row);
        var head = new byte[13]; BinaryPrimitives.WriteInt32BigEndian(head, w); BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), h); head[8] = 8; head[9] = 2; // 8 bits, RGB
        var o = new MemoryStream(); o.Write([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
        foreach (var (name, body) in new[] { ("IHDR", head), ("sRGB", new byte[1]), ("IDAT", packed.ToArray()), ("IEND", []) })
        {
            byte[] all = [.. System.Text.Encoding.ASCII.GetBytes(name), .. body]; var n = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(n, body.Length); o.Write(n); o.Write(all); BinaryPrimitives.WriteUInt32BigEndian(n, Crc(all)); o.Write(n);
        }
        return o.ToArray();
    }
    static uint Crc(byte[] all)
    {
        uint c = 0xffffffff; foreach (var b in all) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ c >> 1 : c >> 1; }
        return ~c;
    }
}

/// The pictures on offer: those in the folder, then the ones added by hand.
public static class Shelf
{
    static readonly HashSet<string> kinds = new(["jpg", "jpeg", "jfif", "png", "bmp", "heic", "heif", "tif", "tiff", "webp", "avif"], StringComparer.OrdinalIgnoreCase);
    public static bool Takes(string file) => kinds.Contains(Path.GetExtension(file).TrimStart('.'));
    public static string Filter => "Pictures|" + string.Join(';', kinds.Select(k => "*." + k));
    /// `deep` looks in the folders inside too.
    public static List<string> Pictures(string? folder, IEnumerable<string> added, bool deep = false)
    {
        var look = new EnumerationOptions { RecurseSubdirectories = deep, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
        var inside = folder != null && Directory.Exists(folder) ? Directory.GetFiles(folder, "*", look).Where(f => Takes(f) && !Path.GetFileName(f).StartsWith('.')) : [];
        // "2" before "10", as Explorer does.
        var order = StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        var a = inside.Select(Path.GetFullPath).OrderBy(f => Path.GetFileName(f), order).ThenBy(f => f, StringComparer.Ordinal).ToList();
        a.AddRange(added.Select(Path.GetFullPath).Where(f => !a.Contains(f, StringComparer.OrdinalIgnoreCase) && File.Exists(f)));
        return a;
    }
}

public static class Files
{
    /// Written next to its place and then moved there, so that nobody ever reads half a file. A link keeps being a link.
    public static void Write(string file, byte[] bytes)
    {
        if (new FileInfo(file).LinkTarget != null) file = File.ResolveLinkTarget(file, true)?.FullName ?? file;
        var temporary = file + ".tavolozza-new";
        try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, file, true); } catch { try { File.Delete(temporary); } catch (IOException) { } throw; }
    }
    public static void Write(string file, string text) => Write(file, new System.Text.UTF8Encoding(false).GetBytes(text));
}
