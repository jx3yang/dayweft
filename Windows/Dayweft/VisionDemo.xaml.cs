using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dayweft;

public partial class VisionDemo : UserControl
{
    internal event Action? Closed;
    private static readonly string[][] Samples =
    [
        ["GitHub", "Workflow jobs", "Runner build artifacts"],
        ["GitHub", "Workflow jobs", "Runner build artifacts", "Password"],
        ["Round trip flights", "Departure   Seattle", "Arrival   Boston", "One layover"],
        ["Project update", "Weekly overview", "Open items"]
    ];

    private readonly SummaryPreview summary;

    public VisionDemo()
    {
        InitializeComponent();
        summary = new(SummarizeSample, ClearSampleSummary, SampleSummary);
        IsVisibleChanged += (_, _) => { if (!IsVisible) summary.Clear(); };
    }

    internal void Start() => Analyze(0);
    private void Back(object sender, RoutedEventArgs e) => Closed?.Invoke();
    private void Choose(object sender, RoutedEventArgs e) =>
        Analyze(int.Parse((string)((Button)sender).Tag, CultureInfo.InvariantCulture));

    // Render an actual bitmap. Only PNG bytes enter the same reader used by Save.
    internal static BitmapSource RenderSample(int index, string[]? matches = null)
    {
        var visual = new DrawingVisual();
        using (var canvas = visual.RenderOpen())
        {
            canvas.DrawRectangle(Brushes.White, null, new Rect(0, 0, 1040, 328));
            var lines = Samples[index];
            for (int i = 0; i < lines.Length; i++)
            {
                var typeface = new Typeface(i == 0 ? "Segoe UI Semibold" : "Segoe UI");
                var text = new FormattedText(lines[i], CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    typeface, i == 0 ? 52 : 42, Brushes.Black, 1.0);
                var origin = new Point(32, 12 + i * 77);
                // Annotate a second rendering of the fixture, never the OCR input.
                foreach (var term in matches ?? [])
                {
                    int start = lines[i].IndexOf(term, StringComparison.OrdinalIgnoreCase);
                    if (start >= 0)
                        canvas.DrawGeometry(Brushes.Khaki, null, text.BuildHighlightGeometry(origin, start, term.Length));
                }
                canvas.DrawText(text, origin);
            }
        }
        var bitmap = new RenderTargetBitmap(1040, 328, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private BitmapSource? input, highlighted;
    private string evidence = "", topic = "", limits = "";

    private static async Task<T> ReadSampleAsync<T>(BitmapSource image, Func<byte[], Task<T>> read)
    {
        using var bytes = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(bytes);
        var png = bytes.ToArray();
        try { return await read(png); }
        finally { CryptographicOperations.ZeroMemory(png); }
    }

    private async void Describe(object sender, RoutedEventArgs e)
    {
        // Always use the original synthetic pixels, even while viewing highlights.
        if (input is { } image)
            await summary.ShowAsync(token => ReadSampleAsync(image, png => VisionSummary.DescribeAsync(png, token)));
    }

    private void ShowStage(object sender, RoutedEventArgs e) => Display((Button)sender);

    private void Display(Button stage)
    {
        foreach (Button button in Stages.Children)
            button.Background = button == stage ? Brushes.PaleGreen : Brushes.White;
        SampleImage.Source = stage == InputStage ? input : highlighted;
        VisionEvidence.Text = stage == InputStage ? "SYNTHETIC PNG" : evidence;
        VisionResult.Text = stage == InputStage ? "Start with pixels" :
            stage == MatchStage ? "Match recognized text" : topic;
        VisionLimits.Text = stage == InputStage ? "The local reader receives only the image. It reads English text with Tesseract." :
            stage == MatchStage ? "Highlights show matching words from the topic rules. The full transcript stays out of Memory." : limits;
    }

    private async void Analyze(int index)
    {
        if (!Choices.IsEnabled) return;
        summary.Clear();
        SummarizeSample.IsEnabled = false;
        foreach (Button option in Choices.Children)
        {
            bool selected = option == Choices.Children[index];
            option.Background = selected ? new SolidColorBrush(Color.FromRgb(20, 99, 78)) : Brushes.White;
            option.Foreground = selected ? Brushes.White : Foreground;
        }
        Choices.IsEnabled = Stages.IsEnabled = false;
        VisionEvidence.Text = "LOCAL OCR";
        VisionResult.Text = "Reading the image…";
        VisionLimits.Text = "";
        try
        {
            var image = RenderSample(index);
            SampleImage.Source = input = image;
            string[] matches = [];
            var result = await ReadSampleAsync(image, png => VisualReader.ReadAsync(png, terms => matches = terms));
            highlighted = matches.Length == 0 ? image : RenderSample(index, matches);
            evidence = matches.Length == 0 ? "No matches to display" : "OCR  ·  " + string.Join("  ·  ", matches);
            topic = result == null ? "No safe topic recognized" : result.Topic;
            limits = (result?.Topic, index) switch
            {
                ("GitHub Actions", 0) => "GitHub and workflow identify the topic. We cannot tell whether the build passed.",
                ("Trip planning", 2) => "Departure, arrival and layover are travel cues. They cannot confirm a booking.",
                (null, 1) => "The same build log now includes a password label. The filter can miss secrets, so use only non-sensitive images.",
                (null, 3) => "Generic words give too little evidence to choose a topic.",
                _ => "Recognition can vary. Review suggestions before trusting them."
            };
            Display(TopicStage);
            SummarizeSample.IsEnabled = Stages.IsEnabled = true;
        }
        catch (Exception)
        {
            VisionResult.Text = "Image analysis unavailable";
            VisionLimits.Text = "Check that the app was extracted with its OCR files and retry.";
        }
        finally { Choices.IsEnabled = true; }
    }
}

// Never bind generated text to editable drafts or the saved topic preview.
internal sealed class SummaryPreview
{
    private readonly Button start, clear;
    private readonly TextBlock output;
    private CancellationTokenSource? request;

    internal SummaryPreview(Button start, Button clear, TextBlock output)
    {
        this.start = start;
        this.clear = clear;
        this.output = output;
        clear.Click += (_, _) => Clear();
    }

    internal void Clear()
    {
        var pending = request;
        request = null;
        pending?.Cancel();
        output.Text = "";
        output.Visibility = clear.Visibility = Visibility.Collapsed;
        start.IsEnabled = true;
    }

    internal async Task ShowAsync(Func<CancellationToken, Task<string>> describe)
    {
        if (request != null) return;
        using var operation = new CancellationTokenSource();
        request = operation;
        start.IsEnabled = false;
        clear.Content = "Cancel";
        output.Visibility = clear.Visibility = Visibility.Visible;
        Show("Summarizing locally…");
        string result;
        try { result = await describe(operation.Token); }
        catch (Exception) { result = "Summary unavailable."; }
        // Ignore a late completion after cancellation or navigation.
        if (request != operation) return;
        request = null;
        start.IsEnabled = true;
        clear.Content = "Clear";
        Show(result);
    }

    private void Show(string text)
    {
        output.Text = text;
        output.UpdateLayout();
        output.BringIntoView();
    }
}
