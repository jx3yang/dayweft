using System;
using System.Collections.Generic;
using System.Linq;

namespace Dayweft;

// These are windows of nearby observations. Neither continuous work nor a
// relationship between the foreground app and a file change can be inferred.
internal sealed record MemoryWindow(Observation[] Evidence, string Summary)
{
    public string Caption
    {
        get
        {
            var first = Evidence[^1].At.LocalDateTime;
            var last = Evidence[0].At.LocalDateTime;
            var range = first == last ? $"{first:MMM d · h:mm:ss tt}" : $"{first:MMM d · h:mm tt} – {last:h:mm tt}";
            return $"{range}   /   {Evidence.Length} {(Evidence.Length == 1 ? "observation" : "observations")}";
        }
    }
}

internal static class Memory
{
    // A small, inspectable query vocabulary. Unrecognized words stay in the
    // query so a request like "did tests pass?" cannot return changes alone.
    private static IEnumerable<string> Words(string text)
    {
        foreach (var word in text.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var token = word.Trim('?', '.', ',', ':', '!', '"', '·');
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
        // A text field and a nearby file change cannot establish a text edit.
        if (words.Contains("text") && words.Contains("changed")) words.Add("edited");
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
            if (group.Count > 0 && (row.At.LocalDateTime.Date != group[0].At.LocalDateTime.Date ||
                row.At - group[^1].At > TimeSpan.FromMinutes(10) ||
                row.At - group[0].At > TimeSpan.FromMinutes(30) ||
                (row.Fact is { } f && project != null && (f.Alias != project.Alias || f.Focus != project.Focus))))
                Flush();
            project ??= row.Fact;
            group.Add(row);
        }
        Flush();
        matches.Reverse();
        return matches.ToArray();
    }

    private static string Summarize(List<Observation> group, IEnumerable<Observation> relevant)
    {
        // Prefer matching rows, then the most recent example of each signal.
        var ordered = relevant.Concat(group).ToArray();
        var roles = ordered.Where(r => r.Context != null).Select(r => r.Label).Distinct().Take(2);
        var apps = ordered.Where(r => r.Category is Category.Editor or Category.Terminal)
            .Select(r => r.Label).Distinct().Select(app => $"{app} in foreground");
        var project = ordered.FirstOrDefault(r => r.Fact != null);
        var lines = new List<string>();
        if (roles.Any()) lines.Add(string.Join("   /   ", roles));
        if (project != null) lines.Add(project.Label);
        if (apps.Any()) lines.Add(string.Join("   /   ", apps));
        return string.Join("\n", lines);
    }
}
