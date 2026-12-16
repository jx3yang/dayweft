using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Dayweft;

public partial class MemoryPanel : UserControl
{
    private Observation[] rows = [];

    public MemoryPanel() => InitializeComponent();

    internal void Refresh(Observation[] observations)
    {
        rows = observations;
        if (rows.Length == 0) MemorySearch.Clear();
        Render(keepSelection: true);
    }

    private void Clear(object sender, RoutedEventArgs e) => MemorySearch.Clear();

    private void Search(object sender, TextChangedEventArgs e)
    {
        if (IsInitialized) Render(keepSelection: false);
    }

    private void Render(bool keepSelection)
    {
        // Follow new results unless the user is inspecting an older window.
        var selected = keepSelection && WindowsList.SelectedIndex > 0
            ? (WindowsList.SelectedItem as MemoryWindow)?.Evidence[0].Id : null;
        var matches = Memory.Find(rows, MemorySearch.Text, DateTimeOffset.UtcNow);
        MatchCount.Text = $"{matches.Length} {(matches.Length == 1 ? "match" : "matches")}";
        WindowsList.IsEnabled = matches.Length > 0;
        WindowsList.ItemsSource = matches;
        if (matches.Length == 0)
        {
            Evidence.ItemsSource = null;
            MemorySummary.Text = rows.Length == 0 ? "No recorded activity." : "No matching activity.";
            return;
        }
        WindowsList.SelectedItem = selected == null ? matches[0] :
            matches.FirstOrDefault(m => m.Evidence.Any(row => row.Id == selected)) ?? matches[0];
    }

    private void SelectWindow(object sender, SelectionChangedEventArgs e)
    {
        if (WindowsList.SelectedItem is not MemoryWindow match) return;
        MemorySummary.Text = match.Summary;
        Evidence.ItemsSource = match.Evidence;
    }
}
