using System;
using System.Threading;
using System.Windows.Automation;
using Dayweft;

internal static class ContextProbeChecks
{
    internal static void Run()
    {
        static void Check(bool passed, string reason)
        {
            if (!passed) throw new Exception("Context probe check failed for " + reason);
        }

        Check(Foreground.ContextApp("Code", 0, false) == "Editor", "editor");
        Check(Foreground.ContextApp("WINWORD", 0, false) == "Word processor", "word processor");
        Check(Foreground.ContextApp("excel", 0, false) == "Spreadsheet", "spreadsheet");
        Check(Foreground.ContextApp("powerpnt", 0, false) == "Presentation", "presentation");
        Check(Foreground.ContextApp("explorer", 0, true) == "File explorer", "folder window");
        Check(Foreground.ContextApp("explorer", 0, false) == null, "desktop excluded");
        Check(Foreground.ContextApp("vlc", 300000, false) == null, "idle player excluded");
        foreach (var name in new[] { "chrome", "firefox", "msedge", "keepass", "windowsterminal", "CodeHelper" })
            Check(Foreground.ContextApp(name, 0, true) == null, "unsupported process");

        var edit = ContextProbe.Classify("Editor", 42, 42, false, ControlType.Edit);
        Check(edit?.Summary == "Editor · Text field focused", "focused role");
        Check(ContextProbe.Classify("Spreadsheet", 42, 42, false, ControlType.DataItem)?.Role == "Grid", "grid");
        Check(ContextProbe.Classify("Editor", 42, 43, false, ControlType.Edit) == null, "other process");
        Check(ContextProbe.Classify("Editor", 42, 42, false, ControlType.Window) == null, "unknown role");
        Check(ContextProbe.Classify("Editor", 42, 42, false, ControlType.Slider) == null, "unsupported pair");
        Check(ContextProbe.Classify("Media player", 42, 42, false, ControlType.Button)?.IsPlayback == false,
            "media button focus does not imply playback");
        Check(new ContextFact("Word processor", "Document", true).Valid, "document notification");
        Check(!new ContextFact("Editor", "Tree", true).Valid &&
            !new ContextFact("Media player", "Playing", true).Valid, "impossible change fields");
        Check(!new ContextFact("Editor", "Playing").Valid, "invalid playback source");
        Check(!new ContextFact("synthetic-private", "Document").Valid, "unapproved app");
        Check(!new ContextFact("Editor", "synthetic-private").Valid, "unapproved role");
        foreach (var flag in new object?[] { true, null, AutomationElement.NotSupported, "false", 0 })
            Check(ContextProbe.Classify("Editor", 42, 42, flag, ControlType.Edit) == null, "password or unknown");

        // No real foreground reads. A simulated provider blocks while a second
        // attempt, timeout and disposal exercise the boundaries of the worker.
        using var probe = new ContextProbe(null);
        var limit = TimeSpan.FromSeconds(5);
        Check(probe.ReadAsync(_ => edit, limit).GetAwaiter().GetResult() == edit, "MTA delivery");
        Check(probe.ReadAsync(_ => throw new InvalidOperationException(), limit).GetAwaiter().GetResult() == null,
            "provider failure");
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var reading = probe.ReadAsync(_ =>
        {
            started.Set();
            release.Wait(limit);
            return edit;
        }, limit);
        try
        {
            Check(started.Wait(limit), "worker entered");
            Check(probe.ReadAsync(_ => edit, limit).GetAwaiter().GetResult() == null, "single worker");
            probe.Dispose();
        }
        finally { release.Set(); }
        Check(reading.GetAwaiter().GetResult() == null, "ignore completion after pause");
        using var next = new ContextProbe(null);
        Check(next.ReadAsync(_ => { Thread.Sleep(150); return edit; }, TimeSpan.FromMilliseconds(40))
            .GetAwaiter().GetResult() == null, "timeout");
        Console.WriteLine("PASS Context role allowlist, unsupported inputs and worker lifecycle");
    }
}
