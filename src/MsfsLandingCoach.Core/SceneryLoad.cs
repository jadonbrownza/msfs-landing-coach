namespace MsfsLandingCoach.Core;

public static class SceneryLoad
{
    public const uint FullPauseFlag = 1;
    public const uint ActivePauseFlag = 4;
    public const uint SimPauseFlag = 8;
    public static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan GroundStableFor = TimeSpan.FromSeconds(1.5);
    public static readonly TimeSpan GroundGiveUp = TimeSpan.FromSeconds(8);

    public static bool CameraInFlight(int cameraState) =>
        cameraState is 2 or 3 or 4 or 5 or 6 or 7 or 8 or 16 or 17 or 19 or 20 or 21 or 22 or 24 or 25 or 26;

    public static bool CameraInMenu(int cameraState) =>
        cameraState is 15 or 29 or 32 or 34 or 35;

    public static bool SimPaused(uint pauseFlags) => (pauseFlags & SimPauseFlag) != 0;

    public static bool ActivePaused(uint pauseFlags) => (pauseFlags & ActivePauseFlag) != 0;

    public static bool MenuPaused(uint pauseFlags) => (pauseFlags & (FullPauseFlag | SimPauseFlag)) != 0;

    public static bool ReadyToUnpause(uint pauseFlags) => ActivePaused(pauseFlags) && !MenuPaused(pauseFlags);

    public static bool StillLoading(bool simRunning, int cameraState, uint pauseFlags)
    {
        _ = pauseFlags;
        if (!simRunning) return true;
        return !CameraInFlight(cameraState);
    }

    public static bool Arrived(double latitude, double longitude, double targetLatitude, double targetLongitude) =>
        Geo.DistanceNm(latitude, longitude, targetLatitude, targetLongitude) <= 0.75;

    public static bool GroundStable(double? previousFt, double currentFt) =>
        previousFt == null || Math.Abs(previousFt.Value - currentFt) <= 8;

    public static TimeSpan MinimumWait(bool sawLoad) => TimeSpan.FromSeconds(sawLoad ? 2 : 3);

    public static bool Ready(
        bool arrived,
        bool simRunning,
        int cameraState,
        uint pauseFlags,
        bool groundStable,
        TimeSpan waited,
        bool sawLoad)
    {
        if (!arrived || StillLoading(simRunning, cameraState, pauseFlags)) return false;
        if (waited >= GroundGiveUp) return true;
        if (!groundStable) return false;
        return waited >= MinimumWait(sawLoad);
    }
}
