namespace MsfsLandingCoach.Core;

public static class FlightReady
{
    public static bool InFlightCamera(int cameraState) => SceneryLoad.CameraInFlight(cameraState);

    public static bool CanPlace(bool connected, bool simRunning, int cameraState, uint pauseFlags, string? aircraftTitle)
    {
        _ = pauseFlags;
        if (!connected || !simRunning) return false;
        if (SceneryLoad.CameraInMenu(cameraState)) return false;
        if (!InFlightCamera(cameraState)) return false;
        return !string.IsNullOrWhiteSpace(aircraftTitle);
    }

    public static bool CanResume(bool connected, bool loading, bool placed, bool paused, string? aircraftTitle, bool sceneryWait = false)
    {
        if (!connected) return false;
        if (string.IsNullOrWhiteSpace(aircraftTitle)) return false;
        if (loading) return false;
        return placed || paused || sceneryWait;
    }

    public static bool WaitingToUnpause(bool placed, bool scored, bool paused, bool loadingScenery, uint pauseFlags = 0, int cameraState = 2)
    {
        _ = pauseFlags;
        if (SceneryLoad.CameraInMenu(cameraState)) return false;
        return placed && !scored && paused && !loadingScenery;
    }

    public static bool ShowGameOverlay(bool scenery, bool waiting, uint pauseFlags, int cameraState = 2)
    {
        _ = pauseFlags;
        if (SceneryLoad.CameraInMenu(cameraState)) return false;
        return scenery || waiting;
    }
}
