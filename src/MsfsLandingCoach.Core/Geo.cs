namespace MsfsLandingCoach.Core;

public static class Geo
{
    public const double FeetPerMeter = 3.280839895;
    public const double MetersPerNauticalMile = 1852.0;
    public const double FeetPerNauticalMile = 6076.11549;

    public static double NormalizeHeading(double degrees)
    {
        var value = degrees % 360.0;
        return value < 0 ? value + 360.0 : value;
    }

    public static double HeadingDelta(double fromDeg, double toDeg)
    {
        var delta = NormalizeHeading(toDeg) - NormalizeHeading(fromDeg);
        if (delta > 180) delta -= 360;
        if (delta < -180) delta += 360;
        return delta;
    }

    public static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthNm = 3440.065;
        var p1 = lat1 * Math.PI / 180.0;
        var p2 = lat2 * Math.PI / 180.0;
        var dp = (lat2 - lat1) * Math.PI / 180.0;
        var dl = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dp / 2) * Math.Sin(dp / 2)
            + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
        return 2 * earthNm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    public static (double Lat, double Lon) Destination(double lat, double lon, double headingTrueDeg, double distanceNm)
    {
        var angular = distanceNm / 3440.065;
        var bearing = headingTrueDeg * Math.PI / 180.0;
        var p1 = lat * Math.PI / 180.0;
        var l1 = lon * Math.PI / 180.0;
        var p2 = Math.Asin(Math.Sin(p1) * Math.Cos(angular) + Math.Cos(p1) * Math.Sin(angular) * Math.Cos(bearing));
        var l2 = l1 + Math.Atan2(
            Math.Sin(bearing) * Math.Sin(angular) * Math.Cos(p1),
            Math.Cos(angular) - Math.Sin(p1) * Math.Sin(p2));
        return (p2 * 180.0 / Math.PI, ((l2 * 180.0 / Math.PI) + 540.0) % 360.0 - 180.0);
    }

    public static double GlidepathHeightFt(double distanceNm, double glideDegrees = 3.0)
    {
        return distanceNm * FeetPerNauticalMile * Math.Tan(glideDegrees * Math.PI / 180.0);
    }

    public static double SeaLevelAltitudeFt(double runwayElevationFt, double heightAboveRunwayFt)
    {
        return runwayElevationFt + heightAboveRunwayFt;
    }

    public static (double HeadwindKt, double CrosswindKt) WindComponents(
        double runwayHeadingTrueDeg,
        double windFromTrueDeg,
        double windKt)
    {
        var relative = HeadingDelta(runwayHeadingTrueDeg, windFromTrueDeg) * Math.PI / 180.0;
        var headwind = windKt * Math.Cos(relative);
        var crosswind = windKt * Math.Sin(relative);
        return (headwind, crosswind);
    }

    public static string BankText(double bankDeg)
    {
        var amount = Math.Abs(bankDeg);
        if (amount < 0.05) return "level";
        // MSFS: positive bank is left wing down, negative bank is right wing down.
        return bankDeg < 0 ? $"{amount:0.0}° right wing down" : $"{amount:0.0}° left wing down";
    }
}
