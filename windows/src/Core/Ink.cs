using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tavolozza.Core;

/// One sRGB colour. In JSON it is a string such as "#1b2748".
/// The numbers and the order of the sums here, in Extractor and in Theme are those of the Mac app: the same colours must give the same theme.
[JsonConverter(typeof(InkJson))]
public readonly record struct Ink(uint Rgb)
{
    public byte R => (byte)(Rgb >> 16); public byte G => (byte)(Rgb >> 8); public byte B => (byte)Rgb;
    public string Hex => $"#{Rgb & 0xffffff:x6}";
    public double[] Channels => [R / 255.0, G / 255.0, B / 255.0];
    internal double[] Linear => Channels.Select(x => x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4)).ToArray();
    public double Luminance { get { var l = Linear; return 0.2126 * l[0] + 0.7152 * l[1] + 0.0722 * l[2]; } }
    /// The WCAG contrast ratio, from 1 to 21.
    public double Contrast(Ink o) => (Math.Max(Luminance, o.Luminance) + 0.05) / (Math.Min(Luminance, o.Luminance) + 0.05);
    /// Reads "#1b2748" or "1b2748".
    public static Ink? Parse(string s)
    {
        var h = s.StartsWith('#') ? s[1..] : s;
        return h.Length == 6 && h.All(char.IsAsciiHexDigit) ? new Ink(Convert.ToUInt32(h, 16)) : null;
    }
}
sealed class InkJson : JsonConverter<Ink>
{
    public override Ink Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) =>
        r.TokenType == JsonTokenType.String && r.GetString() is { Length: 7 } s && s[0] == '#' && Ink.Parse(s) is { } i ? i : throw new JsonException("Not a colour");
    public override void Write(Utf8JsonWriter w, Ink v, JsonSerializerOptions o) => w.WriteStringValue(v.Hex);
}

/// OKLab: equal distances look about equally different, which RGB and HSL do not give.
public record struct Lab(double L, double A, double B)
{
    public Lab(Ink ink) : this(0, 0, 0)
    {
        var c = ink.Linear;
        double x = Math.Cbrt(0.4122214708 * c[0] + 0.5363325363 * c[1] + 0.0514459929 * c[2]);
        double y = Math.Cbrt(0.2119034982 * c[0] + 0.6806995451 * c[1] + 0.1073969566 * c[2]);
        double z = Math.Cbrt(0.0883024619 * c[0] + 0.2817188376 * c[1] + 0.6299787005 * c[2]);
        L = 0.2104542553 * x + 0.7936177850 * y - 0.0040720468 * z; A = 1.9779984951 * x - 2.4285922050 * y + 0.4505937099 * z; B = 0.0259040371 * x + 0.7827717662 * y - 0.8086757660 * z;
    }
    public readonly double Chroma => Math.Sqrt(A * A + B * B);
    /// Degrees, 0 to 360.
    public readonly double Hue { get { var d = Math.Atan2(B, A) * 180 / Math.PI; return d < 0 ? d + 360 : d; } }
    public readonly double Distance(Lab o) { double x = L - o.L, y = A - o.A, z = B - o.B; return x * x + y * y + z * z; }
}

/// Lightness, chroma and hue, the form in which the theme is designed.
public readonly record struct Lch(double L, double C, double H)
{
    /// The nearest colour a screen can show: the hue and lightness stay, the chroma gives way.
    public Ink Ink
    {
        get
        {
            var c = C; var v = Linear(c);
            while (c > 0 && !v.All(x => x > -0.0005 && x < 1.0005)) { c = Math.Max(0, c - 0.004); v = Linear(c); }
            var b = v.Select(x => { x = Math.Min(1, Math.Max(0, x)); return (uint)Math.Round((x <= 0.0031308 ? x * 12.92 : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055) * 255, MidpointRounding.AwayFromZero); }).ToArray();
            return new Ink(b[0] << 16 | b[1] << 8 | b[2]);
        }
    }
    double[] Linear(double c)
    {
        double a = c * Math.Cos(H * Math.PI / 180), b = c * Math.Sin(H * Math.PI / 180);
        double x = Math.Pow(L + 0.3963377774 * a + 0.2158037573 * b, 3), y = Math.Pow(L - 0.1055613458 * a - 0.0638541728 * b, 3), z = Math.Pow(L - 0.0894841775 * a - 1.2914855480 * b, 3);
        return [4.0767416621 * x - 3.3077115913 * y + 0.2309699292 * z, -1.2684380046 * x + 2.6097574011 * y - 0.3413193965 * z, -0.0041960863 * x - 0.7034186147 * y + 1.7076147010 * z];
    }
    /// Moves the lightness away from a background until the text on it can be read.
    public Ink Readable(Ink on, double ratio)
    {
        var t = this; bool up = on.Luminance < 0.18;
        while (t.Ink.Contrast(on) < ratio && (up ? t.L < 1 : t.L > 0)) t = t with { L = Math.Min(1, Math.Max(0, t.L + (up ? 0.01 : -0.01))) };
        return t.Ink;
    }
}
