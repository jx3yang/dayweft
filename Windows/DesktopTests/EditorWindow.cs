using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DesktopTests;

// Keep the driver's UI on its own STA. All UI Automation calls use the MTA.
internal sealed class EditorWindow : IDisposable
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private readonly Thread thread;
    private readonly Window window;
    private readonly IntPtr handle;

    internal EditorWindow()
    {
        var shown = new TaskCompletionSource<(Window, IntPtr)>(TaskCreationOptions.RunContinuationsAsynchronously);
        thread = new Thread(() =>
        {
            try
            {
                var editor = new Window
                {
                    Title = "Dayweft desktop check",
                    Content = "Synthetic editor · no typing required",
                    Width = 360, Height = 100,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };
                editor.Closed += (_, _) => Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                editor.Show();
                editor.Activate();
                shown.SetResult((editor, new WindowInteropHelper(editor).Handle));
                Dispatcher.Run();
            }
            catch (Exception error) { shown.TrySetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        (window, handle) = shown.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
    }

    internal bool InFront => GetForegroundWindow() == handle;

    public void Dispose()
    {
        window.Dispatcher.InvokeAsync(window.Close);
        if (!thread.Join(5000)) throw new TimeoutException("Closing synthetic editor");
    }
}
