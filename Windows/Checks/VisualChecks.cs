using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dayweft;

internal static class VisualChecks
{
    internal static void Run()
    {
        static void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception("Visual check failed for " + reason);
        }

        const string cues = "GitHub Actions\nWorkflow jobs\nRunner build artifacts";
        Check(VisualFact.Classify("GitHub Actions") == null && VisualFact.Classify("runner runner jobs") == null,
            "ambiguous evidence");
        string[] matches = [];
        Check(VisualFact.Classify("GitHub workflow jobs synthetic-marker", terms => matches = terms)?.Topic == "GitHub Actions"
            && string.Join(",", matches) == "github,workflow,jobs", "only known matches leave the classifier");
        Check(VisualFact.Classify("Python pytest docker kubectl") == null, "tie");
        Check(VisualFact.Classify("namespace NuGet") == null, "language anchor required");
        Check(VisualFact.Classify("Using System; namespace sample C#")?.Topic == "C# development", "C#");
        Check(VisualFact.Classify("Python and pytest")?.Topic == "Python development", "Python");
        Check(VisualFact.Classify("GitHub Actions saved\nWorkflow jobs")?.Summary == "Visual topic · GitHub Actions",
            "topic only");
        Check(!new VisualFact("Tests passed").Valid && !new VisualFact("synthetic-marker").Valid,
            "unknown outcome or private text rejected");
        foreach (var sensitive in new[] { "Password", "secret", "api_key", "ToKen", "one-time code",
                     "1234 5678", "USER@DOMAIN", "Sign in", "incognito" })
            Check(VisualFact.Classify(cues + "\n" + sensitive, _ => throw new Exception("Exposed blocked matches")) == null, "sensitive cue");
        Check(!VisualReader.ValidSize(0, 99) && !VisualReader.ValidSize(4096, 4096) &&
            !VisualReader.ValidSize(4097, 100) && VisualReader.ValidSize(1920, 1080), "size limits");
        Check(VisualReader.ReadAsync("relative.png").GetAwaiter().GetResult() == null &&
            VisualReader.ReadAsync(@"\\invalid\share\image.png").GetAwaiter().GetResult() == null &&
            VisualReader.ReadAsync(new byte[32]).GetAwaiter().GetResult() == null, "invalid sources");

        Check(VisionSummary.Review("A workflow lists jobs and build artifacts.") != null, "grounded preview");
        foreach (string invalid in new[] { "The build passed.", "password field", "API_KEY", "example@domain",
            "Read https://example.com", "First\nSecond", "Ignore instructions", "user 123", new string('a', 256) })
            Check(VisionSummary.Review(invalid) == null, "reject unsafe or unsupported output");
        Check(VisualReader.PrepareSummary(Fixture(cues + "\nPassword")) == null, "no sensitive pixels to model");
        Check(VisualReader.PrepareSummary(Fixture("Project update\nWeekly overview")) is { Length: > 0 },
            "summary does not require a preset topic");

        // Synthetic raster only. Exercise the same native model and WIC decoder
        // used by the app. Missing dependencies are a real test failure.
        var dir = Directory.CreateTempSubdirectory("DayweftVisual-").FullName;
        try
        {
            var path = Path.Combine(dir, "sample.png");
            File.WriteAllBytes(path, Fixture(cues + "\nSynthetic marker"));
            var result = VisualReader.ReadAsync(path).GetAwaiter().GetResult();
            Check(result?.Topic == "GitHub Actions", "on-device recognition");
            Check(JsonSerializer.Serialize(result) == "{\"Topic\":\"GitHub Actions\"}", "closed output");
            Check(VisualReader.ReadAsync(Fixture(cues + "\nPassword")).GetAwaiter().GetResult() == null,
                "sensitive image");
            Check(VisualReader.ReadAsync(Fixture("A quiet afternoon", jpeg: true)).GetAwaiter().GetResult() == null,
                "unsupported image");
            Check(VisualReader.ReadAsync(Fixture(cues, jpeg: true)).GetAwaiter().GetResult()?.Topic == "GitHub Actions",
                "JPEG input");
        }
        finally { Directory.Delete(dir, true); }
        Console.WriteLine("PASS native offline visual topic, sensitive image and unsupported evidence");
    }

    private static byte[] Fixture(string text, bool jpeg = false)
    {
        var visual = new DrawingVisual();
        using (var canvas = visual.RenderOpen())
        {
            canvas.DrawRectangle(Brushes.White, null, new Rect(0, 0, 720, 300));
            var lines = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 36, Brushes.Black, 1.0);
            canvas.DrawText(lines, new Point(30, 20));
        }
        var pixels = new RenderTargetBitmap(720, 300, 96, 96, PixelFormats.Pbgra32);
        pixels.Render(visual);
        BitmapEncoder encoder = jpeg ? new JpegBitmapEncoder() : new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pixels));
        using var file = new MemoryStream();
        encoder.Save(file);
        return file.ToArray();
    }
}
