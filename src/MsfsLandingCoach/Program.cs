using System.Diagnostics;
using System.Runtime.InteropServices;
using Velopack;

namespace MsfsLandingCoach;

internal static class Program
{
    private const string MutexName = @"Local\MsfsLandingCoach";

    [STAThread]
    private static void Main()
    {
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();

        using var mutex = new Mutex(true, MutexName, out var created);
        if (!created)
        {
            ActivateExisting();
            return;
        }

        UpdateService.ApplyPendingOnLaunch();
        UpdateService.RefreshInstalledPanel();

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
