using System;
using System.IO;
using System.Linq;
using System.Threading;
using Dayweft;

internal static class ProjectWatcherChecks
{
    internal static void Run()
    {
        static void Check(bool ok)
        {
            if (!ok) throw new Exception("Project watcher privacy or grouping check failed.");
        }

        var root = Directory.CreateTempSubdirectory("DayweftWatch-").FullName;
        string At(string relative) => Path.Combine(root, relative);
        try
        {
            foreach (var subfolder in new[] { "src", "tests", "node_modules", ".ssh", "obj", "vault", "generated" })
                Directory.CreateDirectory(At(subfolder));
            Check(ProjectWatcher.SafeRoot(root));
            Check(!ProjectWatcher.SafeRoot(Path.GetPathRoot(root)!));
            Check(!ProjectWatcher.SafeRoot("."));
            Check(!ProjectWatcher.SafeRoot(At("missing")));
            Check(!ProjectWatcher.SafeRoot(At("vault")));
            Check(!ProjectWatcher.SafeRoot(At(".ssh")));
            try
            {
                Directory.CreateSymbolicLink(At("linked"), At("src"));
                Check(!ProjectWatcher.SafeRoot(At("linked")));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // Windows privilege
            Check(!ProjectWatcher.Valid("C#", "docs"));
            Check(!ProjectWatcher.Valid("Unknown", "source"));
            Check(!ProjectWatcher.Valid("Python", "custom"));
            File.WriteAllText(At("src/Existing.cs"), "synthetic");

            using var watcher = new ProjectWatcher(root);
            foreach (var file in new[]
            {
                "src/credentials.py", "src/Secrets.cs", "src/.env.ts", ".ssh/File.cs", "node_modules/foo.ts",
                "obj/Foo.cs", "generated/Foo.cs", "src/Test.g.cs", "src/app.min.js", "unrecognized.xyz",
                "settings.json", "vault/Project.md", "src/Widget.cs", "src/Widget.cs", "src/Another.cs",
                "tests/Widget.cs", "src/MainWindow.xaml", "README.md", "package.json", "src/test_editor.py"
            })
                File.WriteAllText(At(file), "synthetic");
            File.WriteAllText(At("temp.tmp"), "synthetic");
            File.Move(At("temp.tmp"), At("src/Panel.tsx"));

            // Let queued native notifications for repeated writes settle into a single drain.
            Thread.Sleep(500);
            var rows = watcher.Drain();
            for (int i = 0; rows.Length == 0 && i < 10; i++)
            {
                Thread.Sleep(250);
                rows = watcher.Drain();
            }
            Check(rows.Length == 7 && rows.All(row => ProjectWatcher.Valid(row.Language, row.Kind)));
            Check(rows.Contains(("C#", "source", 2)) && rows.Contains(("C#", "test", 1)));
            Check(rows.Contains(("Python", "test", 1)) && rows.Contains(("XAML", "ui", 1)));
            Check(rows.Contains(("TypeScript", "ui", 1)) && rows.Contains(("Markdown", "docs", 1)));
            Check(rows.Contains(("JSON", "config", 1)) && watcher.Drain().Length == 0);
            watcher.Dispose();
            try { watcher.Drain(); Check(false); }
            catch (ObjectDisposedException) { }
        }
        finally { Directory.Delete(root, true); }
    }
}
