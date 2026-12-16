using System;
using System.Linq;
using Dayweft;

internal static class MemoryChecks
{
    internal static void Run()
    {
        static void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception("Memory check failed for " + reason);
        }

        var now = new DateTimeOffset(new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Local));
        var test = new ProjectFact("Atlas", "Debugging", "test", "C#", 1);
        Observation App(int minutes, Category category) => new(Guid.NewGuid(), now.AddMinutes(minutes), category);
        Observation Project(int minutes, ProjectFact fact) => new(Guid.NewGuid(), now.AddMinutes(minutes), Category.Project, fact);
        Observation Role(int minutes, string app, string role) =>
            new(Guid.NewGuid(), now.AddMinutes(minutes), Category.Context, null, new(app, role));

        var editor = Role(-6, "Editor", "Text field");
        var change = Project(-4, test);
        Observation[] ledger =
        [
            Role(-1440, "Spreadsheet", "Grid"), App(-7, Category.Editor), editor, change,
            App(-2, Category.End), App(-1, Category.Terminal), App(1, Category.Editor)
        ];
        MemoryWindow[] Search(string query) => Memory.Find(ledger, query, now);

        var match = Search("Show me Atlas editor tests today?").Single();
        Check(match.Summary.Contains("Text field") && match.Summary.Contains("Atlas") &&
            match.Summary.Contains("Terminal") && !match.Summary.Contains("passed"), "combined evidence");
        Check(match.Evidence.Length == 4 && match.Evidence[0].Category == Category.Terminal &&
            match.Evidence.Contains(editor) && match.Evidence.Contains(change), "only present, supported events");
        var revision = Project(-1, test with { Kind = "revision", Language = "" });
        Check(Memory.Find([editor, change, revision], "Atlas editor test", now).Single().Summary.Contains("test file"),
            "prefer the specific evidence over a newer alias match");
        Check(Search("Where did I leave off?").Length == 2, "recent activity");
        Check(Search("text changed").Length == 0 && Search("editing").Length == 0,
            "nearby file changes cannot establish a field change");
        var edited = editor with { Context = new("Editor", "Text field", true) };
        Check(Memory.Find([edited], "When was I editing today?", now).Single().Summary.Contains("Text changed"),
            "observed text change");
        Check(Search("grid yesterday").Single().Evidence.Single() == ledger[0], "local yesterday");
        Check(Search("grid today").Length == 0 && Search("today yesterday").Length == 0, "day exclusion");
        Check(Search("Did my tests pass?").Length == 0 && Search("committed").Length == 0 &&
            Search("field grid").Length == 0, "unsupported outcomes and unrelated sessions");
        Check(Memory.Find([editor], "atlas", now).Length == 0 &&
            Memory.Find([], "", now).Length == 0, "forget recomputes derived answers");
        Check(Memory.Find([Project(-7, test with { Alias = "Orbit" }), change], "Orbit Atlas", now).Length == 0,
            "different project");
        Check(Memory.Find([Project(-7, test with { Focus = "Maintenance" }), change], "maintenance debugging", now).Length == 0,
            "different goal");
        Check(Memory.Find([App(-15, Category.Terminal), change], "terminal tests", now).Length == 0, "gap");
        Check(Memory.Find([App(-31, Category.Terminal), App(-21, Category.Editor),
            App(-11, Category.Editor), App(-1, Category.Editor), Project(0, test)], "", now).Length == 2, "window limit");
        Check(Memory.Find([App(-721, Category.Terminal), App(-719, Category.Editor)], "", now).Length == 2, "local midnight");
        Check(Memory.Find([Role(-1, "Media player", "Playing")], "playback playing", now).Length == 1 &&
            Memory.Find([Role(-1, "Media player", "Paused")], "media playing", now).Length == 0, "playback state");
        Console.WriteLine("PASS local memory search, grouping, deletion and abstention");
    }
}
