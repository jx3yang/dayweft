using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Dayweft;

internal static class Foreground
{
    [StructLayout(LayoutKind.Sequential)]
    private struct InputInfo { public uint Size, Tick; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref InputInfo info);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);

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

    public static Category Read()
    {
        var input = new InputInfo { Size = (uint)Marshal.SizeOf<InputInfo>() };
        if (!GetLastInputInfo(ref input)) return Category.End;
        uint idle = unchecked((uint)Environment.TickCount - input.Tick);
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out int pid) == 0 || pid <= 0)
            return Category.End;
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
