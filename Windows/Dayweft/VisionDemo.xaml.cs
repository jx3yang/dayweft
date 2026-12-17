using System;
using System.Globalization;
using System.IO;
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
        ["GitHub Actions", "Workflow jobs", "Runner build artifacts"],
        ["GitHub Actions", "Workflow jobs", "Runner build artifacts", "Password"],
        ["Round trip flights", "Departure   Seattle", "Arrival   Boston", "One layover"],
        ["Project update", "Weekly overview", "Open items"]
    ];

    public VisionDemo() => InitializeComponent();
    internal void Start() => Analyze(0);
    private void Back(object sender, RoutedEventArgs e) => Closed?.Invoke();
    private void Choose(object sender, RoutedEventArgs e) =>
        Analyze(int.Parse((string)((Button)sender).Tag, CultureInfo.InvariantCulture));

    // Render an actual bitmap. Only PNG bytes enter the same reader used by Save.
    internal static BitmapSource RenderSample(int index)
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
                canvas.DrawText(text, new Point(32, 12 + i * 77));
            }
        }
        var bitmap = new RenderTargetBitmap(1040, 328, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private async void Analyze(int index)
    {
        if (!Choices.IsEnabled) return;
        foreach (Button option in Choices.Children)
        {
            bool selected = option == Choices.Children[index];
            option.Background = selected ? new SolidColorBrush(Color.FromRgb(20, 99, 78)) : Brushes.White;
            option.Foreground = selected ? Brushes.White : Foreground;
        }
        Choices.IsEnabled = false;
        VisionResult.Text = "Reading the image…";
        VisionLimits.Text = "";
        try
        {
            var image = RenderSample(index);
            SampleImage.Source = image;
            using var bytes = new MemoryStream();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(bytes);
            var result = await VisualReader.ReadAsync(bytes.ToArray());
            VisionResult.Text = result == null ? "No safe topic recognized" : result.Topic;
            VisionLimits.Text = (result?.Topic, index) switch
            {
                ("GitHub Actions", 0) => "Workflow and runner terms support this topic. The image says nothing about whether the build passed.",
                ("Trip planning", 2) => "Departure, arrival and layover are travel cues. They cannot confirm a booking.",
                (null, 1) => "The same build log now includes a password label. The filter can miss secrets, so use only non-sensitive images.",
                (null, 3) => "Generic words give too little evidence to choose a topic.",
                _ => "Recognition can vary. Review suggestions before trusting them."
            };
        }
        catch (Exception)
        {
            VisionResult.Text = "Image analysis unavailable";
            VisionLimits.Text = "Check that the app was extracted with its OCR files and retry.";
        }
        finally { Choices.IsEnabled = true; }
    }
}
