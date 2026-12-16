using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Dayweft;

// Closed pairs also validated on disk. Playback states belong to the separately
// permissioned media source and can never be derived from a focused control.
internal sealed record ContextFact(string App, string Role, bool TextChanged = false)
{
    internal bool Valid => (!TextChanged || Role is "Text field" or "Document") && App switch
    {
        "Editor" or "Word processor" or "Presentation" =>
            Role is "Document" or "Text field" or "Tree" or "List" or "Button",
        "Spreadsheet" => Role is "Grid" or "Text field" or "List" or "Button",
        "File explorer" => Role is "Tree" or "List" or "Grid" or "Button",
        "Media player" => Role is "Button" or "List" or "Slider" or "Playing" or "Paused",
        _ => false
    };

    internal bool IsPlayback => App == "Media player" && Role is "Playing" or "Paused";
    internal string Summary => IsPlayback ? $"{App} · {Role}" : $"{App} · {Role} focused" +
        (TextChanged ? " · Text changed" : "");
}

internal sealed class ContextProbe(TestProfile? profile) : IDisposable
{
    // At most one outstanding UIA call across recording sessions. Native providers
    // can hang indefinitely. Never queue another worker behind a stuck provider.
    private static int busy;
    private volatile bool disposed;

    internal Task<ContextFact?> ReadAsync() => ReadAsync(Sample, TimeSpan.FromMilliseconds(2250));

    internal async Task<ContextFact?> ReadAsync(Func<Func<bool>, ContextFact?> sample, TimeSpan timeout)
    {
        if (disposed || Interlocked.CompareExchange(ref busy, 1, 0) != 0) return null;
        var start = Stopwatch.GetTimestamp();
        bool Active() => !disposed && Stopwatch.GetElapsedTime(start) < timeout;
        var pending = Task.Run(() =>
        {
            try
            {
                return Active() && Thread.CurrentThread.GetApartmentState() == ApartmentState.MTA
                    ? sample(Active) : null;
            }
            // Providers can throw COM, element, security or transport errors.
            // Neither their messages nor a fallback classification should escape.
            catch (Exception) { return null; }
            finally { Volatile.Write(ref busy, 0); }
        });
        try
        {
            var fact = await pending.WaitAsync(timeout).ConfigureAwait(false);
            return Active() ? fact : null;
        }
        catch (TimeoutException) { return null; }
    }

    private ContextFact? Sample(Func<bool> active)
    {
        var before = Foreground.ContextWindow(profile);
        if (before == null || !active()) return null;
        var (_, pid, app) = before.Value;
        // Only hold the element on the sampling worker. No child enumeration.
        var request = new CacheRequest { TreeScope = TreeScope.Element };
        request.Add(AutomationElement.ProcessIdProperty);
        request.Add(AutomationElement.IsPasswordProperty);
        request.Add(AutomationElement.ControlTypeProperty);
        using (request.Activate())
        {
            if (!active() || Foreground.ContextWindow(profile) != before) return null;
            var element = AutomationElement.FocusedElement;
            if (element == null || !active()) return null;
            // Suppress UIA defaults. A missing IsPassword must not become false.
            ContextFact? Inspect(AutomationElement item) => Classify(app, pid,
                item.GetCachedPropertyValue(AutomationElement.ProcessIdProperty, true),
                item.GetCachedPropertyValue(AutomationElement.IsPasswordProperty, true),
                item.GetCachedPropertyValue(AutomationElement.ControlTypeProperty, true));
            var fact = Inspect(element);
            if (fact == null || !active() || Foreground.ContextWindow(profile) != before) return null;
            if (fact.Role is not ("Document" or "Text field")) return fact;

            // This event has no text payload. Keep one bit for this sample.
            // Never use ValuePattern, TextPattern ranges or property-change events.
            int changed = 0;
            AutomationEventHandler handler = (_, _) => Interlocked.Exchange(ref changed, 1);
            Automation.AddAutomationEventHandler(TextPattern.TextChangedEvent, element, TreeScope.Element, handler);
            try
            {
                var start = Stopwatch.GetTimestamp();
                while (active() && Volatile.Read(ref changed) == 0 &&
                    Stopwatch.GetElapsedTime(start) < TimeSpan.FromMilliseconds(950))
                    Thread.Sleep(40);
            }
            finally { Automation.RemoveAutomationEventHandler(TextPattern.TextChangedEvent, element, handler); }

            if (!active() || Foreground.ContextWindow(profile) != before) return null;
            var final = AutomationElement.FocusedElement;
            if (final == null || Inspect(final) != fact || !Automation.Compare(element, final) ||
                !active() || Foreground.ContextWindow(profile) != before) return null;
            return fact with { TextChanged = Volatile.Read(ref changed) != 0 };
        }
    }

    internal static ContextFact? Classify(string app, int expectedPid, object? pid, object? password, object? type)
    {
        if (expectedPid <= 0 || pid is not int owner || owner != expectedPid || password is not false ||
            type is not ControlType control) return null;
        var role = control == ControlType.Document ? "Document"
            : control == ControlType.Edit ? "Text field"
            : control == ControlType.Tree || control == ControlType.TreeItem ? "Tree"
            : control == ControlType.List || control == ControlType.ListItem ? "List"
            : control == ControlType.DataGrid || control == ControlType.DataItem ? "Grid"
            : control == ControlType.Button ? "Button"
            : control == ControlType.Slider ? "Slider" : "";
        var fact = new ContextFact(app, role);
        return fact.Valid ? fact : null;
    }

    public void Dispose() => disposed = true;
}
