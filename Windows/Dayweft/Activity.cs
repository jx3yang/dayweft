using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dayweft;

internal enum Category { End, Editor, Terminal, Project, Context, Visual, Checkpoint }
internal sealed record Observation(Guid Id, DateTimeOffset At, Category Category,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ProjectFact? Fact = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ContextFact? Context = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] VisualFact? Visual = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CheckpointFact? Checkpoint = null)
{
    internal bool Valid => Id != Guid.Empty && Enum.IsDefined(Category) &&
        (Category == Category.Project ? Fact?.Valid == true : Fact == null) &&
        (Category == Category.Context ? Context?.Valid == true : Context == null) &&
        (Category == Category.Visual ? Visual?.Valid == true : Visual == null) &&
        (Category == Category.Checkpoint ? Checkpoint?.Valid == true : Checkpoint == null);
    public string Label => Checkpoint?.Summary ?? Visual?.Summary ?? Context?.Summary ?? Fact?.Summary ?? (Category == Category.End ? "Interval ended" : Category.ToString());
    public string Time => At.LocalDateTime.ToString("MMM d · h:mm:ss tt");
}

internal interface IHistory
{
    Observation[] Read();
    void Write(Observation[] rows);
}

internal sealed class ProtectedHistory(string directory) : IHistory, IDisposable
{
    private readonly string file = Path.Combine(directory, "activity.v1");
    private FileStream? owner;
    private static readonly JsonSerializerOptions Format = new()
    {
        IgnoreReadOnlyProperties = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private void Acquire()
    {
        if (owner != null) return;
        Directory.CreateDirectory(directory);
        // Hold one writer across Windows sessions for this user's history.
        owner = new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    public Observation[] Read()
    {
        Acquire();
        byte[] encrypted;
        try
        {
            if (new FileInfo(file).Length > 3_000_000) throw new InvalidDataException();
            encrypted = File.ReadAllBytes(file);
        }
        catch (FileNotFoundException) { return []; }
        byte[] data = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
        try
        {
            var rows = JsonSerializer.Deserialize<Observation[]>(data, Format) ?? throw new InvalidDataException();
            if (rows.Any(r => r == null || !r.Valid)
                || rows.DistinctBy(r => r.Id).Count() != rows.Length
                || !rows.SequenceEqual(rows.OrderBy(r => r.At))) throw new InvalidDataException();
            return rows;
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    public void Write(Observation[] rows)
    {
        Acquire();
        if (rows.Any(row => !row.Valid)) throw new InvalidDataException();
        var data = JsonSerializer.SerializeToUtf8Bytes(rows, Format);
        var stage = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            var encrypted = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
            if (encrypted.Length > 3_000_000) throw new InvalidDataException();
            using (var stream = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(encrypted);
                stream.Flush(true);
            }
            File.Move(stage, file, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(data);
            File.Delete(stage);
        }
    }

    public void Dispose() => owner?.Dispose();
}

// Called only on the UI dispatcher. Only this owner commits samples so no
// background queue can reinsert an event after pause or deletion.
internal sealed class Activity(IHistory store)
{
    private Category active;
    private bool editors, terminals, focusAllowed, mediaAllowed;
    private ContextFact? lastFocus, lastMedia;
    private DateTimeOffset focusAt, mediaAt;
    private string? project;
    private string goal = "";
    public bool Recording { get; private set; }
    public Observation[] Rows { get; private set; } = [];

    private void Update(Action action)
    {
        try { action(); }
        catch
        {
            Recording = false;
            project = null;
            active = Category.End;
            Rows = [];
            throw;
        }
    }

    private void Save(IEnumerable<Observation> next, DateTimeOffset now, bool force = false)
    {
        // Separate quotas prevent a busy project from evicting deliberate notes.
        // Scan newest first, preserving insertion order even for equal times.
        var cutoff = now.AddDays(-7);
        int notes = 0, observations = 0;
        var retained = new List<Observation>();
        foreach (var row in next.Reverse())
        {
            if (row.Category == Category.Checkpoint ? ++notes <= 256 :
                row.At > cutoff && ++observations <= 4096)
                retained.Add(row);
        }
        retained.Reverse();
        var kept = retained.ToArray();
        if (!force && Rows.SequenceEqual(kept)) return;
        store.Write(kept);
        Rows = kept;
    }

    public void Load(DateTimeOffset now) => Update(() =>
    {
        if (Recording) return;
        Rows = store.Read();
        Save(Rows, now);
    });

    public void Start(bool allowEditors, bool allowTerminals, DateTimeOffset now,
        string? alias = null, string focus = "Unspecified", bool allowContext = false, bool allowMedia = false) => Update(() =>
    {
        if (Recording || (alias == null ? !(allowEditors || allowTerminals || allowContext || allowMedia) : !ProjectFact.Allowed(alias, focus))) throw new InvalidOperationException();
        Load(now);
        if (Rows.LastOrDefault()?.At > now) throw new InvalidDataException();
        Save(Rows, now, force: true);
        project = alias;
        goal = focus;
        editors = allowEditors;
        terminals = allowTerminals;
        lastFocus = lastMedia = null;
        focusAllowed = allowContext;
        mediaAllowed = allowMedia;
        Recording = true;
    });

    public void Sample(Category input, DateTimeOffset now) => Update(() =>
    {
        if (!Recording) return;
        if (Rows.LastOrDefault()?.At > now) throw new InvalidDataException();
        var next = input switch
        {
            Category.Editor when editors => Category.Editor,
            Category.Terminal when terminals => Category.Terminal,
            _ => Category.End
        };
        if (next == active) return;
        List<Observation> rows = [.. Rows];
        if (active != Category.End) rows.Add(new(Guid.NewGuid(), now, Category.End));
        if (next != Category.End) rows.Add(new(Guid.NewGuid(), now, next));
        Save(rows, now);
        active = next;
    });

    internal void CaptureProject(ProjectFact[] facts, DateTimeOffset now) => Update(() =>
    {
        if (!Recording || project == null || facts.Length == 0) return;
        if (Rows.LastOrDefault()?.At > now || facts.Length > 128 ||
            facts.Any(f => !f.Valid || f.Alias != project || f.Focus != goal)) throw new InvalidDataException();
        Save(Rows.Concat(facts.Select(f => new Observation(Guid.NewGuid(), now, Category.Project, f))), now);
    });

    // Point observations, independent of app intervals. A gap breaks
    // deduplication. Refresh sustained states periodically for later recall.
    internal void CaptureContext(ContextFact? focus, ContextFact? media, DateTimeOffset now) => Update(() =>
    {
        if (!Recording) return;
        if (!focusAllowed) focus = null;
        if (!mediaAllowed) media = null;
        if (Rows.LastOrDefault()?.At > now ||
            focus != null && (!focus.Valid || focus.IsPlayback) ||
            media != null && (!media.Valid || !media.IsPlayback))
            throw new InvalidDataException();
        List<Observation> batch = [];
        if (focus != null && (focus != lastFocus || now - focusAt >= TimeSpan.FromMinutes(5)))
        {
            batch.Add(new(Guid.NewGuid(), now, Category.Context, Context: focus));
            focusAt = now;
        }
        if (media != null && (media != lastMedia ||
            media.Role == "Playing" && now - mediaAt >= TimeSpan.FromMinutes(5)))
        {
            batch.Add(new(Guid.NewGuid(), now, Category.Context, Context: media));
            mediaAt = now;
        }
        if (batch.Count > 0) Save(Rows.Concat(batch), now);
        lastFocus = focus;
        lastMedia = media;
    });

    internal void SaveManual(Observation entry, DateTimeOffset now) => Update(() =>
    {
        if (Recording || entry.Category is not (Category.Visual or Category.Checkpoint) ||
            !entry.Valid || entry.At != now) throw new InvalidOperationException();
        Load(now);
        if (Rows.LastOrDefault()?.At > now || Rows.Any(r => r.Id == entry.Id))
            throw new InvalidDataException();
        Save(Rows.Append(entry), now);
    });

    internal void Remove(Guid id, DateTimeOffset now) => Update(() =>
    {
        if (Recording) throw new InvalidOperationException();
        Load(now);
        Save(Rows.Where(r => r.Id != id || r.Category is not (Category.Visual or Category.Checkpoint)), now);
    });

    public void Pause(DateTimeOffset now)
    {
        project = null;
        lastFocus = lastMedia = null;
        Sample(Category.End, now);
        Recording = false;
    }

    public void Prune(DateTimeOffset now) => Update(() => Save(Rows, now));

    public void Forget(DateTimeOffset cutoff, DateTimeOffset now) => Update(() =>
    {
        if (Recording) throw new InvalidOperationException();
        Load(now);
        Save(Rows.Where(r => r.At < cutoff), now);
    });

    public Observation[] Recall(int filter, DateTimeOffset now)
    {
        var today = now.LocalDateTime.Date;
        return Rows.Reverse().Where(row => (row.Category is Category.Editor or Category.Terminal) && row.At <= now && filter switch
        {
            0 => true,
            1 => row.At.LocalDateTime.Date == today,
            2 => row.At.LocalDateTime.Date == today.AddDays(-1),
            3 => row.Category == Category.Editor,
            4 => row.Category == Category.Terminal,
            _ => false
        }).ToArray();
    }
}
