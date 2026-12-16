using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

// When evidence is requested, ask the isolated application to draw its own
// client area. Never fall back to copying desktop pixels or another window.
internal static class WindowProof
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint options);

    internal static void Save(IntPtr hwnd, string label)
    {
        var window = AutomationElement.FromHandle(hwnd).Current;
        using var app = Process.GetProcessById(window.ProcessId);
        if (!window.AutomationId.StartsWith("DesktopTest_", StringComparison.Ordinal)
            || !string.Equals(app.ProcessName, "Dayweft", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Expected isolated Dayweft window");
        Console.WriteLine($"INFO {label}: working set {app.WorkingSet64 / 1048576} MiB, process CPU {app.TotalProcessorTime.TotalMilliseconds:F0} ms");
        var directory = Environment.GetEnvironmentVariable("DAYWEFT_PROOF_DIR");
        if (string.IsNullOrEmpty(directory)) return;
        if (!GetClientRect(hwnd, out var size) || size.Right < 1 || size.Bottom < 1)
            throw new InvalidOperationException("No Dayweft client area");
        Directory.CreateDirectory(directory);
        using var image = new Bitmap(size.Right, size.Bottom, PixelFormat.Format24bppRgb);
        for (int i = 0; i < 5; i++)
        {
            Thread.Sleep(200);
            using (var canvas = Graphics.FromImage(image))
            {
                var dc = canvas.GetHdc();
                try { if (!PrintWindow(hwnd, dc, 3)) continue; } // PW_CLIENTONLY | PW_RENDERFULLCONTENT
                finally { canvas.ReleaseHdc(dc); }
            }
            for (int x = 0; x < image.Width; x += 13)
                for (int y = 0; y < image.Height; y += 13)
                    if (image.GetPixel(x, y).GetBrightness() > .7 &&
                        image.GetPixel(x, image.Height / 2).GetBrightness() != image.GetPixel(x, y).GetBrightness())
                    {
                        image.Save(Path.Combine(directory, label + ".png"), ImageFormat.Png);
                        return;
                    }
        }
        Console.WriteLine($"WARN {label}: window rendering unavailable on this desktop");
    }
}
