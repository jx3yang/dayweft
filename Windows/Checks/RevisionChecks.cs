using System;
using System.IO;
using Dayweft;

internal static class RevisionChecks
{
    internal static void Run()
    {
        var root = Directory.CreateTempSubdirectory("DayweftRevision").FullName;
        try
        {
            var git = Path.Combine(root, ".git");
            var head = Path.Combine(git, "HEAD");
            var branch = Path.Combine(git, "refs", "heads", "feature", "sample");
            var a = new string('a', 40);
            var b = new string('b', 40);
            var c = new string('c', 64);
            Directory.CreateDirectory(Path.GetDirectoryName(branch)!);
            File.WriteAllText(head, "ref: refs/heads/feature/sample\r\n");
            File.WriteAllText(branch, a + "\n");
            var observer = new RevisionObserver(root);
            void Expect(bool changed, string reason)
            {
                if (observer.Poll() != changed) throw new Exception("Revision check failed for " + reason);
            }

            Expect(false, "initial baseline");
            File.WriteAllText(branch, b + "\n");
            Expect(true, "nested loose ref moved");
            Expect(false, "same ref sampled twice");
            File.WriteAllText(head, b);
            Expect(false, "same revision detached");
            File.WriteAllText(head, a);
            Expect(true, "changed detached revision");

            File.WriteAllText(Path.Combine(git, "refs", "outside"), b);
            foreach (var invalid in new[] {
                "ref: refs/heads/../outside", "ref: refs/heads/..\\outside",
                "ref: refs/heads/feature/sample:stream", "ref: refs/heads/NUL",
                "ref: refs/outside", b + "\n" + a, new string('0', 40),
                new string('g', 40), new string('f', 513), ""
            })
            {
                File.WriteAllText(head, invalid);
                Expect(false, "rejected HEAD");
                File.WriteAllText(head, b);
                Expect(false, "baseline after rejected HEAD");
                File.WriteAllText(head, a);
                Expect(true, "resume after valid baseline");
            }

            File.WriteAllText(head, "ref: refs/heads/feature/sample\n");
            File.Delete(branch);
            Expect(false, "unresolved loose ref");
            File.WriteAllText(branch, c);
            Expect(false, "baseline after missing ref");
            File.WriteAllText(branch, new string('d', 64));
            Expect(true, "SHA-256 ref changed");

            // Creating symbolic links requires permission on Windows.
            File.Delete(branch);
            try { File.CreateSymbolicLink(branch, Path.Combine(git, "refs", "outside")); }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException) { }
            if (File.Exists(branch)) Expect(false, "linked branch");

            var alternate = Path.Combine(root, "alternate");
            Directory.Move(git, alternate);
            File.WriteAllText(Path.Combine(alternate, "HEAD"), a);
            File.WriteAllText(git, "gitdir: " + alternate + "\n");
            var redirected = new RevisionObserver(root);
            File.WriteAllText(Path.Combine(alternate, "HEAD"), b);
            if (redirected.Poll()) throw new Exception("Followed gitdir redirect");
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
