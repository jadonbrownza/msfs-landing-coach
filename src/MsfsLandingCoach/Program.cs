using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MsfsLandingCoach;

internal static class Program
{
    private const string MutexName = @"Local\MsfsLandingCoach";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, MutexName, out var created);
        if (!created)
        {
            ActivateExisting();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    private static void ActivateExisting()
    {
        var current = Environment.ProcessId;
        foreach (var process in Process.GetProcessesByName("MsfsLandingCoach"))
        {
            if (process.Id == current) continue;
            var hwnd = process.MainWindowHandle;
            if (hwnd == IntPtr.Zero) continue;
            if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
            SetForegroundWindow(hwnd);
            return;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
