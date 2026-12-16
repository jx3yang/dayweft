using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Dayweft;

public partial class ProjectPanel : UserControl
{
    internal event Action? ChooseRequested;
    internal event Action? ClearRequested;
    private Observation[] changes = [];

    public ProjectPanel()
    {
        InitializeComponent();
        AliasChoice.ItemsSource = ProjectFact.Aliases;
        GoalChoice.ItemsSource = ProjectFact.Goals;
        AliasChoice.SelectedIndex = GoalChoice.SelectedIndex = 0;
    }

    internal string Alias => (string)AliasChoice.SelectedItem;
    internal string Goal => (string)GoalChoice.SelectedItem;

    private void Choose(object sender, RoutedEventArgs e) => ChooseRequested?.Invoke();
    private void Clear(object sender, RoutedEventArgs e) => ClearRequested?.Invoke();

    internal void Refresh(bool recording, string? alias, Observation[] rows)
    {
        AliasChoice.IsEnabled = GoalChoice.IsEnabled = ChooseProject.IsEnabled = !recording;
        ClearProject.IsEnabled = !recording && alias != null;
        ProjectAlias.Text = alias == null ? "No folder selected" : "Folder selected";
        ProjectHint.Text = recording
            ? "Pause to change the folder."
            : "Start recording in My activity.";
        changes = rows.Where(row => row.Category == Category.Project && row.Fact != null)
                      .OrderByDescending(row => row.At).ToArray();
        if (changes.Length == 0) ProjectSearch.Clear();
        Render();
    }

    private void Search(object sender, TextChangedEventArgs e)
    {
        if (IsInitialized) Render();
    }

    // Use a bounded window ending at the last match. Repeated saves across
    // batches may refer to the same file, so summarize areas without adding counts.
    internal static string Recap(Observation[] newestFirst)
    {
        var latest = newestFirst[0];
        var fact = latest.Fact!;
        var areas = newestFirst.TakeWhile(r => latest.At - r.At <= TimeSpan.FromMinutes(30))
            .Select(r => r.Fact!).Where(f => f.Alias == fact.Alias && f.Focus == fact.Focus)
            .Select(f => f.Kind switch
            {
                "revision" => "Git revision", "ui" => "UI", "docs" => "documentation",
                "test" => "tests", "config" => "configuration", _ => "source"
            }).Distinct().ToArray();
        string context = areas.Length > 1 ? $"\nChanges within 30 min · {string.Join(" + ", areas)}" : "";
        return $"Latest · {latest.Time}\n{latest.Label}{context}";
    }

    private void Render()
    {
        string[] terms = ProjectSearch.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var matches = changes.Where(row => terms.All(term =>
            row.Label.Contains(term, StringComparison.OrdinalIgnoreCase))).ToArray();
        ProjectSummary.Text = matches.Length > 0
            ? Recap(matches)
            : terms.Length == 0 ? "No recorded changes." : "No matching changes.";

        Evidence.ItemsSource = matches.Select((row, index) => new
        {
            Row = row,
            Day = row.At.LocalDateTime.ToString("dddd, MMMM d"),
            Heading = index == 0 || matches[index - 1].At.LocalDateTime.Date != row.At.LocalDateTime.Date
                ? Visibility.Visible : Visibility.Collapsed
        }).ToArray();
    }
}
