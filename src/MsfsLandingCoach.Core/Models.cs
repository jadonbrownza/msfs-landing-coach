namespace MsfsLandingCoach.Core;

public sealed class RunwayEnd
{
    public string Ident { get; set; } = "";
    public double HeadingTrueDeg { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double LengthFt { get; set; }
    public double WidthFt { get; set; }
    public double ElevationFt { get; set; }
    public double SlopeDeg { get; set; }
    public bool Closed { get; set; }
    public bool LandingAllowed { get; set; } = true;
    public bool HasIls { get; set; }
}

public sealed class AirportLayout
{
    public string Ident { get; set; } = "";
    public string Name { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double ElevationFt { get; set; }
    public double MagneticVariationDeg { get; set; }
    public List<RunwayEnd> Runways { get; set; } = new();
}

public sealed class WeatherSnapshot
{
    public double WindDirectionTrueDeg { get; set; }
    public double WindKt { get; set; }
    public double GustKt { get; set; }
    public double VisibilityM { get; set; }
    public double TemperatureC { get; set; }
    public double QnhMb { get; set; }
    public string Precipitation { get; set; } = "none";
    public double CloudBaseFt { get; set; }
}

public sealed class AircraftProfile
{
    public string Title { get; set; } = "";
    public double ApproachSpeedKt { get; set; } = 65;
    public double StallSpeedKt { get; set; } = 48;
    public double MinRunwayFt { get; set; } = 2500;
    public double TargetPitchDeg { get; set; } = 5;
    public double MaxTouchdownBankDeg { get; set; } = 5;
    public double MaxFlapsDeg { get; set; }
    public double LandingFlapsDeg { get; set; }
    public string LandingFlapsNote { get; set; } = "";

    public string LandingFlapsTarget =>
        LandingFlapsDeg > 0 ? $"flaps {LandingFlapsDeg:0}° full" : "landing flaps extended";

    public string FormatFlaps(double flapsPercent)
    {
        if (MaxFlapsDeg <= 0) return $"flaps {flapsPercent:0}%";
        var degrees = flapsPercent / 100.0 * MaxFlapsDeg;
        return $"flaps {degrees:0}°";
    }
}

public sealed class FlightSample
{
    public double TimeSeconds { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double AltitudeMslFt { get; set; }
    public double AltitudeAglFt { get; set; }
    public double IndicatedAirspeedKt { get; set; }
    public double GroundSpeedKt { get; set; }
    public double VerticalSpeedFpm { get; set; }
    public double PitchDeg { get; set; }
    public double BankDeg { get; set; }
    public double HeadingTrueDeg { get; set; }
    public double SideslipDeg { get; set; }
    public double GForce { get; set; }
    public double FlapsPercent { get; set; }
    public bool GearDown { get; set; } = true;
    public bool OnGround { get; set; }
    public double WindDirectionTrueDeg { get; set; }
    public double WindKt { get; set; }
}

public sealed class ScoreItem
{
    public string Name { get; set; } = "";
    public string Measured { get; set; } = "";
    public string Target { get; set; } = "";
    public double PointsLost { get; set; }
    public double MaxPoints { get; set; }
    public string Note { get; set; } = "";
}

public sealed class LandingScore
{
    public int Score { get; set; }
    public string Grade { get; set; } = "";
    public List<ScoreItem> Items { get; set; } = new();
    public bool WentAroundRecommended { get; set; }
    public string Summary { get; set; } = "";
}

public sealed class ApproachSetup
{
    public string AirportIdent { get; set; } = "";
    public string RunwayIdent { get; set; } = "";
    public double DistanceNm { get; set; } = 6;
    public double HeightAboveRunwayFt { get; set; }
    public double SeaLevelAltitudeFt { get; set; }
    public double HeadingTrueDeg { get; set; }
    public double VerticalSpeedFpm { get; set; }
    public double AirspeedKt { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string RunwayReason { get; set; } = "";
    public string Pattern { get; set; } = "Straight-in";
    public string PatternBrief { get; set; } = "";
    public string StartLeg { get; set; } = "Final";
    public List<PathPoint> Path { get; set; } = new();
    public List<PathPoint> PatternPoints { get; set; } = new();
}

public sealed class PathPoint
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Label { get; set; } = "";
}

public sealed class TrackPoint
{
    public double AlongNm { get; set; }
    public double CrossFt { get; set; }
    public double HeightFt { get; set; }
    public double GlideFt { get; set; }
    public bool OnGround { get; set; }
}

public sealed class LandingReport
{
    public string Airport { get; set; } = "";
    public string AirportName { get; set; } = "";
    public string Runway { get; set; } = "";
    public string Aircraft { get; set; } = "";
    public int Score { get; set; }
    public string Grade { get; set; } = "";
    public string Summary { get; set; } = "";
    public double VerticalSpeedFpm { get; set; }
    public double GLoad { get; set; }
    public double PitchDeg { get; set; }
    public double BankDeg { get; set; }
    public double HeadingTrueDeg { get; set; }
    public double CrabDeg { get; set; }
    public double SideslipDeg { get; set; }
    public double GroundSpeedKt { get; set; }
    public double IndicatedAirspeedKt { get; set; }
    public double CenterlineFt { get; set; }
    public double TouchdownDistanceFt { get; set; }
    public bool InTouchdownZone { get; set; }
    public int BounceCount { get; set; }
    public double HeadwindKt { get; set; }
    public double CrosswindKt { get; set; }
    public double WindDirectionTrueDeg { get; set; }
    public double WindKt { get; set; }
    public double RunwayLengthFt { get; set; }
    public double RunwayWidthFt { get; set; }
    public double TouchdownZoneFt { get; set; }
    public string Debrief { get; set; } = "";
    public string AiDebrief { get; set; } = "";
    public List<TechniqueTip> Techniques { get; set; } = new();
    public List<ScoreItem> Items { get; set; } = new();
    public List<TrackPoint> Track { get; set; } = new();
    public List<RunwayEnd> Runways { get; set; } = new();
    public double AirportLatitude { get; set; }
    public double AirportLongitude { get; set; }
    public ApproachSetup? Setup { get; set; }
}

public sealed class CatalogAirport
{
    public string Ident { get; set; } = "";
    public string Name { get; set; } = "";
    public string Municipality { get; set; } = "";
    public string Iata { get; set; } = "";
    public string Continent { get; set; } = "";
    public string Country { get; set; } = "";
    public string CountryName { get; set; } = "";
    public string Region { get; set; } = "";
    public string RegionName { get; set; } = "";
    public string Size { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double ElevationFt { get; set; }
    public double LongestRunwayFt { get; set; }
}

public sealed class AirportFilter
{
    public string? Continent { get; set; }
    public string? Country { get; set; }
    public string? Size { get; set; }
    public string? Daylight { get; set; }
    public DateTime UtcNow { get; set; } = DateTime.UtcNow;
    public double MinRunwayFt { get; set; }
}
