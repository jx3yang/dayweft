using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Dayweft;

// One consent interval per instance. FileSystemWatcher supplies change metadata.
// Never enumerate the tree or open source files. The output cannot carry a name.
internal sealed class ProjectWatcher : IDisposable
{
    private const int Limit = 4096;
    private static readonly Dictionary<string, string> Source = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = "C#", [".py"] = "Python", [".go"] = "Go", [".rs"] = "Rust",
        [".swift"] = "Swift", [".java"] = "Java", [".kt"] = "Kotlin", [".rb"] = "Ruby",
        [".c"] = "C", [".h"] = "C", [".cpp"] = "C++", [".hpp"] = "C++",
        [".ts"] = "TypeScript", [".js"] = "JavaScript", [".sql"] = "SQL"
    };
    private static readonly Dictionary<string, string> UI = new(StringComparer.OrdinalIgnoreCase)
    {
        [".xaml"] = "XAML", [".html"] = "HTML", [".css"] = "CSS", [".tsx"] = "TypeScript",
        [".jsx"] = "JavaScript", [".vue"] = "Vue", [".svelte"] = "Svelte"
    };
    private static readonly Dictionary<string, string> Manifests = new(StringComparer.OrdinalIgnoreCase)
    {
        ["package.json"] = "JSON", ["tsconfig.json"] = "JSON", ["pyproject.toml"] = "TOML",
        ["Cargo.toml"] = "TOML", ["go.mod"] = "Go", ["Package.swift"] = "Swift"
    };
    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "vendor", "bin", "obj", "dist", "out", "target", "build", "coverage",
        "generated", "deriveddata", "venv", "env", "__pycache__", "packages", "artifacts",
        "debug", "release", "keys", "certs", "auth", "private", "vault", "programdata"
    };
    private static readonly string[] Sensitive =
    [
        "secret", "credential", "password", "passwd", "privatekey", "private_key", "token",
        "apikey", "api_key", "api-key", "id_rsa", "id_ed25519", "keychain", "connectionstrings",
        ".env", ".pem", ".pfx", ".key.", ".generated.", ".g.", ".g.i.", ".designer.", ".min.", ".pb."
    ];

    private readonly object gate = new();
    private readonly FileSystemWatcher watcher;
    private readonly string root;
    private readonly byte[] salt = RandomNumberGenerator.GetBytes(32);
    private readonly Dictionary<Guid, (string Language, string Kind)> pending = new();
    private bool failed, disposed;

    internal ProjectWatcher(string root)
    {
        if (!SafeRoot(root)) throw new IOException("Project folder is unavailable.");
        this.root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        watcher = new(this.root)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite
        };
        watcher.Created += Changed;
        watcher.Changed += Changed;
        watcher.Renamed += Changed; // only the resulting path, e.g. an editor's atomic save
        watcher.Error += (_, _) => { lock (gate) Fail(); };
        try { watcher.EnableRaisingEvents = true; }
        catch { Dispose(); throw new IOException("Project observation could not start."); }
    }

    internal static bool Valid(string language, string kind) => kind switch
    {
        "source" => Source.ContainsValue(language),
        "ui" => UI.ContainsValue(language),
        "test" => Source.ContainsValue(language) || UI.ContainsValue(language),
        "docs" => language == "Markdown",
        "config" => language == "MSBuild" || Manifests.ContainsValue(language),
        _ => false
    };

    private static bool UnsafeName(string name) =>
        name.Length == 0 || name[0] is '.' or '~' || name[^1] is ' ' or '.' ||
        name.Contains(':') || Excluded.Contains(name) ||
        Sensitive.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase));

    internal static bool SafeRoot(string root)
    {
        try
        {
            if (!Path.IsPathFullyQualified(root) || root.StartsWith(@"\\")) return false;
            var dir = new DirectoryInfo(root);
            if (dir.Parent == null || dir.FullName.StartsWith(@"\\") ||
                new DriveInfo(dir.Root.FullName).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram)) return false;
            var normalized = Path.TrimEndingDirectorySeparator(dir.FullName);
            foreach (var special in new[] { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory,
                Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.ProgramFiles })
                if (normalized.Equals(Environment.GetFolderPath(special), StringComparison.OrdinalIgnoreCase))
                    return false;
            var system = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            for (var part = dir; part.Parent != null; part = part.Parent)
                if (UnsafeName(part.Name) || part.FullName.Equals(system, StringComparison.OrdinalIgnoreCase))
                    return false;
            return RootAvailable(dir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool IsTest(string part) => part.ToLowerInvariant() is "test" or "tests" or "__tests__" or "spec" or "specs";

    private static (string Language, string Kind)? Classify(string[] parts)
    {
        var name = parts[^1];
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (ext is ".md" or ".mdx") return ("Markdown", "docs");
        if (ext is ".csproj" or ".fsproj") return ("MSBuild", "config");
        if (Manifests.TryGetValue(name, out var manifest)) return (manifest, "config");
        var ui = UI.TryGetValue(ext, out var language);
        if (!ui && !Source.TryGetValue(ext, out language)) return null;
        var stem = Path.GetFileNameWithoutExtension(name);
        bool test = parts.Any(IsTest) || stem.StartsWith("test_", StringComparison.OrdinalIgnoreCase) ||
            stem.EndsWith("Tests", StringComparison.Ordinal) || stem.EndsWith("Test", StringComparison.Ordinal) ||
            new[] { ".spec", ".test", "_test" }.Any(s => stem.EndsWith(s, StringComparison.OrdinalIgnoreCase));
        return (language!, test ? "test" : ui ? "ui" : "source");
    }

    // This is called only for watcher-supplied relative names. Validate each
    // component before accessing the next so a junction never becomes a root.
    private void Changed(object sender, FileSystemEventArgs change)
    {
        lock (gate)
        {
            if (disposed || failed || string.IsNullOrEmpty(change.Name)) return;
            try
            {
                var parts = change.Name.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (parts.Length > 64 || parts.Any(UnsafeName) || Classify(parts) is not { } bucket) return;
                if (!RootAvailable(new DirectoryInfo(root))) { Fail(); return; }
                var path = root;
                for (int i = 0; i < parts.Length; i++)
                {
                    path = Path.Combine(path, parts[i]);
                    var attrs = File.GetAttributes(path);
                    if ((attrs & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0 ||
                        attrs.HasFlag(FileAttributes.Directory) != (i < parts.Length - 1)) return;
                }

                var digest = HMACSHA256.HashData(salt, Encoding.UTF8.GetBytes(change.Name.ToUpperInvariant()));
                var token = new Guid(digest.AsSpan(0, 16));
                if (pending.Count >= Limit && !pending.ContainsKey(token)) { Fail(); return; }
                pending[token] = bucket;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Fail();
            }
        }
    }

    private static bool RootAvailable(DirectoryInfo dir)
    {
        // Inspect from drive to project so nested junctions are rejected before
        // querying any metadata inside their target.
        var ancestors = new Stack<DirectoryInfo>();
        for (var part = dir; part.Parent != null; part = part.Parent)
            ancestors.Push(part);
        foreach (var part in ancestors)
        {
            if (!part.Exists || part.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
            if ((part.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 &&
                (part == dir || !part.Name.Equals("AppData", StringComparison.OrdinalIgnoreCase)))
                return false;
        }
        return true;
    }

    private void Fail()
    {
        failed = true;
        pending.Clear();
    }

    internal (string Language, string Kind, int Count)[] Drain()
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!RootAvailable(new DirectoryInfo(root))) Fail();
            if (failed) throw new IOException("Project observation interrupted.");
            var groups = pending.Values.GroupBy(pair => pair)
                .Select(group => (group.Key.Language, group.Key.Kind, Count: group.Count()))
                .OrderBy(row => row.Language, StringComparer.Ordinal).ThenBy(row => row.Kind, StringComparer.Ordinal)
                .ToArray();
            pending.Clear();
            return groups;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            pending.Clear();
            CryptographicOperations.ZeroMemory(salt);
        }
        watcher.Dispose();
    }
}
