using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Automation;

namespace DesktopTests;

internal sealed partial class Program
{
    private const string SampleText = "GitHub Actions\r\nWorkflow jobs\r\nRunner build artifacts";
    private const string Topic = "GitHub Actions";
    private const string NextStep = "Check keyboard navigation";

    private void SetText(string id, string value) =>
        Pattern<ValuePattern>(Control(id), ValuePattern.Pattern).SetValue(value);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam);

    private void ArmFixture()
    {
        Click("ArmWindow");
        Check("Window review armed", () => Text("VisualPreview").Contains("Ctrl + Alt + F8"));
    }

    private void TriggerFixture()
    {
        // The target HWND and its run-specific automation ID were verified at
        // launch. Never inject input into the desktop or register a global key.
        if (root.Current.ProcessId != app.Id || root.Current.AutomationId != $"DesktopTest_{run:D}" ||
            !PostMessage(handle, 0x312, 0x4457, 0x770003)) throw new InvalidOperationException();
    }

    private void ExerciseSaves(string profile)
    {
        Select("SaveTab");
        Check("Save begins paused without a visual selection", () =>
            Text("Status").Contains("Paused") && !Control("SaveTopic").Current.IsEnabled);
        SetText("CheckpointNote", "Reviewed the calendar layout");
        SetText("CheckpointNext", NextStep);
        WindowProof.Save(handle, "checkpoint");
        Click("SaveCheckpoint");
        Check("Explicit checkpoint saved", () => Text("SaveStatus").Contains("Checkpoint saved"));

        SetText("CheckpointNote", "password: synthetic-marker");
        SetText("CheckpointNext", NextStep);
        Click("SaveCheckpoint");
        Check("Sensitive checkpoint rejected", () => Text("SaveStatus").Contains("Remove sensitive"));

        ArmFixture();
        using (var password = new EditorWindow(password: true))
        {
            Check("Synthetic password window ready", () => password.InFront);
            TriggerFixture();
            Check("Password window cannot produce a visual topic", () =>
                Text("VisualPreview").Contains("No safe topic") &&
                !Control("SaveTopic").Current.IsEnabled, 20);
            Check("Password control remained in front", () => password.InFront);
        }

        Select("MemoryTab");
        SearchMemory("synthetic-marker");
        Check("Rejected note absent from history", () => Text("MemorySummary") == "No matching activity.");
        Select("SaveTab");
        ReadFixture(profile, sensitive: true);
        Check("Sensitive image cannot produce a visual topic", () =>
            Text("VisualPreview").Contains("No safe topic") &&
            !Control("SaveTopic").Current.IsEnabled, 20);

        Click("SummarizePng");
        Check("Sensitive PNG blocked before inference", () => Text("PngSummary").StartsWith("Skipped."), 20);
        Click("ClearPngSummary");
        ReadFixture(profile, sensitive: false);
        Check("File preview offers only a recognized topic", HasTopicPreview, 20);
        Select("MemoryTab");
        SearchMemory(Topic);
        Check("Unconfirmed topic absent from history", () => Text("MemorySummary") == "No matching activity.");
        Select("SaveTab");
        Check("Navigating away discards the preview", () => !Control("SaveTopic").Current.IsEnabled);
        ArmFixture();
        using (var editor = new EditorWindow(visualText: SampleText))
        {
            Check("Synthetic visual window ready", () => editor.InFront);
            TriggerFixture();
            Check("Single-window preview offers only a recognized topic", () => editor.InFront && HasTopicPreview(), 20);
        }
        WindowProof.Save(handle, "topic");
        Click("SaveTopic");
        Check("Only confirmed topic saved", () => Text("SaveStatus").Contains("Topic saved"));
    }

    private bool HasTopicPreview()
    {
        var preview = Text("VisualPreview");
        return preview.Contains(Topic) && !preview.Contains("artifacts", StringComparison.OrdinalIgnoreCase)
            && Control("SaveTopic").Current.IsEnabled;
    }

    // Generate the fixture inside the throwaway test profile. It never enters
    // the evidence directory or the production folder picker.
    private void ReadFixture(string profile, bool sensitive)
    {
        step = "Create synthetic visual fixture";
        if (File.GetAttributes(profile).HasFlag(FileAttributes.ReparsePoint)) throw new IOException();
        var file = Path.Combine(profile, "sample.png");
        File.Delete(file);
        using (var image = new Bitmap(720, 300, PixelFormat.Format24bppRgb))
        using (var font = new Font("Segoe UI", 36, GraphicsUnit.Pixel))
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            using (var canvas = Graphics.FromImage(image))
            {
                canvas.Clear(Color.White);
                canvas.DrawString(sensitive ? SampleText + "\r\nPassword" : SampleText, font, Brushes.Black, 36, 24);
            }
            image.Save(stream, ImageFormat.Png);
        }
        Click("ReadImage");
    }

    private void CheckSavedMemory()
    {
        SearchMemory("calendar");
        Check("Checkpoint survived restart", () => Text("MemorySummary").Contains("calendar") &&
            Text("MemorySummary").Contains(NextStep, StringComparison.OrdinalIgnoreCase));
        SearchMemory(Topic);
        Check("Visual topic survived restart", () => Text("MemorySummary").Contains(Topic));
        SearchMemory("topics");
        Check("Only the approved topic is listed", () => Text("MemorySummary").Contains(Topic) &&
            !Text("MemorySummary").Contains("Trip planning"));
        WindowProof.Save(handle, "vision-memory");
        SearchMemory("artifacts");
        Check("OCR source words absent from search", () => Text("MemorySummary") == "No matching activity.");
        SearchMemory("what should I do next");
        Check("Next step recalled after restart", () =>
            Text("MemorySummary").Contains(NextStep, StringComparison.OrdinalIgnoreCase));
        WindowProof.Save(handle, "resume");
    }
}
