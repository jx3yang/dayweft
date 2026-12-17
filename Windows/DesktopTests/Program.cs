using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DesktopTests;

/// Drives only the launched process. No reference to the app assembly, no
/// desktop-wide control search, coordinates, global input, or screenshots.
internal sealed partial class Program
{
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr owner, uint command);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr dialog, int item);
    private const uint EnabledPopup = 6;
    private const int YesButton = 6;

    private readonly Guid run = Guid.NewGuid();
    private string Workspace => Path.Combine(Path.GetTempPath(), "Dayweft-DesktopTests", run.ToString("D"), "Workspace");
    private Process app = null!;
    private AutomationElement root = null!;
    private IntPtr handle;
    private string step = "Initialize driver";

    [MTAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1 || !File.Exists(args[0]))
        {
            Console.Error.WriteLine("Usage: DesktopTests.exe <path to Dayweft.exe>");
            return 2;
        }
        var driver = new Program();
        try
        {
            driver.Run(Path.GetFullPath(args[0]));
            Console.WriteLine("PASS Desktop flow complete");
            return 0;
        }
        catch (Exception error)
        {
            // Never print window contents, file paths or arbitrary automation errors.
            Console.Error.WriteLine($"FAIL {driver.step} ({error.GetType().Name})");
            return 1;
        }
    }

    private void Run(string target)
    {
        var profile = Path.Combine(Path.GetTempPath(), "Dayweft-DesktopTests", run.ToString("D"));
        if (Directory.Exists(profile)) throw new IOException();
        try
        {
            Launch(target);
            step = "Save demo proof";
            WindowProof.Save(handle, "demo");
            ExerciseDemo();
            ExerciseVisionDemo();
            ExerciseRecording();
            ExerciseSaves(profile);
            Quit();

            Launch(target);
            OpenActivity();
            Check("History survived restart", HasEditor);
            Select("ProjectTab");
            Search("Atlas debugging test");
            Check("Project evidence survived restart", HasTest);
            Select("MemoryTab");
            SearchMemory("editor test");
            Check("Context and related evidence survived restart", HasContext);
            CheckSavedMemory();
            Select("ActivityTab");
            DeleteHistory();
            Select("MemoryTab");
            Check("Erase refreshed memory", MemoryEmpty);
            WindowProof.Save(handle, "erased");
            Quit();

            Launch(target);
            OpenActivity();
            Check("Deletion survived restart", Empty);
            Select("ProjectTab");
            Check("Project evidence erased", () => Text("ProjectSummary") == "No recorded changes.");
            Select("MemoryTab");
            Check("Memory deletion survived restart", MemoryEmpty);
            Quit();
        }
        finally
        {
            // Delete only known files from this run's profile.
            CleanupProcess();
            if (Directory.Exists(profile))
            {
                var previous = step;
                step = "Remove isolated profile";
                if (File.GetAttributes(profile).HasFlag(FileAttributes.ReparsePoint)) throw new IOException();
                File.Delete(Path.Combine(profile, "sample.png"));
                File.Delete(Path.Combine(profile, "activity.v1"));
                File.Delete(Path.Combine(profile, "activity.v1.lock"));
                if (Directory.Exists(Workspace))
                {
                    var git = Path.Combine(Workspace, ".git");
                    if (File.GetAttributes(Workspace).HasFlag(FileAttributes.ReparsePoint) ||
                        File.GetAttributes(git).HasFlag(FileAttributes.ReparsePoint)) throw new IOException();
                    File.Delete(Path.Combine(git, "HEAD"));
                    Directory.Delete(git);
                    File.Delete(Path.Combine(Workspace, "CalculatorTests.cs"));
                    File.Delete(Path.Combine(Workspace, ".env"));
                    Directory.Delete(Workspace);
                }
                Directory.Delete(profile);
                step = previous;
            }
        }
    }

    private void Launch(string target)
    {
        step = "Launch Dayweft";
        app = Process.Start(new ProcessStartInfo(target)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(target)!,
            ArgumentList = { "--desktop-test", run.ToString("D"), Environment.ProcessId.ToString() }
        }) ?? throw new InvalidOperationException();
        Check("Isolated Dayweft window", () =>
        {
            app.Refresh();
            handle = app.MainWindowHandle;
            if (handle == IntPtr.Zero) return false;
            root = AutomationElement.FromHandle(handle);
            return root.Current.ProcessId == app.Id && root.Current.AutomationId == $"DesktopTest_{run:D}";
        }, 25);
        Check("Starts paused on the demo", () => Text("Status").Contains("Paused") && Text("Project") == "Atlas");
    }

    private void ExerciseDemo()
    {
        Choose("Scenario", "Project switch");
        Check("Project switch selects Orbit", () => Text("Project") == "Orbit");
        Click("Fact_e4");
        Check("Citation selects an observation", () => Control("HideButton").Current.IsEnabled);
        Click("HideButton");
        Check("Hiding cited row recomputes Atlas", () => Text("Project") == "Atlas");
        Click("ResetButton");
        Check("Reset restores Orbit", () => Text("Project") == "Orbit");
    }

    private void ExerciseVisionDemo()
    {
        void Expect(string expected, string proof)
        {
            Check($"OCR demo {proof}", () => Text("VisionResult") == expected &&
                Control("BuildSample").Current.IsEnabled, 20);
            WindowProof.Save(handle, proof);
        }

        Click("TryVision");
        Expect("GitHub Actions", "vision-build");
        Check("Build evidence from OCR", () => Text("VisionEvidence").Contains("workflow"));
        bool benchmark = Environment.GetEnvironmentVariable("DAYWEFT_TEST_QWEN") == "1";
        void Describe(string proof, string cue)
        {
            var timer = Stopwatch.StartNew();
            Click("SummarizeSample");
            Check("Qwen preview finishes", () => Control("SummarizeSample").Current.IsEnabled
                && Text("SampleSummary").Length > 0, 195);
            WindowProof.Save(handle, proof);
            if (benchmark)
            {
                Console.WriteLine($"INFO {proof} cold request including OCR {timer.ElapsedMilliseconds} ms");
                Check("Generated description grounded in synthetic image", () =>
                    Text("SampleSummary").StartsWith("Qwen · ") &&
                    Text("SampleSummary").Contains(cue, StringComparison.OrdinalIgnoreCase));
            }
            else Check("Optional pack absent", () => Text("SampleSummary").StartsWith("Install the optional"));
            Click("ClearSampleSummary");
            Check("Summary dismissed", () => Text("SampleSummary") == "");
        }
        Describe("qwen-build", "GitHub");
        Click("InputStage");
        Expect("Start with pixels", "vision-input");
        Click("MatchStage");
        Expect("Match recognized text", "vision-matches");
        Click("PrivateSample");
        Expect("No safe topic recognized", "vision-private");
        Check("Blocked sample clears evidence", () => Text("VisionEvidence") == "No matches to display");
        Click("SummarizeSample");
        Check("Sensitive sample blocked before inference", () => Text("SampleSummary").StartsWith("Skipped."), 20);
        WindowProof.Save(handle, "qwen-blocked");
        Click("FlightSample");
        Expect("Trip planning", "vision-flights");
        Check("Sample change clears summary", () => Text("SampleSummary") == "");
        if (benchmark) Describe("qwen-flights", "flight");
        Click("VagueSample");
        Expect("No safe topic recognized", "vision-vague");
        Click("BackToDemo");
        Select("MemoryTab");
        Check("Vision examples stay out of history", MemoryEmpty);
    }

    private void OpenActivity()
    {
        Select("ActivityTab");
        Check("Explicit category consent required", () => !Control("StartButton").Current.IsEnabled
            && Pattern<TogglePattern>(Control("Editors"), TogglePattern.Pattern).Current.ToggleState == ToggleState.Off
            && Pattern<TogglePattern>(Control("ContextConsent"), TogglePattern.Pattern).Current.ToggleState == ToggleState.Off);
    }

    private bool Empty() => Text("Recap") == "No matching starts recorded.";
    private bool HasEditor() => Text("Recap").Contains("Editor") && Text("Recap").Contains("1 recorded start");

    private void Search(string query) =>
        Pattern<ValuePattern>(Control("ProjectSearch"), ValuePattern.Pattern).SetValue(query);

    private bool HasTest() => Text("ProjectSummary").Contains("Atlas · Goal: Debugging · 1 C# test file changed");

    private void SearchMemory(string query) =>
        Pattern<ValuePattern>(Control("MemorySearch"), ValuePattern.Pattern).SetValue(query);

    private bool MemoryEmpty() => Text("MemorySummary") == "No recorded activity.";

    private bool HasContext()
    {
        var summary = Text("MemorySummary");
        return summary.Contains("Editor") && summary.Contains("Text field") && summary.Contains("Atlas")
            && summary.Contains("test") && !summary.Contains("synthetic-marker");
    }

    private void ExercisePasswordExclusion()
    {
        Pattern<TogglePattern>(Control("ContextConsent"), TogglePattern.Pattern).Toggle();
        Check("Separate foreground context consent", () =>
            Pattern<TogglePattern>(Control("ContextConsent"), TogglePattern.Pattern).Current.ToggleState == ToggleState.On);
        Click("StartButton");
        Check("Context locked during sampling", () =>
            Text("Status").Contains("Recording") && !Control("ContextConsent").Current.IsEnabled);
        step = "Show synthetic password control";
        using (var editor = new EditorWindow(password: true))
        {
            Check("Editor category sampled with password control focused", () => editor.InFront && HasEditor(), 15);
            // Allow another full three-second sample and its asynchronous role check.
            Thread.Sleep(5000);
            Check("Password control remained focused", () => editor.InFront && HasEditor());
            Click("PauseButton");
            Check("Paused after password check", () => Text("Status").Contains("Paused"));
        }
        Select("MemoryTab");
        SearchMemory("text field");
        Check("Password control excluded from field memory", () => Text("MemorySummary") == "No matching activity.");
        SearchMemory("");
        Select("ActivityTab");
        DeleteHistory();
    }

    private void ExerciseRecording()
    {
        OpenActivity();
        Check("Synthetic replay did not enter live history", Empty);
        Pattern<TogglePattern>(Control("Editors"), TogglePattern.Pattern).Toggle();
        Check("Editor consent enables Start", () =>
            Pattern<TogglePattern>(Control("Editors"), TogglePattern.Pattern).Current.ToggleState == ToggleState.On
            && Control("StartButton").Current.IsEnabled);
        ExercisePasswordExclusion();
        Directory.CreateDirectory(Path.Combine(Workspace, ".git"));
        var head = Path.Combine(Workspace, ".git", "HEAD");
        File.WriteAllText(head, new string('a', 40));
        Select("ProjectTab");
        Click("ChooseProject");
        Choose("GoalChoice", "Debugging");
        Select("ActivityTab");
        Check("Project goal visible before consent", () => Text("ProjectConsent").Contains("Debugging"));
        WindowProof.Save(handle, "consent");
        Click("StartButton");
        Check("Recording visible and categories locked", () =>
            Text("Status").Contains("Recording") && !Control("Editors").Current.IsEnabled);
        File.WriteAllText(Path.Combine(Workspace, "CalculatorTests.cs"), "synthetic-marker");
        File.WriteAllText(Path.Combine(Workspace, ".env"), "synthetic-marker");
        File.WriteAllText(head, new string('b', 40));
        Select("MemoryTab");
        step = "Show synthetic editor";
        using (var editor = new EditorWindow())
        {
            Check("Synthetic editor in foreground", () => editor.InFront);
            Check("Foreground text field observed", () => editor.InFront &&
                Text("MemorySummary").Contains("Editor · Text field focused"), 20);
            Check("Focus alone does not imply text changes", () => !Text("MemorySummary").Contains("Text changed"));
            editor.SimulateEdits();
            Check("Change notification observed without field value", () => editor.InFront &&
                Text("MemorySummary").Contains("Text changed"), 20);
            Click("PauseButton");
            Check("Paused after recording", () => Text("Status").Contains("Paused"));
        }
        WindowProof.Save(handle, "before-search");
        SearchMemory("editor");
        Check("Editor search finds context", () => Text("MemorySummary").Contains("Editor · Text field focused"));
        WindowProof.Save(handle, "editor");
        SearchMemory("editor test");
        Check("Focused text field and project evidence linked after pause", HasContext);
        WindowProof.Save(handle, "memory");
        SearchMemory("passed");
        Check("No invented outcome in memory", () => Text("MemorySummary") == "No matching activity.");
        SearchMemory("synthetic-marker");
        Check("Synthetic text absent from memory search", () => Text("MemorySummary") == "No matching activity.");
        Select("ActivityTab");
        Check("Dispatcher captured foreground editor", HasEditor);
        Select("ProjectTab");
        Search("atlas debugging test");
        Check("Project search finds test change", HasTest);
        Search("passed");
        Check("No invented test result", () => Text("ProjectSummary") == "No matching changes.");
        Search("Git");
        Check("Revision movement visible", () => Text("ProjectSummary").Contains("Git revision changed"));
        WindowProof.Save(handle, "revision");
        Search("");
        Check("Recap combines test and revision evidence", () =>
            Text("ProjectSummary").Contains("Changes within 30 min") &&
            Text("ProjectSummary").Contains("Git revision") && Text("ProjectSummary").Contains("tests"));
        WindowProof.Save(handle, "projects");
        Click("ClearProject");
        Check("Folder selection cleared", () => !Control("ClearProject").Current.IsEnabled && HasTest());
        Select("RecallTab");
        Choose("Filter", "Terminal starts");
        Check("Terminal filter excludes editor", Empty);
        Choose("Filter", "Editor starts");
        Check("Editor filter restores evidence", HasEditor);
        step = "Save recall proof";
        WindowProof.Save(handle, "recall");
    }

    private void DeleteHistory()
    {
        // A native confirmation dialog can block Invoke until the user answers.
        var erase = Control("EraseButton");
        step = "Request history deletion";
        var activation = Task.Run(() => Invoke(erase));
        AutomationElement? yes = null;
        Check("Native erase confirmation", () =>
        {
            var dialog = GetWindow(handle, EnabledPopup);
            if (dialog == IntPtr.Zero || dialog == handle) return false;
            var button = GetDlgItem(dialog, YesButton);
            if (button == IntPtr.Zero) return false;
            var prompt = AutomationElement.FromHandle(dialog);
            yes = AutomationElement.FromHandle(button);
            return prompt.Current.ProcessId == app.Id && prompt.Current.Name == "This cannot be undone"
                && yes.Current.ProcessId == app.Id && yes.Current.IsEnabled;
        });
        step = "Confirm deletion";
        Invoke(yes!);
        activation.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        Check("Erase cleared activity", Empty);
    }

    private void Quit()
    {
        Click("QuitButton");
        step = "Clean application exit";
        if (!app.WaitForExit(10000) || app.ExitCode != 0) throw new InvalidOperationException();
        Console.WriteLine("PASS Clean application exit");
        CleanupProcess();
    }

    private void CleanupProcess()
    {
        if (app == null) return;
        if (!app.HasExited)
        {
            app.Kill();
            if (!app.WaitForExit(5000)) throw new TimeoutException();
        }
        app.Dispose();
        app = null!;
    }

    private static T Pattern<T>(AutomationElement element, AutomationPattern pattern) =>
        (T)element.GetCurrentPattern(pattern);

    private static void Invoke(AutomationElement element) =>
        Pattern<InvokePattern>(element, InvokePattern.Pattern).Invoke();

    private AutomationElement? ById(string id) => root.FindFirst(TreeScope.Descendants,
        new PropertyCondition(AutomationElement.AutomationIdProperty, id));

    private AutomationElement Control(string id)
    {
        AutomationElement? result = null;
        Wait($"Find {id}", () => (result = ById(id)) != null);
        return result!;
    }

    private string Text(string id) => ById(id)?.Current.Name ?? "";

    private void Click(string id)
    {
        AutomationElement? item = null;
        Wait($"Enable {id}", () => (item = ById(id))?.Current.IsEnabled == true);
        step = $"Invoke {id}";
        Invoke(item!);
    }

    private void Select(string id)
    {
        var radio = Control(id);
        step = $"Select {id}";
        Pattern<SelectionItemPattern>(radio, SelectionItemPattern.Pattern).Select();
    }

    private void Choose(string id, string option)
    {
        var combo = Control(id);
        step = $"Expand {id}";
        var expand = Pattern<ExpandCollapsePattern>(combo, ExpandCollapsePattern.Pattern);
        expand.Expand();
        AutomationElement? item = null;
        Wait($"Find {option}", () =>
        {
            item = combo.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                new PropertyCondition(AutomationElement.NameProperty, option)));
            return item != null;
        });
        step = $"Choose {option}";
        Pattern<SelectionItemPattern>(item!, SelectionItemPattern.Pattern).Select();
        if (expand.Current.ExpandCollapseState == ExpandCollapseState.Expanded) expand.Collapse();
    }

    private void Check(string label, Func<bool> condition, int seconds = 10)
    {
        Wait(label, condition, seconds);
        Console.WriteLine($"PASS {label}");
    }

    private void Wait(string label, Func<bool> condition, int seconds = 10)
    {
        step = label;
        var watch = Stopwatch.StartNew();
        do
        {
            if (app.HasExited) throw new InvalidOperationException();
            try { if (condition()) return; }
            catch (ElementNotAvailableException) { }
            catch (COMException) { }
            Thread.Sleep(100);
        } while (watch.Elapsed < TimeSpan.FromSeconds(seconds));
        throw new TimeoutException();
    }
}
