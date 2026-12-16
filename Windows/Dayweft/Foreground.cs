using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Dayweft;

internal static class Foreground
{
    [StructLayout(LayoutKind.Sequential)]
    private struct InputInfo { public uint Size, Tick; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref InputInfo info);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int pid);

    public static void AllowTestWindow(TestProfile profile)
    {
        if (profile.ActiveDriverId is int pid) AllowSetForegroundWindow(pid);
    }

    internal static Category Classify(string name, uint idleMilliseconds)
    {
        if (idleMilliseconds >= 300_000) return Category.End;
        return name.ToLowerInvariant() switch
        {
            "code" or "devenv" or "cursor" or "notepad++" or "rider64" => Category.Editor,
            "windowsterminal" or "wezterm-gui" or "alacritty" or "mintty" => Category.Terminal,
            _ => Category.End
        };
    }

    // Restrict Explorer to folder windows. The shell process also hosts the
    // desktop and taskbar. This reads the Win32 class constant, never a title.
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

    internal static string? ContextApp(string process, uint idle, bool folderWindow)
    {
        if (idle >= 300_000) return null;
        if (Classify(process, idle) == Category.Editor) return "Editor";
        return process.ToLowerInvariant() switch
        {
            "notepad" => "Editor",
            "winword" => "Word processor",
            "excel" => "Spreadsheet",
            "powerpnt" => "Presentation",
            "explorer" when folderWindow => "File explorer",
            "vlc" or "wmplayer" => "Media player",
            _ => null
        };
    }

    internal static (IntPtr Window, int Pid, string App)? ContextWindow(TestProfile? profile)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out int pid) == 0 || pid <= 0)
            return null;
        if (profile != null)
            return pid == profile.ActiveDriverId && GetForegroundWindow() == window
                ? (window, pid, "Editor") : null;

        var input = new InputInfo { Size = (uint)Marshal.SizeOf<InputInfo>() };
        if (!GetLastInputInfo(ref input)) return null;
        uint idle = unchecked((uint)Environment.TickCount - input.Tick);
        using var app = Process.GetProcessById(pid);
        var name = app.ProcessName;
        bool folder = false;
        if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase))
        {
            var windowClass = new StringBuilder(64);
            folder = GetClassName(window, windowClass, windowClass.Capacity) > 0 &&
                windowClass.ToString() == "CabinetWClass";
        }
        var kind = ContextApp(name, idle, folder);
        return kind != null && GetForegroundWindow() == window ? (window, pid, kind) : null;
    }

    public static Category Read(TestProfile? profile = null)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out int pid) == 0 || pid <= 0)
            return Category.End;
        // The desktop test exercises Win32 focus and the actual sampling timer.
        // Never query user input or resolve the names of other foreground apps.
        if (profile != null)
            return pid == profile.ActiveDriverId && GetForegroundWindow() == window
                ? Category.Editor : Category.End;

        var input = new InputInfo { Size = (uint)Marshal.SizeOf<InputInfo>() };
        if (!GetLastInputInfo(ref input)) return Category.End;
        uint idle = unchecked((uint)Environment.TickCount - input.Tick);
        try
        {
            using var app = Process.GetProcessById(pid);
            var category = Classify(app.ProcessName, idle);
            return GetForegroundWindow() == window ? category : Category.End;
        }
        catch (Exception e) when (e is ArgumentException or Win32Exception or InvalidOperationException)
        {
            return Category.End;
        }
    }
}
