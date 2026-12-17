using System;
using System.Collections.Generic;
using System.Linq;

namespace Dayweft;

// These are windows of nearby observations. Neither continuous work nor a
// relationship between the foreground app and a file change can be inferred.
internal sealed record MemoryWindow(Observation[] Evidence, string Summary, bool Daily = false)
{
    public string Caption
    {
        get
        {
            var first = Evidence[^1].At.LocalDateTime;
            var last = Evidence[0].At.LocalDateTime;
            var range = Daily ? $"{first:dddd, MMM d, yyyy}" :
                first == last ? $"{first:MMM d, yyyy · h:mm:ss tt}" : $"{first:MMM d, yyyy · h:mm tt} – {last:h:mm tt}";
            return $"{range}   /   {Evidence.Length} {(Evidence.Length == 1 ? "observation" : "observations")}";
        }
    }
}

internal static class Memory
{
    // Unknown words stay in the query. Do not turn "Did tests pass?" into
    // "tests" and present changed test files as evidence of an outcome.
    private static IEnumerable<string> Words(string text)
    {
        foreach (var word in text.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var token = word.Trim('?', '.', ',', ':', '!', '"', '·', '(', ')', '“', '”');
            if (token.Length == 0) continue;
            yield return token switch
            {
                "playback" => "media",
                "editing" or "edits" => "edited",
                "tests" => "test",
                "documents" => "document",
                "files" => "file",
                "changes" or "change" => "changed",
                "docs" => "documentation",
                "revisions" => "revision",
                "debug" => "debugging",
                "refactor" => "refactoring",
                "terminals" => "terminal",
                "editors" => "editor",
                "focus" => "focused",
                "visuals" or "topics" or "visual" or "images" or "image" => "topic",
                "checkpoints" or "notes" or "note" => "checkpoint",
                "researching" or "researched" => "research",
                "recap" or "digest" or "summarize" => "summary",
                "what's" or "what’s" => "what",
                _ => token
            };
        }
    }

    private static bool Filler(string word) => word is
        "a" or "an" or "the" or "in" or "on" or "and" or "my" or "i" or "me" or "did" or
        "what" or "when" or "where" or "was" or "were" or "show" or "find" or "last" or "latest" or
        "recent" or "with" or "for" or "activity" or "working" or "leave" or "off";

    // Input is the chronological, validated snapshot from Activity. All
    // summaries and results are ephemeral and reconstructed after deletion.
    internal static MemoryWindow[] Find(Observation[] rows, string query, DateTimeOffset now)
    {
        var words = Words(query).ToHashSet();
        bool today = words.Remove("today"), yesterday = words.Remove("yesterday");
        if (today && yesterday) return [];
        var day = now.LocalDateTime.Date.AddDays(yesterday ? -1 : 0);
        words.RemoveWhere(Filler);
        bool daily = words.Remove("summary");
        if (daily) words.ExceptWith(["daily", "day", "of", "give"]);
        bool next = words.Remove("next");
        if (next) words.ExceptWith(["step", "steps", "should", "do", "is", "to"]);
        bool checkpoint = words.Remove("checkpoint");
        bool topic = words.Remove("topic");
        bool research = words.Remove("research");
        if (next || checkpoint || topic || research) words.ExceptWith(["save", "saved", "about"]);
        bool single = next || checkpoint || topic || research;
        // A text field and a nearby file change cannot establish a text edit.
        if (words.Contains("text") && words.Contains("changed")) words.Add("edited");
        bool needsEdit = words.Contains("edited") && !words.Contains("video") && !checkpoint && !next;
        var matches = new List<MemoryWindow>();
        var group = new List<Observation>();
        ProjectFact? project = null;

        void Flush()
        {
            if (group.Count == 0) return;
            group.Reverse();
            var remaining = new HashSet<string>(words);
            var relevant = new List<(Observation Row, int Hits)>();
            if (words.Count > 0)
            {
                foreach (var row in group)
                {
                    var terms = Words(row.Label);
                    if (row.Context?.TextChanged == true) terms = terms.Append("edited");
                    else if (needsEdit) terms = terms.Where(w => w != "edited");
                    var hits = terms.Where(words.Contains).Distinct().ToArray();
                    if (hits.Length == 0) continue;
                    remaining.ExceptWith(hits);
                    relevant.Add((row, hits.Length));
                }
            }
            if (remaining.Count == 0)
            {
                var ranked = relevant.OrderByDescending(hit => hit.Hits).Select(hit => hit.Row);
                matches.Add(new(group.ToArray(), Summarize(group, ranked)));
            }
            group.Clear();
            project = null;
        }

        foreach (var row in rows)
        {
            if (row.Category == Category.End || row.At > now ||
                ((today || yesterday) && row.At.LocalDateTime.Date != day)) continue;
            // A requested checkpoint, next step or visual must support the
            // query by itself. Nearby unrelated rows cannot supply its terms.
            if (checkpoint && row.Checkpoint == null || next && string.IsNullOrWhiteSpace(row.Checkpoint?.Next) ||
                topic && row.Visual == null) continue;
            if (research && row.Visual == null &&
                (row.Checkpoint == null || !Words(row.Checkpoint.Note).Contains("research"))) continue;
            if (group.Count > 0 && (single || row.At.LocalDateTime.Date != group[0].At.LocalDateTime.Date ||
                row.At - group[^1].At > TimeSpan.FromMinutes(10) ||
                row.At - group[0].At > TimeSpan.FromMinutes(30) ||
                (row.Fact is { } f && project != null && (f.Alias != project.Alias || f.Focus != project.Focus))))
                Flush();
            project ??= row.Fact;
            group.Add(row);
        }
        Flush();
        matches.Reverse();
        if (!daily) return matches.ToArray();

        // Sum observations only. Never infer total hours or count unique
        // changed files from samples across separate batches.
        return matches.GroupBy(m => m.Evidence[0].At.LocalDateTime.Date)
            .Select(g => Day(g.SelectMany(m => m.Evidence).ToArray())).ToArray();
    }

    private static MemoryWindow Day(Observation[] evidence)
    {
        var lines = new List<string>();
        void Report(string label, IEnumerable<string> values)
        {
            var items = values.Distinct().ToArray();
            if (items.Length == 0) return;
            string more = items.Length > 3 ? $" + {items.Length - 3} more" : "";
            lines.Add($"{label} · {string.Join(", ", items.Take(3))}{more}");
        }

        Report("Apps", evidence.Where(r => r.Context != null || r.Category is Category.Editor or Category.Terminal)
            .Select(r => r.Context?.App ?? r.Label));
        Report("Project changes", evidence.Where(r => r.Fact != null).Select(r => r.Fact!.Alias));
        Report("Saved topics", evidence.Where(r => r.Visual != null).Select(r => r.Visual!.Topic));
        var checkpoints = evidence.Where(r => r.Checkpoint != null).ToArray();
        if (checkpoints.Length > 0) lines.Add($"Latest checkpoint · {checkpoints[0].Checkpoint!.Note}");
        var next = checkpoints.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Checkpoint!.Next));
        if (next != null) lines.Add($"Saved next step · {next.Checkpoint!.Next}");
        return new(evidence, string.Join("\n", lines), Daily: true);
    }

    private static string Summarize(List<Observation> group, IEnumerable<Observation> relevant)
    {
        // Prefer matching rows, then the most recent example of each signal.
        var ordered = relevant.Concat(group).ToArray();
        var lines = new List<string>();
        var checkpoint = ordered.FirstOrDefault(r => r.Checkpoint != null)?.Checkpoint;
        if (checkpoint != null)
        {
            lines.Add($"Your checkpoint · {checkpoint.Note}");
            if (!string.IsNullOrWhiteSpace(checkpoint.Next)) lines.Add($"Saved next step · {checkpoint.Next}");
        }
        var topics = ordered.Where(r => r.Visual != null).Select(r => r.Visual!.Topic).Distinct().Take(2).ToArray();
        if (topics.Length > 0) lines.Add("Saved image topic · " + string.Join(", ", topics));
        var roles = ordered.Where(r => r.Context != null)
            .DistinctBy(r => (r.Context!.App, r.Context.Role)).Take(2).ToArray();
        if (roles.Length > 0) lines.Add(string.Join("   /   ", roles.Select(r => r.Label)));
        var project = ordered.FirstOrDefault(r => r.Fact != null);
        if (project != null) lines.Add(project.Label);
        var apps = ordered.Where(r => r.Category is Category.Editor or Category.Terminal)
            .Select(r => r.Label).Distinct().Where(app => !roles.Any(r => r.Context!.App == app))
            .Select(app => $"{app} in foreground").ToArray();
        if (apps.Length > 0) lines.Add(string.Join("   /   ", apps));
        return string.Join("\n", lines);
    }
}
