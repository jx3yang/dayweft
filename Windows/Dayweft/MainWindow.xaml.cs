using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Dayweft;

public partial class MainWindow : Window
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var profile = TestProfile.Open(args);
        // Invalid test arguments must never open the normal user's history.
        if (args.Length != 0 && profile == null) return 2;
        var mutexName = profile == null ? @"Local\Dayweft.Tray.v1" : $@"Local\Dayweft.Test.{profile.Id:D}";
        using var mutex = new System.Threading.Mutex(true, mutexName, out bool first);
        if (!first)
        {
            if (profile != null) return 3;
            MessageBox.Show("Dayweft is already running. Open it from the notification area.", "Dayweft");
            return 0;
        }
        var app = new Application();
        using var storage = new ProtectedHistory(profile?.Directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dayweft"));
        return app.Run(new MainWindow(storage, profile: profile));
    }

    private readonly TestProfile? profile;
    private readonly Activity activity;
    private readonly DispatcherTimer sampling = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer cleanup = new() { Interval = TimeSpan.FromMinutes(5) };
    private readonly Forms.NotifyIcon tray = new();
    private readonly Forms.ToolStripMenuItem pauseItem = new("Pause recording");
    private Replay replay = new("resume");
    private bool ready;
    private string? folder;
    private ProjectWatcher? watcher;
    private RevisionObserver? revision;
    private ContextProbe? focusProbe;
    private PlaybackProbe? playback;
    private int generation;
    private bool reading;

    internal MainWindow(IHistory storage, bool desktop = true, TestProfile? profile = null)
    {
        this.profile = profile;
        activity = new Activity(storage);
        InitializeComponent();
        if (profile != null)
        {
            AutomationProperties.SetAutomationId(this, $"DesktopTest_{profile.Id:D}");
            TestBadge.Visibility = Visibility.Visible;
        }
        Vision.Closed += () =>
        {
            Vision.Visibility = Visibility.Collapsed;
            Demo.Visibility = Visibility.Visible;
        };
        Saves.Profile = profile;
        Saves.SaveRequested += entry => Guard(() =>
        {
            if (activity.Recording || SaveTab.IsChecked != true) return;
            activity.SaveManual(entry, entry.At);
            Error.Text = "";
            RenderHistory();
            Saves.Saved(entry.Category);
        });
        Projects.ChooseRequested += () => Guard(ChooseFolder);
        Projects.ClearRequested += () =>
        {
            if (activity.Recording) return;
            folder = null;
            UpdateStatus();
            RenderHistory();
        };
        ready = true;
        RenderDemo();
        if (!desktop) return;

        tray.ContextMenuStrip = new Forms.ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Open Dayweft", null, (_, _) => Restore());
        tray.ContextMenuStrip.Items.Add(pauseItem);
        tray.ContextMenuStrip.Items.Add("Quit", null, (_, _) => Close());
        pauseItem.Click += (_, _) => Stop();
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Restore(); };
        UpdateStatus();
        tray.Visible = true;
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) { Saves.Reset(); Hide(); } };

        sampling.Tick += SampleTick;
        cleanup.Tick += (_, _) => Guard(() =>
        {
            activity.Prune(DateTimeOffset.UtcNow);
            RenderHistory();
        });
        SystemEvents.SessionSwitch += SessionChange;
        SystemEvents.PowerModeChanged += PowerChange;
        Closed += (_, _) =>
        {
            SystemEvents.SessionSwitch -= SessionChange;
            SystemEvents.PowerModeChanged -= PowerChange;
            Stop();
            cleanup.Stop();
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
        };
    }

    private void ChooseFolder()
    {
        if (activity.Recording) return;
        string selected;
        if (profile != null) selected = Path.Combine(profile.Directory, "Workspace");
        else
        {
            var picker = new OpenFolderDialog { Title = "Choose one local project folder", AddToRecent = false };
            if (picker.ShowDialog(this) != true) return;
            selected = picker.FolderName;
        }
        if (!ProjectWatcher.SafeRoot(selected))
        {
            Error.Text = "Choose a local project subfolder without hidden folders or links.";
            return;
        }
        folder = selected;
        Error.Text = "";
        UpdateStatus();
        RenderHistory();
    }

    private async void SampleTick(object? sender, EventArgs e)
    {
        if (!activity.Recording || reading) return;
        var interval = generation;
        reading = true;
        try
        {
            var focusRead = focusProbe?.ReadAsync();
            var mediaRead = playback?.ReadAsync();
            var focus = focusRead == null ? null : await focusRead;
            var media = mediaRead == null ? null : await mediaRead;
            // A pause, lock or failure can occur during either OS call.
            if (generation != interval || !activity.Recording) return;
            Guard(() =>
            {
                var previous = activity.Rows;
                Sample(focus, media);
                if (previous != activity.Rows) RenderHistory();
            });
        }
        catch (Exception)
        {
            if (generation == interval) Stop();
        }
        finally { reading = false; }
    }

    private void Sample(ContextFact? focus, ContextFact? media)
    {
        var now = DateTimeOffset.UtcNow;
        var category = Editors.IsChecked == true || Terminals.IsChecked == true
            ? Dayweft.Foreground.Read(profile) : Category.End;
        activity.Sample(category, now);
        activity.CaptureContext(focus, media, now);
        if (watcher == null) return;
        var facts = watcher.Drain().Select(change => new ProjectFact(Projects.Alias,
            Projects.Goal, change.Kind, change.Language, change.Count)).ToList();
        if (revision?.Poll() == true)
            facts.Add(new(Projects.Alias, Projects.Goal, "revision", "", 1));
        activity.CaptureProject(facts.ToArray(), now);
    }

    private void ReleaseObservers()
    {
        generation++;
        focusProbe?.Dispose();
        playback?.Dispose();
        focusProbe = null;
        playback = null;
        watcher?.Dispose();
        watcher = null;
        revision = null;
    }

    private void SessionChange(object sender, SessionSwitchEventArgs e) => Dispatcher.InvokeAsync(Stop, DispatcherPriority.Send);
    private void PowerChange(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode is PowerModes.Suspend or PowerModes.Resume) Dispatcher.InvokeAsync(Stop, DispatcherPriority.Send);
    }

    private void Restore()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void Guard(Action work)
    {
        try { work(); }
        catch (Exception)
        {
            sampling.Stop();
            cleanup.Stop();
            ReleaseObservers();
            Saves.Reset();
            Memories.Refresh([]);
            Projects.Refresh(false, folder == null ? null : Projects.Alias, []);
            try { activity.Pause(DateTimeOffset.UtcNow); } catch { }
            Error.Text = "Paused. Check your project folder, account, clock and storage. Changes may not have been saved.";
            History.ItemsSource = null;
            Details.Text = Recap.Text = "";
            UpdateStatus();
        }
    }

    private void UpdateStatus()
    {
        bool running = activity.Recording;
        Saves.IsEnabled = !running;
        if (SaveTab.IsChecked == true && Error.Text is "" or "Pause recording to save a checkpoint or visual topic.")
            Error.Text = running ? "Pause recording to save a checkpoint or visual topic." : "";
        Status.Text = running ? "●  Recording" : "●  Paused";
        Status.Foreground = running ? Brushes.Firebrick : Brushes.DarkSlateGray;
        Title = running ? "Dayweft · Recording" : "Dayweft";
        tray.Icon = running ? Drawing.SystemIcons.Warning : Drawing.SystemIcons.Application;
        tray.Text = running ? "Dayweft · Recording" : "Dayweft · Paused";
        pauseItem.Enabled = running;
        PauseButton.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        Editors.IsEnabled = Terminals.IsEnabled = ContextConsent.IsEnabled = !running;
        MediaConsent.IsEnabled = !running && profile == null;
        ProjectConsent.Text = folder == null ? "Optional · Choose a folder in Projects to track changes."
            : $"Include {Projects.Alias} · Goal: {Projects.Goal} · Background file changes and Git revisions";
        StartButton.IsEnabled = !running && (ContextConsent.IsChecked == true || MediaConsent.IsChecked == true ||
            folder != null || Editors.IsChecked == true || Terminals.IsChecked == true);
        Deletion.IsEnabled = !running && activity.Rows.Length > 0;
    }

    private void Navigate(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        bool demo = DemoTab.IsChecked == true;
        Vision.Visibility = Visibility.Collapsed;
        Demo.Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
        bool projects = ProjectTab.IsChecked == true;
        Projects.Visibility = projects ? Visibility.Visible : Visibility.Collapsed;
        bool memory = MemoryTab.IsChecked == true;
        Memories.Visibility = memory ? Visibility.Visible : Visibility.Collapsed;
        bool save = SaveTab.IsChecked == true;
        if (!save) Saves.Reset();
        Saves.Visibility = save ? Visibility.Visible : Visibility.Collapsed;
        if (save && profile != null) Dayweft.Foreground.AllowTestWindow(profile);
        Live.Visibility = demo || projects || memory || save ? Visibility.Collapsed : Visibility.Visible;
        Consent.Visibility = Deletion.Visibility = ActivityTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        Filter.Visibility = RecallTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        if (!demo) Guard(() =>
        {
            activity.Load(DateTimeOffset.UtcNow);
            Error.Text = "";
            cleanup.Start();
            UpdateStatus();
            RenderHistory();
        });
    }

    private void SettingsChanged(object sender, RoutedEventArgs e) => UpdateStatus();

    private void Start(object sender, RoutedEventArgs e) => Guard(() =>
    {
        activity.Start(Editors.IsChecked == true, Terminals.IsChecked == true, DateTimeOffset.UtcNow,
            folder == null ? null : Projects.Alias, Projects.Goal,
            ContextConsent.IsChecked == true, MediaConsent.IsChecked == true && profile == null);
        if (ContextConsent.IsChecked == true) focusProbe = new ContextProbe(profile);
        if (MediaConsent.IsChecked == true && profile == null) playback = new PlaybackProbe();
        if (folder != null)
        {
            watcher = new ProjectWatcher(folder);
            revision = new RevisionObserver(folder);
        }
        Error.Text = "";
        cleanup.Start();
        UpdateStatus();
        if (profile != null) Dayweft.Foreground.AllowTestWindow(profile);
        sampling.Start();
        RenderHistory();
    });

    private void Stop()
    {
        Saves.Reset();
        sampling.Stop();
        ReleaseObservers();
        if (!activity.Recording) return;
        Guard(() =>
        {
            activity.Pause(DateTimeOffset.UtcNow);
            UpdateStatus();
            RenderHistory();
        });
    }

    private void Pause(object sender, RoutedEventArgs e) => Stop();
    private void Quit(object sender, RoutedEventArgs e) => Close();
    private void Forget(object sender, RoutedEventArgs e) => Delete(false);
    private void Erase(object sender, RoutedEventArgs e) => Delete(true);

    private void Remove(object sender, RoutedEventArgs e)
    {
        if (activity.Recording || History.SelectedItem is not Observation { Category: Category.Visual or Category.Checkpoint } row)
            return;
        if (MessageBox.Show(this, "Remove this saved item from memory?", "This cannot be undone",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Guard(() =>
        {
            activity.Remove(row.Id, DateTimeOffset.UtcNow);
            RenderHistory();
        });
    }

    private void Delete(bool all)
    {
        if (activity.Recording) return;
        if (MessageBox.Show(this, all ? "Erase all recorded activity, visual topics and checkpoints?" : "Forget the last 15 minutes?",
            "This cannot be undone", MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Guard(() =>
        {
            var now = DateTimeOffset.UtcNow;
            activity.Forget(all ? DateTimeOffset.MinValue : now.AddMinutes(-15), now);
            Error.Text = "";
            UpdateStatus();
            RenderHistory();
        });
    }

    private void ShowFilter(object sender, SelectionChangedEventArgs e)
    {
        if (ready) RenderHistory();
    }

    private void RenderHistory()
    {
        Projects.Refresh(activity.Recording, folder == null ? null : Projects.Alias, activity.Rows);
        Memories.Refresh(activity.Rows);
        bool recall = RecallTab.IsChecked == true;
        var starts = activity.Recall(recall ? Filter.SelectedIndex : 0, DateTimeOffset.UtcNow);
        History.ItemsSource = recall ? starts : activity.Rows.Reverse().ToArray();
        Details.Text = "Select an observation to inspect its ID and UTC timestamp.";
        Recap.Text = starts.Length == 0 ? "No matching starts recorded." :
            $"Latest · {starts[0].Label} at {starts[0].Time}    /    {starts.Length} recorded {(starts.Length == 1 ? "start" : "starts")}";
        Deletion.IsEnabled = !activity.Recording && activity.Rows.Length > 0;
    }

    private void Inspect(object sender, SelectionChangedEventArgs e)
    {
        RemoveButton.IsEnabled = History.SelectedItem is Observation { Category: Category.Visual or Category.Checkpoint };
        if (History.SelectedItem is Observation row) Details.Text = $"{row.At:u}  ·  {row.Id}";
    }

    private void ShowVision(object sender, RoutedEventArgs e)
    {
        Demo.Visibility = Visibility.Collapsed;
        Vision.Visibility = Visibility.Visible;
        Vision.Start();
    }

    private void ChangeDemo(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) return;
        replay = new Replay(Scenario.SelectedIndex == 0 ? "resume" : "switching");
        RenderDemo();
    }

    private void Reset(object sender, RoutedEventArgs e) { replay.Reset(); RenderDemo(); }
    private void SelectSample(object sender, SelectionChangedEventArgs e) => HideButton.IsEnabled = Samples.SelectedItem != null;
    private void HideSample(object sender, RoutedEventArgs e)
    {
        if (Samples.SelectedItem is Sample item) replay.Hide(item);
        RenderDemo();
    }

    private void RenderDemo()
    {
        Question.Text = replay.Question;
        Day.Text = replay.Day;
        Samples.ItemsSource = replay.Visible;
        HideButton.IsEnabled = false;
        var evidence = replay.Evidence;
        Project.Text = evidence.LastOrDefault()?.Project ?? "No project evidence remains";
        Facts.Children.Clear();
        foreach (var row in evidence)
        {
            var link = new Button
            {
                Content = $"{row.Time}    {row.Text}   ↘", ToolTip = "Show supporting event",
                Background = Brushes.Transparent, Foreground = Brushes.White, Padding = new Thickness(0, 4, 0, 4),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            AutomationProperties.SetAutomationId(link, $"Fact_{row.Id}");
            link.Click += (_, _) => { Samples.SelectedItem = row; Samples.ScrollIntoView(row); };
            Facts.Children.Add(link);
        }
    }
}
