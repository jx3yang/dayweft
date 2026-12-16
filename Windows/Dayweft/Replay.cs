using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Dayweft;

// Only embedded synthetic fixtures reach this reader. Live history has no
// project fields, and never enters the replay or the evidence templates.
internal sealed record Sample(string Id, DateTimeOffset At, string? Project, string Text)
{
    public string Time => At.ToString("h:mm tt");
}

internal sealed class Replay
{
    private readonly List<Sample> events = [];
    private readonly HashSet<string> hidden = [];
    public Sample[] Visible => events.Where(e => !hidden.Contains(e.Id)).OrderBy(e => e.At).ThenBy(e => e.Id).ToArray();
    public string Day { get; }
    public string Question { get; }
    public void Hide(Sample item) => hidden.Add(item.Id);
    public void Reset() => hidden.Clear();

    public Sample[] Evidence
    {
        get
        {
            var candidates = Visible.Where(e => e.Project != null).ToArray();
            if (candidates.Length == 0) return [];
            var last = candidates[^1];
            if (candidates.Any(e => e.At == last.At && e.Project != last.Project)) return [];
            return candidates.Where(e => e.Project == last.Project).TakeLast(64).ToArray();
        }
    }

    public Replay(string scenario)
    {
        using var data = typeof(Replay).Assembly.GetManifestResourceStream($"Samples.{scenario}.json")
            ?? throw new InvalidDataException();
        using var doc = JsonDocument.Parse(data);
        var root = doc.RootElement;
        Question = root.GetProperty("question").GetString()!;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(root.GetProperty("time_zone").GetString()!);
        var day = TimeZoneInfo.ConvertTime(root.GetProperty("now").GetDateTimeOffset(), zone).Date.AddDays(-1);
        Day = day.ToString("dddd, MMMM d, yyyy");
        foreach (var item in root.GetProperty("events").EnumerateArray())
        {
            var at = TimeZoneInfo.ConvertTime(item.GetProperty("at").GetDateTimeOffset(), zone);
            if (at.Date != day) continue;
            var payload = item.GetProperty("payload");
            string? project = payload.TryGetProperty("project", out var key)
                ? root.GetProperty("local_aliases").GetProperty(key.GetString()!).GetString() : null;
            string text = item.GetProperty("kind").GetString() switch
            {
                "app.active" => payload.GetProperty("category").GetString() + " came into focus",
                "system.idle" => "Idle period began",
                "files.changed" => Change(payload),
                "revision.changed" => "Checked-out revision changed",
                _ => throw new InvalidDataException()
            };
            events.Add(new(item.GetProperty("id").GetString()!, at, project, text));
        }
    }

    private static string Change(JsonElement payload)
    {
        int count = payload.GetProperty("count").GetInt32();
        string language = payload.GetProperty("language").GetString() switch
        {
            "swift" => "Swift", "go" => "Go", _ => throw new InvalidDataException()
        };
        return $"{count} {language} {(count == 1 ? "file" : "files")} changed";
    }
}
