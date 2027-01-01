using Velopack;
using Velopack.Sources;

namespace MsfsLandingCoach;

internal static class UpdateService
{
    private static readonly object Gate = new();
    private static string _status = "Version " + ReleaseConfig.AppVersion;
    private static bool _started;

    public static string Status
    {
        get { lock (Gate) return _status; }
    }

    public static void ApplyPendingOnLaunch()
    {
        try
        {
            var manager = CreateManager();
            if (manager == null) return;
            var pending = manager.UpdatePendingRestart;
            if (pending != null)
            {
                manager.ApplyUpdatesAndRestart(pending);
            }
        }
        catch (Exception ex)
        {
            SetStatus("Version " + ReleaseConfig.AppVersion + ". Update apply failed: " + ex.Message);
        }
    }

    public static void RefreshInstalledPanel()
    {
        try
        {
            var target = Path.Combine(PanelInstaller.CommunityFolder, "msfs-landing-coach-panel");
            if (!Directory.Exists(target)) return;
            PanelInstaller.Install();
            SetStatus(Status + " Panel files were copied. Restart the sim if the panel was installed.");
        }
        catch
        {
            // A missing Community folder must not block startup.
        }
    }

    public static void StartBackgroundCheck()
    {
        if (_started) return;
        _started = true;
        _ = Task.Run(CheckAndDownloadAsync);
    }

    private static async Task CheckAndDownloadAsync()
    {
        try
        {
            var manager = CreateManager();
            if (manager == null)
            {
                SetStatus("Version " + ReleaseConfig.AppVersion + ". Updates run from the installed copy.");
                return;
            }

            var update = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (update == null)
            {
                SetStatus("Version " + ReleaseConfig.AppVersion);
                return;
            }

            await manager.DownloadUpdatesAsync(update).ConfigureAwait(false);
            var next = update.TargetFullRelease?.Version?.ToString() ?? "a newer release";
            SetStatus("Update " + next + " downloaded. It will install the next time you open Landing Coach.");
        }
        catch (Exception ex) when (IsNotInstalled(ex))
        {
            SetStatus("Version " + ReleaseConfig.AppVersion + ". Updates run from the installed copy.");
        }
        catch (Exception ex)
        {
            SetStatus("Version " + ReleaseConfig.AppVersion + ". Update check failed. Flying is unaffected.");
            TryLog(ex);
        }
    }

    private static UpdateManager? CreateManager()
    {
        try
        {
            var source = new GithubSource(ReleaseConfig.GithubRepo, accessToken: null, prerelease: false);
            return new UpdateManager(source);
        }
        catch (Exception ex) when (IsNotInstalled(ex))
        {
            return null;
        }
    }

    private static bool IsNotInstalled(Exception ex)
    {
        return ex.GetType().Name.Contains("NotInstalled", StringComparison.OrdinalIgnoreCase)
            || (ex.InnerException != null && IsNotInstalled(ex.InnerException));
    }

    private static void SetStatus(string text)
    {
        lock (Gate) _status = text;
    }

    private static void TryLog(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppStorage.Root);
            File.AppendAllText(Path.Combine(AppStorage.Root, "update.log"), DateTime.UtcNow.ToString("o") + " " + ex + Environment.NewLine);
        }
        catch
        {
        }
    }
}
