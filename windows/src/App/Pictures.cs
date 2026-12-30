using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tavolozza.Core;

namespace Tavolozza;

/// Reads pictures with the decoders of Windows. HEIC and AVIF need their extension from the Microsoft Store.
static class Pictures
{
    /// Upright, in sRGB, and at most `max` pixels on its longest side. Can be called from any thread.
    public static BitmapSource Load(string file, int max)
    {
        try
        {
            using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var frame = BitmapDecoder.Create(f, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
            BitmapSource b = Scale(frame, max); var turn = Turn(frame);
            if (Profile(frame) is { } p) try { b = Now(new ColorConvertedBitmap(b, p, new ColorContext(PixelFormats.Bgra32), PixelFormats.Pbgra32)); } catch (Exception e) when (Odd(e)) { } // a damaged profile: the colours as they are
            if (turn != 0) b = new TransformedBitmap(b, new RotateTransform(turn));
            return Now(new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0));
        }
        catch (Exception e) when (Odd(e)) { throw new Trouble($"Could not read {Path.GetFileName(file)} as a picture"); }
    }
    static bool Odd(Exception e) => e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or COMException or ArgumentException or InvalidOperationException or OverflowException or OutOfMemoryException;
    static BitmapSource Now(BitmapSource b) { var c = new CachedBitmap(b, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); c.Freeze(); return c; }
    static BitmapSource Scale(BitmapSource b, int max)
    {
        double k = (double)max / Math.Max(b.PixelWidth, b.PixelHeight); return k < 1 ? Now(new TransformedBitmap(b, new ScaleTransform(k, k))) : b;
    }
    static ColorContext? Profile(BitmapFrame f) { try { return f.ColorContexts?.FirstOrDefault(); } catch (Exception e) when (Odd(e)) { return null; } }
    static double Turn(BitmapFrame f)
    {
        try { return (f.Metadata as BitmapMetadata)?.GetQuery("System.Photo.Orientation") is ushort o ? o switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 } : 0; } catch (Exception e) when (Odd(e)) { return 0; }
    }
    public static List<Swatch> Swatches(BitmapSource b)
    {
        b = Scale(b, Extractor.Size); if (b.Format != PixelFormats.Pbgra32) b = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0);
        var raw = new byte[b.PixelWidth * b.PixelHeight * 4]; b.CopyPixels(raw, b.PixelWidth * 4, 0); return Extractor.Swatches(raw);
    }
}
