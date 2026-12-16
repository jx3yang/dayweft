using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dayweft;

internal enum Category { End, Editor, Terminal }
internal sealed record Observation(Guid Id, DateTimeOffset At, Category Category)
{
    public string Label => Category == Category.End ? "Interval ended" : Category.ToString();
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
            if (new FileInfo(file).Length > 2_000_000) throw new InvalidDataException();
            encrypted = File.ReadAllBytes(file);
        }
        catch (FileNotFoundException) { return []; }
        byte[] data = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
        try
        {
            var rows = JsonSerializer.Deserialize<Observation[]>(data, Format) ?? throw new InvalidDataException();
            if (rows.Any(r => r == null || !Enum.IsDefined(r.Category) || r.Id == Guid.Empty)
                || rows.DistinctBy(r => r.Id).Count() != rows.Length
                || !rows.SequenceEqual(rows.OrderBy(r => r.At))) throw new InvalidDataException();
            return rows;
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    public void Write(Observation[] rows)
    {
        Acquire();
        var data = JsonSerializer.SerializeToUtf8Bytes(rows, Format);
        var stage = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            var encrypted = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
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

// Called only on the UI dispatcher. Sampling and saving are synchronous so no
// background queue can reinsert an event after pause or deletion.
internal sealed class Activity(IHistory store)
{
    private Category active;
    private bool editors, terminals;
    public bool Recording { get; private set; }
    public Observation[] Rows { get; private set; } = [];

    private void Update(Action action)
    {
        try { action(); }
        catch
        {
            Recording = false;
            active = Category.End;
            Rows = [];
            throw;
        }
    }

    private void Save(IEnumerable<Observation> next, DateTimeOffset now, bool force = false)
    {
        var kept = next.Where(r => r.At > now.AddDays(-7)).TakeLast(4096).ToArray();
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

    public void Start(bool allowEditors, bool allowTerminals, DateTimeOffset now) => Update(() =>
    {
        if (Recording || !(allowEditors || allowTerminals)) throw new InvalidOperationException();
        Load(now);
        if (Rows.LastOrDefault()?.At > now) throw new InvalidDataException();
        Save(Rows, now, force: true);
        editors = allowEditors;
        terminals = allowTerminals;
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

    public void Pause(DateTimeOffset now)
    {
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
        return Rows.Reverse().Where(row => row.Category != Category.End && row.At <= now && filter switch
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
