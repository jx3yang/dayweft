using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Dayweft;

public partial class SavePanel : UserControl
{
    private const int Shortcut = 0x4457;
    private const int HotkeyMessage = 0x312;
    private const int Modifiers = 0x4003; // No repeat, Ctrl + Alt
    private const int F8 = 0x77;
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr handle, int id, int modifiers, int key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr handle, int id);

    internal event Action<Observation>? SaveRequested;
    internal TestProfile? Profile { get; set; }
    private readonly DispatcherTimer expiry = new() { Interval = TimeSpan.FromSeconds(30) };
    private HwndSource? source;
    private CancellationTokenSource? request;
    private VisualFact? preview;
    private readonly SummaryPreview summary;
    private static readonly SemaphoreSlim Slot = new(1, 1);

    public SavePanel()
    {
        InitializeComponent();
        summary = new(SummarizePng, ClearPngSummary, PngSummary);
        expiry.Tick += (_, _) => ResetVisual();
        Unloaded += (_, _) => Reset();
        ResetVisual();
    }

    internal void Reset()
    {
        ResetVisual();
        CheckpointNote.Clear();
        CheckpointNext.Clear();
        SaveStatus.Text = "";
    }

    private void Disarm()
    {
        expiry.Stop();
        if (source == null) return;
        if (Profile == null) UnregisterHotKey(source.Handle, Shortcut);
        source.RemoveHook(Trigger);
        source = null;
    }

    private void ResetVisual()
    {
        Disarm();
        summary.Clear();
        request?.Cancel();
        request = null;
        preview = null;
        VisualPreview.Text = "Nothing selected";
        Discard.IsEnabled = SaveTopic.IsEnabled = false;
        ArmWindow.IsEnabled = ReadImage.IsEnabled = true;
    }

    private void Clear(object sender, RoutedEventArgs e) => ResetVisual();

    private void SaveNote(object sender, RoutedEventArgs e)
    {
        var note = new CheckpointFact(CheckpointNote.Text.Trim(), CheckpointNext.Text.Trim());
        if (!note.Valid)
        {
            SaveStatus.Text = note.Note.Length == 0 ? "Add a short note first." : "Remove sensitive text or shorten the note.";
            return;
        }
        SaveRequested?.Invoke(new(Guid.NewGuid(), DateTimeOffset.UtcNow, Category.Checkpoint, Checkpoint: note));
    }

    private void Approve(object sender, RoutedEventArgs e)
    {
        if (preview is { Valid: true } topic)
            SaveRequested?.Invoke(new(Guid.NewGuid(), DateTimeOffset.UtcNow, Category.Visual, Visual: topic));
    }

    internal void Saved(Category category)
    {
        if (category == Category.Visual) ResetVisual();
        else
        {
            CheckpointNote.Clear();
            CheckpointNext.Clear();
        }
        SaveStatus.Text = category == Category.Visual ? "Topic saved. See Memory." : "Checkpoint saved. See Memory.";
    }

    private async void Choose(object sender, RoutedEventArgs e)
    {
        ResetVisual();
        bool summarize = sender == SummarizePng;
        string path;
        if (Profile != null) path = Path.Combine(Profile.Directory, "sample.png");
        else
        {
            var picker = new OpenFileDialog
            {
                Title = summarize ? "Choose one non-sensitive PNG for local Qwen analysis" :
                    "Choose a non-sensitive image for local recognition",
                Filter = summarize ? "PNG|*.png" : "PNG or JPEG|*.png;*.jpg;*.jpeg",
                AddToRecent = false
            };
            // A lock or reset can happen while the modal picker is open.
            using var selection = new CancellationTokenSource();
            request = selection;
            try
            {
                if (picker.ShowDialog(Window.GetWindow(this)) != true || selection.IsCancellationRequested ||
                    !IsVisible || !IsEnabled) return;
                path = picker.FileName;
            }
            finally { if (request == selection) request = null; }
        }
        if (summarize) await summary.ShowAsync(token => VisionSummary.DescribeAsync(path, token));
        else Analyze(path);
    }

    private void Arm(object sender, RoutedEventArgs e)
    {
        ResetVisual();
        // In the isolated profile the driver posts this notification directly
        // to its own test instance after bringing the helper to the foreground.
        if (Profile != null) Dayweft.Foreground.AllowTestWindow(Profile);
        var host = (HwndSource)PresentationSource.FromVisual(this);
        if (host == null || Profile == null && !RegisterHotKey(host.Handle, Shortcut, Modifiers, F8))
        {
            VisualPreview.Text = "Shortcut unavailable. Choose a local image.";
            return;
        }
        source = host;
        source.AddHook(Trigger);
        expiry.Start();
        ArmWindow.IsEnabled = ReadImage.IsEnabled = false;
        Discard.IsEnabled = true;
        VisualPreview.Text = "Within 30 seconds, focus a safe document and press Ctrl + Alt + F8 once.";
    }

    private IntPtr Trigger(IntPtr window, int msg, IntPtr id, IntPtr data, ref bool handled)
    {
        if (msg == HotkeyMessage && id.ToInt32() == Shortcut && source != null)
        {
            handled = true;
            Disarm();
            if (IsEnabled && IsVisible) Analyze(null);
        }
        return IntPtr.Zero;
    }

    private async void Analyze(string? file)
    {
        using var operation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        request = operation;
        SaveStatus.Text = "";
        VisualPreview.Text = "Checking locally…";
        Discard.IsEnabled = true;
        ArmWindow.IsEnabled = ReadImage.IsEnabled = false;
        VisualFact? result = null;
        try
        {
            if (Slot.Wait(0))
                result = await ReadOnce(file, operation.Token).WaitAsync(operation.Token);
        }
        catch (NotSupportedException) { if (request == operation) VisualPreview.Text = "OCR unavailable"; }
        catch (Exception) { /* Never expose a path, pixels or provider diagnostics. */ }
        if (request != operation) return;
        request = null;
        if (Profile != null) Dayweft.Foreground.AllowTestWindow(Profile);
        if (operation.IsCancellationRequested) result = null;
        preview = result;
        ReadImage.IsEnabled = ArmWindow.IsEnabled = true;
        Discard.IsEnabled = SaveTopic.IsEnabled = result != null;
        if (VisualPreview.Text != "OCR unavailable")
            VisualPreview.Text = result == null ? "No safe topic recognized." : $"Suggested topic · {result.Topic}";
    }

    private async Task<VisualFact?> ReadOnce(string? file, CancellationToken token)
    {
        // An unresponsive window must never create an unbounded worker queue.
        try
        {
            return file == null ? await WindowTopic.ReadAsync(Profile, token) : await VisualReader.ReadAsync(file);
        }
        finally { Slot.Release(); }
    }
}
