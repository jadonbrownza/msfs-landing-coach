namespace MsfsLandingCoach.Core;

public static class SolarClock
{
    public static bool IsDay(double latitude, double longitude, DateTime utc)
    {
        return ElevationDegrees(latitude, longitude, utc) > -0.833;
    }

    public static DateTime UtcForForcedDaylight(double latitude, double longitude, DateTime utc, bool wantDay)
    {
        utc = utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime();
        var start = new DateTime(utc.Year, utc.Month, utc.Day, 0, 0, 0, DateTimeKind.Utc);
        var best = start;
        var bestElevation = wantDay ? double.NegativeInfinity : double.PositiveInfinity;
        for (var minutes = 0; minutes < 24 * 60; minutes += 10)
        {
            var candidate = start.AddMinutes(minutes);
            var elevation = ElevationDegrees(latitude, longitude, candidate);
            if (wantDay ? elevation > bestElevation : elevation < bestElevation)
            {
                bestElevation = elevation;
                best = candidate;
            }
        }
        return best;
    }

    public static double ElevationDegrees(double latitude, double longitude, DateTime utc)
    {
        utc = utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime();
        var day = utc.DayOfYear;
        var hour = utc.Hour + utc.Minute / 60.0 + utc.Second / 3600.0;
        var gamma = 2 * Math.PI / 365.0 * (day - 1 + (hour - 12) / 24.0);
        var equation = 229.18 * (0.000075 + 0.001868 * Math.Cos(gamma) - 0.032077 * Math.Sin(gamma)
            - 0.014615 * Math.Cos(2 * gamma) - 0.040849 * Math.Sin(2 * gamma));
        var declination = 0.006918 - 0.399912 * Math.Cos(gamma) + 0.070257 * Math.Sin(gamma)
            - 0.006758 * Math.Cos(2 * gamma) + 0.000907 * Math.Sin(2 * gamma)
            - 0.002697 * Math.Cos(3 * gamma) + 0.00148 * Math.Sin(3 * gamma);
        var minutes = utc.Hour * 60 + utc.Minute + utc.Second / 60.0;
        var trueSolar = minutes + equation + 4 * longitude;
        var hourAngle = trueSolar / 4.0 - 180.0;
        var lat = latitude * Math.PI / 180.0;
        var ha = hourAngle * Math.PI / 180.0;
        var cosZenith = Math.Sin(lat) * Math.Sin(declination) + Math.Cos(lat) * Math.Cos(declination) * Math.Cos(ha);
        cosZenith = Math.Clamp(cosZenith, -1, 1);
        return 90 - Math.Acos(cosZenith) * 180.0 / Math.PI;
    }
}
