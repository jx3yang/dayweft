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
        var calendar = new Observation(Guid.NewGuid(), now.AddMinutes(-3), Category.Checkpoint,
            Checkpoint: new("Reviewed the calendar layout", "Check keyboard navigation"));
        var other = new Observation(Guid.NewGuid(), now.AddMinutes(-1), Category.Checkpoint,
            Checkpoint: new("Test harness", ""));
        var topic = new Observation(Guid.NewGuid(), now.AddMinutes(-2), Category.Visual, Visual: new("GitHub Actions"));
        var old = topic with { At = now.AddDays(-1) };
        var video = topic with { Visual = new("Video editing") };
        var earlier = calendar with { At = now.AddDays(-21) };
        Observation[] saved = [earlier, old, editor, change, calendar, topic, other];
        MemoryWindow[] Saved(string query) => Memory.Find(saved, query, now);
        var step = Saved("What should I do next?").First();
        Check(step.Summary.Contains("Check keyboard navigation") && step.Evidence.Single() == calendar &&
            Saved("next steps harness").Length == 0, "next steps require explicit text on the matched checkpoint");
        Check(Saved("checkpoints").Length == 3 && Saved("calendar checkpoint").Last().Evidence.Single() == earlier,
            "individual checkpoint results, including older saved entries");
        Check(Saved("checkpoints actions").Length == 0 && Saved("topics calendar").Length == 0,
            "adjacent rows do not satisfy a request about a saved item");
        var research = Saved("What was I researching yesterday?").Single();
        Check(research.Evidence.Single() == old && research.Summary.Contains("Saved image topic · GitHub Actions") &&
            !research.Summary.Contains("research") && Saved("GitHub Actions today").Single().Summary.Contains("GitHub Actions"),
            "research retrieves a possible topic only");
        Check(Saved("artifacts").Length == 0 && Saved("passed").Length == 0 &&
            Memory.Find([video], "editing", now).Length == 0 && Memory.Find([video], "video editing", now).Length == 1,
            "topics do not imply source text, outcomes or editing");
        var recap = Saved("summary today").Single();
        Check(recap.Daily && recap.Evidence.Length == 5 && recap.Summary.Contains("GitHub Actions") &&
            recap.Summary.Contains("Atlas") && recap.Summary.Contains("Test harness") &&
            recap.Summary.Contains("keyboard navigation") && !recap.Summary.Contains("hours"),
            "daily recap covers saved and observed evidence only");
        Check(Saved("summary").Length == 3 && Saved("summary yesterday").Single().Evidence.Single() == old,
            "recap separates local calendar days");
        Check(Memory.Find([topic, other], "what should I do next?", now).Length == 0 &&
            !Memory.Find([topic, other], "summary today", now).Single().Summary.Contains("keyboard navigation"),
            "deleting a checkpoint removes every derived next step");
        Console.WriteLine("PASS local memory search, recaps, saved evidence, deletion and abstention");
    }
}
