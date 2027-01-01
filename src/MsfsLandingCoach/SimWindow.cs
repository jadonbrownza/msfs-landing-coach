using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MsfsLandingCoach;

internal static class SimWindow
{
    public static IntPtr Find()
    {
        foreach (var process in Process.GetProcessesByName("FlightSimulator2024"))
        {
            try
            {
                if (process.MainWindowHandle != IntPtr.Zero) return process.MainWindowHandle;
            }
            catch
            {
                // The sim can exit while the coach is looking for its window.
            }
        }
        return IntPtr.Zero;
    }

    public static bool TryGetBounds(out Rectangle bounds)
    {
        bounds = Rectangle.Empty;
        var hwnd = Find();
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect)) return false;
        bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        return bounds.Width > 200 && bounds.Height > 200;
    }

    public static bool IsForeground(params IntPtr[] alsoAllowed)
    {
        var sim = Find();
        var foreground = GetForegroundWindow();
        if (sim == IntPtr.Zero || foreground == IntPtr.Zero) return false;
        if (foreground == sim) return true;
        foreach (var hwnd in alsoAllowed)
        {
            if (hwnd != IntPtr.Zero && foreground == hwnd) return true;
        }
        GetWindowThreadProcessId(sim, out var simPid);
        GetWindowThreadProcessId(foreground, out var foregroundPid);
        return simPid != 0 && simPid == foregroundPid;
    }

    public static bool Focus() => FocusHandle(Find());

    public static bool FocusHandle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
        var foreground = GetForegroundWindow();
        var currentThread = GetCurrentThreadId();
        var foregroundThread = GetWindowThreadProcessId(foreground, out _);
        var targetThread = GetWindowThreadProcessId(hwnd, out _);
        if (foregroundThread != currentThread) AttachThreadInput(currentThread, foregroundThread, true);
        if (targetThread != currentThread) AttachThreadInput(currentThread, targetThread, true);
        BringWindowToTop(hwnd);
        var focused = SetForegroundWindow(hwnd);
        if (targetThread != currentThread) AttachThreadInput(currentThread, targetThread, false);
        if (foregroundThread != currentThread) AttachThreadInput(currentThread, foregroundThread, false);
        return focused;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
