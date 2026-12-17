using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Dayweft;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

internal static class Program
{
    private static int assertions;
    private static void Check(bool result, string label)
    {
        if (!result) throw new Exception(label);
        Console.WriteLine($"OK {++assertions} · {label}");
    }

    private static void Reject<T>(Action action, string label) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, label); return; }
        throw new Exception("Expected rejection: " + label);
    }

    [STAThread]
    public static void Main()
    {
        VisualChecks.Run();
        MemoryChecks.Run();
        ContextProbeChecks.Run();
        RevisionChecks.Run();
        ProjectWatcherChecks.Run();
        var demo = new Replay("resume");
        Check(demo.Evidence.Select(e => e.Id).SequenceEqual(["e2", "e4"]), "grounded sample");
        var other = new Replay("switching");
        Check(other.Evidence.Single().Project == "Orbit" && other.Visible.Length == 5, "local midnight");
        other.Hide(other.Evidence.Single());
        Check(other.Evidence.Last().Project == "Atlas", "recompute after hide");
        other.Reset();
        Check(other.Evidence.Single().Id == "e4", "restore sample");
        Check(Foreground.Classify("Code", 1) == Category.Editor, "VS Code");
        Check(Foreground.Classify("WindowsTerminal", 1) == Category.Terminal, "Windows Terminal");
        Check(Foreground.Classify("Code", 300000) == Category.End, "five-minute idle boundary");
        Check(Foreground.Classify("synthetic-secret", 1) == Category.End, "unknown app excluded");

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            using var store = new ProtectedHistory(path);
            var now = new DateTimeOffset(2026, 12, 16, 12, 30, 0, TimeSpan.Zero);
            var activity = new Activity(store);
            activity.Sample(Category.Editor, now);
            Check(!activity.Recording && activity.Rows.Length == 0, "cold start paused");
            Reject<InvalidOperationException>(() => activity.Start(false, false, now), "empty consent");
            activity.Start(true, false, now);
            activity.Sample(Category.Terminal, now);
            Check(activity.Rows.Length == 0, "excluded terminal");
            activity.Sample(Category.Editor, now);
            activity.Sample(Category.Editor, now);
            activity.Pause(now.AddMinutes(1));
            activity.Sample(Category.Editor, now.AddMinutes(2));
            Check(activity.Rows.Length == 2 && activity.Rows.Last().Category == Category.End, "dedupe and pause");
            var file = Path.Combine(path, "activity.v1");
            var encrypted = File.ReadAllBytes(file);
            var plaintext = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            using var doc = JsonDocument.Parse(plaintext);
            Check(doc.RootElement[0].EnumerateObject().Select(p => p.Name).Order()
                .SequenceEqual(["At", "Category", "Id"]), "closed disk vocabulary");
            Check(store.Read().SequenceEqual(activity.Rows), "DPAPI round trip");
            using var duplicate = new ProtectedHistory(path);
            Reject<IOException>(() => duplicate.Read(), "second writer");
            activity.Start(false, true, now.AddMinutes(30));
            activity.Sample(Category.Terminal, now.AddMinutes(31));
            activity.Pause(now.AddMinutes(32));
            Check(activity.Recall(4, now.AddHours(1)).Length == 1, "only terminal starts");
            activity.Forget(now.AddMinutes(17), now.AddMinutes(32));
            var restored = new Activity(store);
            restored.Load(now.AddHours(1));
            Check(!restored.Recording && restored.Rows.Length == 2, "forget and restart");
            restored.Prune(now.AddDays(8));
            Check(store.Read().Length == 0, "retention");
            var fact = new ProjectFact("Atlas", "Debugging", "test", "C#", 2);
            Observation Change(int minutes, ProjectFact f) =>
                new(Guid.NewGuid(), now.AddMinutes(-minutes), Category.Project, f);
            var summary = ProjectPanel.Recap([Change(0, fact), Change(1, fact),
                Change(3, fact with { Kind = "source" }), Change(4, fact with { Alias = "Orbit", Kind = "ui", Language = "XAML" }),
                Change(6, fact with { Focus = "Maintenance", Kind = "config", Language = "JSON" }),
                Change(31, fact with { Kind = "revision", Language = "", Count = 1 })]);
            Check(summary.EndsWith("tests + source"), "limit related evidence to the same label, goal and time window");
            restored.Start(true, false, now);
            restored.CaptureProject([fact], now);
            restored.Pause(now);
            Check(store.Read().Length == 0, "editor permission excludes project data");
            restored.Start(false, false, now, "Atlas", "Debugging");
            restored.CaptureProject([fact], now);
            restored.Pause(now);
            restored.CaptureProject([fact], now);
            Check(store.Read().Single().Label == "Atlas · Goal: Debugging · 2 C# test files changed",
                "counts support file changes only");
            Check(restored.Recall(0, now).Length == 0, "project change never creates an app start");
            foreach (var bad in new[] { fact with { Alias = "unsafe/path" }, fact with { Focus = "secret" },
                fact with { Language = "private.cs" }, fact with { Kind = "passed" }, fact with { Count = -1 } })
                Reject<InvalidDataException>(() => store.Write([new(Guid.NewGuid(), now, Category.Project, bad)]),
                    "reject unexpected project metadata");
            restored.Start(false, false, now, "Orbit", "Debugging");
            Reject<InvalidDataException>(() => restored.CaptureProject([fact], now), "wrong project");
            restored.Forget(DateTimeOffset.MinValue, now);
            Check(store.Read().Length == 0, "project deletion");
            var grid = new ContextFact("Spreadsheet", "Grid");
            var playing = PlaybackProbe.Classify("Spotify.exe", Status.Playing)!;
            Check(playing?.IsPlayback == true &&
                PlaybackProbe.Classify("vlc.exe", Status.Paused)?.Role == "Paused" &&
                PlaybackProbe.Classify("msedge.exe", Status.Playing) == null &&
                PlaybackProbe.Classify("vlc.exe", Status.Stopped) == null &&
                PlaybackProbe.Classify("private/vlc.exe", Status.Playing) == null, "only known media sessions");
            restored.Start(false, false, now, allowContext: true);
            restored.CaptureContext(grid, playing, now);
            restored.CaptureContext(grid, playing, now.AddSeconds(3));
            Check(store.Read().Single().Context == grid, "no folder required, deduplicate focus, omit playback");
            restored.CaptureContext(null, null, now.AddSeconds(6));
            restored.CaptureContext(grid, null, now.AddSeconds(9));
            restored.Pause(now.AddSeconds(10));
            restored.CaptureContext(new("Editor", "Document"), null, now.AddSeconds(11));
            Check(store.Read().Length == 2, "coverage gap ends deduplication, pause denies late context");
            restored.Start(false, false, now.AddMinutes(1), allowMedia: true);
            restored.CaptureContext(grid, playing, now.AddMinutes(1));
            Check(store.Read().Length == 3 && store.Read().Last().Context == playing, "playback alone");
            Reject<InvalidDataException>(() => restored.CaptureContext(null, grid, now.AddMinutes(2)), "crossed consent");
            Reject<InvalidDataException>(() => store.Write([new(Guid.NewGuid(), now, Category.Editor, Context: grid)]),
                "reject context on app observation");
            Reject<InvalidDataException>(() => store.Write([new(Guid.NewGuid(), now, Category.Context,
                Context: new("Editor", "synthetic-secret"))]), "reject free text on disk");
            restored.Forget(DateTimeOffset.MinValue, now.AddMinutes(2));
            Check(store.Read().Length == 0, "context erased");
            Check(WindowTopic.Approved(new("Editor", "Document")) &&
                !WindowTopic.Approved(new("File explorer", "List")) && !WindowTopic.Approved(null) &&
                !WindowTopic.Approved(new("Editor", "Button")), "window focus boundary");
            var note = new CheckpointFact("Reviewed calendar layout", "Check keyboard navigation");
            var mark = new Observation(Guid.NewGuid(), now, Category.Checkpoint, Checkpoint: note);
            var topic = new Observation(Guid.NewGuid(), now, Category.Visual, Visual: new("GitHub Actions"));
            foreach (var bad in new[] { "password: example", "api_key", "https://example.org", "123456",
                        "name@example.org", "line\nline", new string('a', 121) })
                Check(!(note with { Note = bad }).Valid && !(note with { Next = bad }).Valid,
                    "reject sensitive checkpoint fields");
            Check(!((topic with { Checkpoint = note }).Valid) && !(mark with { Visual = topic.Visual }).Valid,
                "only one manual source per row");
            restored.SaveManual(mark, now);
            restored.SaveManual(topic, now);
            Check(store.Read().SequenceEqual([mark, topic]), "protected visual and checkpoint round trip");
            restored.Remove(topic.Id, now);
            Check(store.Read().Single() == mark, "remove one visual item");
            restored.SaveManual(topic, now);
            restored.Prune(now.AddDays(8));
            Check(store.Read().Single() == mark, "keep checkpoints past visual expiry");
            restored.Remove(mark.Id, now.AddDays(8));
            Check(store.Read().Length == 0, "remove one checkpoint");
            restored.Start(true, false, now);
            Reject<InvalidOperationException>(() => restored.SaveManual(mark, now), "manual save during recording");
            var many = Enumerable.Range(0, 257).Select(i => mark with { Id = Guid.NewGuid(),
                At = now.AddDays(-9).AddMinutes(i) }).ToArray();
            var appRows = Enumerable.Range(0, 4097).Select(i =>
                new Observation(Guid.NewGuid(), now.AddSeconds(i), Category.Editor)).ToArray();
            store.Write([.. many, .. appRows]);
            restored.Load(now.AddHours(2));
            Check(restored.Rows.SequenceEqual(many.Skip(1).Concat(appRows.Skip(1))),
                "observation traffic does not evict saved checkpoints");
            restored.Forget(now, now.AddHours(2));
            Check(restored.Rows.SequenceEqual(many.Skip(1)), "forget cutoff preserves earlier checkpoints");
            restored.Forget(DateTimeOffset.MinValue, now.AddHours(2));
            Check(store.Read().Length == 0, "erase includes long-lived checkpoints");
            var app = new Application();
            var view = new MainWindow(store, desktop: false);
            view.Measure(new Size(640, 740));
            view.Arrange(new Rect(0, 0, 640, 740));
            Check(view.Facts.Children.Count == 2, "WPF sample rendered");
            view.Scenario.SelectedIndex = 1;
            ((Button)view.Facts.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(view.Samples.SelectedItem is Sample { Id: "e4" }, "citation selects evidence");
            view.HideButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(view.Project.Text == "Atlas", "WPF hide and recompute");
            view.ActivityTab.IsChecked = true;
            Check(!view.StartButton.IsEnabled, "UI requires opt-in");
            view.Editors.IsChecked = true;
            Check(view.StartButton.IsEnabled, "checking a category enables Start without a mouse click");
            view.Editors.IsChecked = false;
            Check(!view.StartButton.IsEnabled, "removing the only category disables Start");
            view.RecallTab.IsChecked = true;
            Check(view.History.Items.Count == 0, "no fixture leakage into Recall");
            view.Close();
            encrypted[^1] ^= 1;
            File.WriteAllBytes(file, encrypted);
            Reject<CryptographicException>(() => restored.Start(true, true, now), "corrupted store");
            Check(!restored.Recording && encrypted.SequenceEqual(File.ReadAllBytes(file)), "fail closed");
        }
        finally { Directory.Delete(path, recursive: true); }
        using var fail = new BrokenHistory();
        var journal = new Activity(fail);
        journal.Start(true, true, DateTimeOffset.UtcNow);
        fail.Fail = true;
        Reject<IOException>(() => journal.Sample(Category.Editor, DateTimeOffset.UtcNow), "failed write");
        Check(!journal.Recording && journal.Rows.Length == 0, "revoke after write failure");
        Console.WriteLine($"{assertions} checks passed");
    }

    private sealed class BrokenHistory : IHistory, IDisposable
    {
        public bool Fail;
        public Observation[] Read() => [];
        public void Write(Observation[] rows) { if (Fail) throw new IOException(); }
        public void Dispose() { }
    }
}
