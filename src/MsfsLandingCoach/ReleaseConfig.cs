namespace MsfsLandingCoach;

internal static class ReleaseConfig
{
    public const string AppVersion = "1.0.0";
    public const string ScorerVersion = "1.0.0";
    public const string PackId = "BrownKapitaal.MsfsLandingCoach";
    public const string GithubRepo = "https://github.com/jadonbrownza/msfs-landing-coach";

    // Production workers.dev URL is baked in after Jadon deploys the Worker.
    // Until that host exists, Release builds still compile and boards show unavailable.
    public const string ProductionApiBaseUrl = "https://msfs-landing-coach-api.workers.dev";
    public const string ProductionTurnstileSiteKey = "";

    public static string ApiBaseUrl
    {
        get
        {
            var overrideUrl = Environment.GetEnvironmentVariable("MSFS_LANDING_COACH_API");
            if (!string.IsNullOrWhiteSpace(overrideUrl)) return overrideUrl.TrimEnd('/');
#if DEBUG
            return "http://127.0.0.1:8787";
#else
            return ProductionApiBaseUrl;
#endif
        }
    }

    public static string TurnstileSiteKey
    {
        get
        {
            var overrideKey = Environment.GetEnvironmentVariable("MSFS_LANDING_COACH_TURNSTILE_SITE_KEY");
            if (!string.IsNullOrWhiteSpace(overrideKey)) return overrideKey.Trim();
            return ProductionTurnstileSiteKey;
        }
    }

    public static string PublicBoardUrl => ApiBaseUrl.TrimEnd('/') + "/boards";
}
