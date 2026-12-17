using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Dayweft;

// Single explicit request only. Never read the desktop, a region behind the
// window, a title, a clipboard or an accessibility value.
internal static class WindowTopic
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

    internal static bool Approved(ContextFact? fact) =>
        fact is { App: "Editor" or "Word processor", Role: "Document" or "Text field" };

    internal static Task<VisualFact?> ReadAsync(TestProfile? profile, CancellationToken token)
    {
        var target = GetForegroundWindow();
        return Task.Run(async () =>
        {
            byte[]? png = Capture(target, profile, token);
            if (png == null) return null;
            try { return token.IsCancellationRequested ? null : await VisualReader.ReadAsync(png); }
            finally { CryptographicOperations.ZeroMemory(png); }
        }, token);
    }

    private static byte[]? Capture(IntPtr target, TestProfile? profile, CancellationToken token)
    {
        var first = Foreground.ContextWindow(profile);
        if (first == null || first.Value.Window != target || first.Value.App is not ("Editor" or "Word processor"))
            return null;
        bool Stable() => !token.IsCancellationRequested && Foreground.ContextWindow(profile) == first &&
            GetWindow(target, 4) == IntPtr.Zero && IsWindowVisible(target) && !IsIconic(target);
        if (!Stable() || !GetClientRect(target, out var size) ||
            size.Right is < 64 or > 4096 || size.Bottom is < 64 or > 4096 ||
            size.Right * size.Bottom > 12_000_000) return null;

        var request = new CacheRequest { TreeScope = TreeScope.Element };
        request.Add(AutomationElement.ProcessIdProperty);
        request.Add(AutomationElement.IsPasswordProperty);
        request.Add(AutomationElement.ControlTypeProperty);
        using var scope = request.Activate();
        AutomationElement? EligibleFocus()
        {
            var element = AutomationElement.FocusedElement;
            if (element == null) return null;
            var fact = ContextProbe.Classify(first.Value.App, first.Value.Pid,
                element.GetCachedPropertyValue(AutomationElement.ProcessIdProperty, true),
                element.GetCachedPropertyValue(AutomationElement.IsPasswordProperty, true),
                element.GetCachedPropertyValue(AutomationElement.ControlTypeProperty, true));
            return Approved(fact) ? element : null;
        }

        var focused = EligibleFocus();
        if (focused == null || !Stable()) return null;
        using var bitmap = new Bitmap(size.Right, size.Bottom, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(bitmap);
        try
        {
            if (!Stable()) return null;
            var dc = graphics.GetHdc();
            try { if (!PrintWindow(target, dc, 3)) return null; } // client only, full content
            finally { graphics.ReleaseHdc(dc); }
            if (!Stable() || EligibleFocus() is not { } after || !Automation.Compare(focused, after) ||
                !Stable()) return null;

            using var output = new MemoryStream();
            try
            {
                bitmap.Save(output, ImageFormat.Png);
                return token.IsCancellationRequested ? null : output.ToArray();
            }
            finally { CryptographicOperations.ZeroMemory(output.GetBuffer()); }
        }
        finally { graphics.Clear(Color.Black); }
    }
}
