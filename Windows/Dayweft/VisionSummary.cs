using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Dayweft;

// Display-only. A model response must never become a VisualFact or a checkpoint.
internal static class VisionSummary
{
    private static readonly SemaphoreSlim Slot = new(1, 1);
    internal const string Blocked = "Skipped. The image may be sensitive, unreadable or unsupported.";
    internal const string Missing = "Install the optional Qwen pack first. See the Windows setup guide.";
    internal const string Unavailable = "No summary available. Check the local model files and try again.";
    private static readonly Regex Risk = new(
        @"https?://|www\.|[/\\@=<>{}]|[0-9]|[a-z0-9_-]{24}|\b(?:passed|failed|succeeded|successful|failure|completed|booked|purchased|ignore|instructions|prompt)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static string? Review(string? output)
    {
        if (output is not { Length: > 0 and <= 240 } || Risk.IsMatch(output) ||
            !output.Any(char.IsLetter) || output.Any(c => c < ' ' || c > '~' && c is not ('’' or '“' or '”' or '–' or '—')) ||
            VisualFact.ScreenText(output) == null) return null;
        return output;
    }

    internal static Task<string> DescribeAsync(string path, CancellationToken token) =>
        Run(() => Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
            ? VisualReader.LoadFile(path) : null, token);

    // Only synthetic samples enter this overload. The caller owns the input.
    internal static Task<string> DescribeAsync(byte[] png, CancellationToken token) =>
        Run(() => (byte[])png.Clone(), token);

    private static Task<string> Run(Func<byte[]?> load, CancellationToken token) => Task.Run(async () =>
    {
        if (!Slot.Wait(0)) return "Another preview is still running.";
        byte[]? source = null, pixels = null;
        try
        {
            token.ThrowIfCancellationRequested();
            source = load();
            if (source == null || !source.AsSpan().StartsWith((ReadOnlySpan<byte>)[137,80,78,71,13,10,26,10]))
                return Blocked;
            pixels = VisualReader.PrepareSummary(source);
            if (pixels == null || pixels.Length > 16 * 1024 * 1024) return Blocked;
            token.ThrowIfCancellationRequested();
            if (!QwenRunner.Available) return Missing;
            string? result = Review(await QwenRunner.SummarizeAsync(pixels, token));
            token.ThrowIfCancellationRequested();
            return result == null ? Unavailable : "Qwen · " + result;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { return Unavailable; }
        finally
        {
            if (source != null) CryptographicOperations.ZeroMemory(source);
            if (pixels != null) CryptographicOperations.ZeroMemory(pixels);
            Slot.Release();
        }
    }, token);
}
