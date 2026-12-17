using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
    private readonly Control focusedControl;

    internal EditorWindow(bool password = false, string? visualText = null)
    {
        var shown = new TaskCompletionSource<(Window, IntPtr, Control)>(TaskCreationOptions.RunContinuationsAsynchronously);
        thread = new Thread(() =>
        {
            try
            {
                Control input = password
                    ? new PasswordBox { Password = "synthetic-marker" }
                    : new TextBox { Text = "synthetic-marker" };
                if (visualText != null)
                {
                    input = new TextBox
                    {
                        Text = visualText,
                        FontSize = 36,
                        FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                        Background = System.Windows.Media.Brushes.White,
                        Foreground = System.Windows.Media.Brushes.Black,
                        Padding = new Thickness(24),
                        AcceptsReturn = true
                    };
                }
                var editor = new Window
                {
                    Title = "Dayweft desktop check",
                    Content = input,
                    Width = visualText == null ? 360 : 650, Height = visualText == null ? 100 : 290,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };
                editor.Closed += (_, _) => Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                editor.Show();
                editor.Activate();
                editor.Dispatcher.InvokeAsync(() =>
                {
                    Keyboard.Focus(input);
                    shown.SetResult((editor, new WindowInteropHelper(editor).Handle, input));
                }, DispatcherPriority.Loaded);
                Dispatcher.Run();
            }
            catch (Exception error) { shown.TrySetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        (window, handle, focusedControl) = shown.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
    }

    internal bool InFront => GetForegroundWindow() == handle && focusedControl.Dispatcher.Invoke(() => focusedControl.IsKeyboardFocused);

    internal void SimulateEdits() => focusedControl.Dispatcher.Invoke(() =>
    {
        var input = (TextBox)focusedControl;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        timer.Tick += (_, _) => input.AppendText("x");
        window.Closed += (_, _) => timer.Stop();
        timer.Start();
    });

    public void Dispose()
    {
        window.Dispatcher.InvokeAsync(window.Close);
        if (!thread.Join(5000)) throw new TimeoutException("Closing synthetic editor");
    }
}
