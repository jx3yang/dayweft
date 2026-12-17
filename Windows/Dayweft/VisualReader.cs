using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tesseract;

namespace Dayweft;

// Only called for a single explicit request. No enumeration, clipboard,
// shell thumbnails, persistent OCR cache or image output.
internal static class VisualReader
{
    private const int MaxBytes = 16 * 1024 * 1024;
    private static readonly SemaphoreSlim Slot = new(1, 1);

    internal static Task<VisualFact?> ReadAsync(string path) => Task.Run(() =>
    {
        if (!Slot.Wait(0)) return null;
        byte[]? data = null;
        try
        {
            data = LoadFile(path);
            return data == null ? null : Read(data);
        }
        finally
        {
            if (data != null) CryptographicOperations.ZeroMemory(data);
            Slot.Release();
        }
    });

    internal static byte[]? LoadFile(string path)
    {
        byte[]? data = null;
        bool complete = false;
        try
        {
            if (!LocalImage(path)) return null;
            using var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!RevisionObserver.IsSingleLocalFile(file, path)) return null;
            long size = RandomAccess.GetLength(file);
            if (size is < 16 or > MaxBytes) return null;
            data = new byte[(int)size];
            int offset = 0;
            while (offset < size)
            {
                int read = RandomAccess.Read(file, data.AsSpan(offset), offset);
                if (read == 0) return null;
                offset += read;
            }
            complete = true;
            return data;
        }
        catch (Exception) { return null; }
        finally { if (!complete && data != null) CryptographicOperations.ZeroMemory(data); }
    }

    // The caller owns this buffer and must clear it after the task completes.
    internal static Task<VisualFact?> ReadAsync(byte[] data, Action<string[]>? showMatches = null) => Task.Run(() =>
    {
        if (!Slot.Wait(0)) return null;
        try { return Read(data, showMatches); }
        finally { Slot.Release(); }
    });

    internal static bool LocalImage(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") ||
            path.AsSpan(2).Contains(':') || Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg"))
            return false;
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        if (new DriveInfo(root).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
            return false;
        var part = root;
        foreach (var component in full[root.Length..].Split(Path.DirectorySeparatorChar))
        {
            part = Path.Combine(part, component);
            if ((File.GetAttributes(part) & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0)
                return false;
        }
        return true;
    }

    internal static bool ValidSize(int width, int height) =>
        width is >= 16 and <= 4096 && height is >= 16 and <= 4096 && width * height <= 12_000_000;

    private static VisualFact? Read(byte[] data, Action<string[]>? showMatches = null)
    {
        return Inspect<VisualFact>(data, false, (text, _) => VisualFact.Classify(text, showMatches));
    }

    // Only the same normalized pixels examined by OCR may enter inference.
    internal static byte[]? PrepareSummary(byte[] data) =>
        Inspect<byte[]>(data, true, (text, clean) =>
            VisualFact.ScreenText(text) == null ? null : clean.ToArray());

    private static T? Inspect<T>(byte[] data, bool png, Func<string, MemoryStream, T?> accept) where T : class
    {
        if (data.Length is < 16 or > MaxBytes) return null;
        using var clean = new MemoryStream();
        try
        {
            try
            {
                if (!Normalize(data, clean, png)) return null;
            }
            catch (Exception) { return null; } // Never surface a path or decoder message.

            try
            {
                using var engine = new TesseractEngine(Path.Combine(AppContext.BaseDirectory, "tessdata"),
                    "eng", EngineMode.LstmOnly);
                using var pixels = Pix.LoadFromMemory(clean.GetBuffer());
                using var page = engine.Process(pixels, PageSegMode.SparseText);
                string text = page.GetText();
                if (page.GetMeanConfidence() < 0.45f) return null;
                return accept(text, clean);
            }
            catch (Exception) { throw new NotSupportedException("Local image analysis is unavailable."); }
        }
        finally { CryptographicOperations.ZeroMemory(clean.GetBuffer()); }
    }

    // Decode only supported formats through WIC. Bound the raster before
    // allocating pixels. Give the native engine a fresh grayscale bitmap
    // without the original file structure, metadata or invisible RGB values.
    private static bool Normalize(byte[] data, MemoryStream clean, bool png)
    {
        using var source = new MemoryStream(data, writable: false);
        const BitmapCreateOptions options = BitmapCreateOptions.IgnoreColorProfile;
        BitmapDecoder decoder;
        if (data.AsSpan().StartsWith((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10]))
            decoder = new PngBitmapDecoder(source, options, BitmapCacheOption.OnDemand);
        else if (data[0] == 255 && data[1] == 216 && data[2] == 255)
            decoder = new JpegBitmapDecoder(source, options, BitmapCacheOption.OnDemand);
        else return false;
        if (decoder.Frames.Count != 1) return false;
        var frame = decoder.Frames[0];
        int width = frame.PixelWidth, height = frame.PixelHeight;
        if (!ValidSize(width, height)) return false;
        var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var buffer = new byte[width * height * 4];
        try
        {
            bgra.CopyPixels(buffer, width * 4, 0);
            for (int i = 0; i < width * height; ++i)
            {
                int b = buffer[4 * i], g = buffer[4 * i + 1], r = buffer[4 * i + 2], a = buffer[4 * i + 3];
                int gray = (r * 77 + g * 150 + b * 29) >> 8;
                buffer[i] = (byte)(255 - (255 - gray) * a / 255);
            }
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray8, null, buffer, width);
            BitmapEncoder encoder = png ? new PngBitmapEncoder() : new BmpBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(clean);
            clean.Capacity = (int)clean.Length;
            return true;
        }
        finally { CryptographicOperations.ZeroMemory(buffer); }
    }
}
