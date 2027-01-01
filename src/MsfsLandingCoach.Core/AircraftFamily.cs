namespace MsfsLandingCoach.Core;

public static class AircraftFamily
{
    public static string FromTitle(string title) => AircraftProfiles.FamilyKey(title);
}
