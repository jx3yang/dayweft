using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Dayweft;

/// Answers only "did the selected checkout's revision change?" Discard on pause.
/// Never launches Git, follows gitdir redirects, or collects logs, diffs or messages.
internal sealed class RevisionObserver
{
    private readonly string root;
    private string? previous;

    internal RevisionObserver(string root)
    {
        this.root = root;
        previous = Snapshot();
    }

    internal bool Poll()
    {
        var current = Snapshot();
        // An unreadable ref breaks continuity. Never infer a change across that gap.
        bool changed = current != null && previous != null && current != previous;
        previous = current;
        return changed;
    }

    private string? Snapshot()
    {
        try
        {
            if (!ProjectWatcher.SafeRoot(root)) return null;
            var git = Path.Combine(root, ".git");
            if (!PlainDirectory(git)) return null;
            var head = Path.Combine(git, "HEAD");
            var text = ReadLine(head);
            if (IsHash(text)) return text;
            const string prefix = "ref: refs/heads/";
            if (text == null || !text.StartsWith(prefix, StringComparison.Ordinal)) return null;

            var parts = text[prefix.Length..].Split('/');
            if (parts.Length > 16 || !parts.All(ValidSegment)) return null;
            string path = git;
            foreach (var part in new[] { "refs", "heads" }.Concat(parts.SkipLast(1)))
            {
                path = Path.Combine(path, part);
                if (!PlainDirectory(path)) return null;
            }
            // Ref names never leave this call. Skip a checkout in progress.
            var hash = ReadLine(Path.Combine(path, parts[^1]));
            return IsHash(hash) && ReadLine(head) == text ? hash : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private static bool PlainDirectory(string path) =>
        (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint))
            == FileAttributes.Directory;

    private static bool IsHash(string? text) => text is { Length: 40 or 64 }
        && text.All(char.IsAsciiHexDigitLower) && text.Any(c => c != '0');

    private static bool ValidSegment(string value)
    {
        if (value.Length is 0 or > 120 || value.StartsWith('.') || value.EndsWith('.')
            || value.EndsWith(".lock", StringComparison.OrdinalIgnoreCase) || value.Contains("..")
            || !value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')) return false;
        var stem = value.Split('.')[0].ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL")
            && !(stem.Length == 4 && (stem[..3] is "COM" or "LPT") && char.IsAsciiDigit(stem[3]));
    }

    private static string? ReadLine(string path)
    {
        const int limit = 512;
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            return null;
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (OperatingSystem.IsWindows() && !IsSingleLocalFile(handle, path)) return null;

        long length = RandomAccess.GetLength(handle);
        if (length is <= 0 or > limit) return null;
        Span<byte> bytes = stackalloc byte[(int)length];
        if (RandomAccess.Read(handle, bytes, 0) != length) return null;
        if (bytes[^1] == '\n')
        {
            bytes = bytes[..^1];
            if (!bytes.IsEmpty && bytes[^1] == '\r') bytes = bytes[..^1];
        }
        foreach (byte b in bytes) if (b < 32 || b > 126) return null;
        return Encoding.ASCII.GetString(bytes);
    }

    // Check the opened handle before reading, including if a directory was swapped
    // after the attribute checks. Expand DOS short names used by some temp folders.
    internal static bool IsSingleLocalFile(SafeFileHandle file, string path)
    {
        if (!GetFileInformationByHandle(file, out var info) || info.Links != 1) return false;
        var actual = new StringBuilder(2048);
        var expected = new StringBuilder(2048);
        uint a = GetFinalPathNameByHandleW(file, actual, (uint)actual.Capacity, 0);
        uint b = GetLongPathNameW(path, expected, (uint)expected.Capacity);
        return a > 0 && a < actual.Capacity && b > 0 && b < expected.Capacity
            && string.Equals(actual.ToString(), @"\\?\" + expected, StringComparison.OrdinalIgnoreCase);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfoNative
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInfoNative info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder name, uint size, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetLongPathNameW(string path, StringBuilder name, uint size);
}
