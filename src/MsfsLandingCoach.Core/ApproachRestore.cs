using System.Globalization;
using System.Text.RegularExpressions;

namespace MsfsLandingCoach.Core;

public static class ApproachRestore
{
    private static readonly Regex AssignedStartPattern = new(
        @"^(?<pattern>.+), heading (?<heading>-?\d+(?:\.\d+)?)°, (?<height>\d+(?:\.\d+)?) ft, (?<speed>\d+(?:\.\d+)?) kt$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static ApproachSetup Copy(ApproachSetup setup) => new()
    {
        AirportIdent = setup.AirportIdent,
        RunwayIdent = setup.RunwayIdent,
        DistanceNm = setup.DistanceNm,
        HeightAboveRunwayFt = setup.HeightAboveRunwayFt,
        SeaLevelAltitudeFt = setup.SeaLevelAltitudeFt,
        HeadingTrueDeg = setup.HeadingTrueDeg,
        VerticalSpeedFpm = setup.VerticalSpeedFpm,
        AirspeedKt = setup.AirspeedKt,
        Latitude = setup.Latitude,
        Longitude = setup.Longitude,
        RunwayReason = setup.RunwayReason,
        Pattern = setup.Pattern,
        PatternBrief = setup.PatternBrief,
        StartLeg = setup.StartLeg,
        Path = setup.Path.Select(CopyPoint).ToList(),
        PatternPoints = setup.PatternPoints.Select(CopyPoint).ToList()
    };

    public static ApproachSetup? FromReport(
        LandingReport report,
        AirportLayout airport,
        RunwayEnd runway,
        AircraftProfile aircraft)
    {
        if (Usable(report.Setup, airport.Ident, runway.Ident))
        {
            return Copy(report.Setup!);
        }

        var assigned = ParseAssignedStart(report);
        var fromTrack = FromTrack(report, airport, runway, aircraft);
        if (assigned is { } start)
        {
            var distance = DistanceFromTrack(report) ?? ApproachPlanner.DefaultDistanceNm;
            var reason = $"Runway {runway.Ident}, from the saved landing.";
            var rebuilt = ApproachPlanner.Build(airport, runway, aircraft, distance, start.HeightFt, 0, reason, start.Pattern);
            if (fromTrack == null || Geo.DistanceNm(rebuilt.Latitude, rebuilt.Longitude, fromTrack.Latitude, fromTrack.Longitude) * Geo.FeetPerNauticalMile <= 200)
            {
                rebuilt.AirspeedKt = Math.Round(start.SpeedKt);
                return rebuilt;
            }

            fromTrack.Pattern = start.Pattern;
            fromTrack.HeadingTrueDeg = rebuilt.HeadingTrueDeg;
            fromTrack.HeightAboveRunwayFt = Math.Round(start.HeightFt);
            fromTrack.SeaLevelAltitudeFt = Math.Round(Geo.SeaLevelAltitudeFt(runway.ElevationFt, start.HeightFt));
            fromTrack.AirspeedKt = Math.Round(start.SpeedKt);
            fromTrack.PatternBrief = rebuilt.PatternBrief;
            fromTrack.StartLeg = rebuilt.StartLeg;
            return fromTrack;
        }

        return fromTrack;
    }

    public static bool SameFormStart(ApproachSetup? setup, string runwayIdent, string pattern, double distanceNm, double heightFt)
    {
        if (setup == null || !ApproachTrack.HasAssignedPath(setup)) return false;
        if (!string.Equals(setup.RunwayIdent, runwayIdent, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(setup.Pattern, pattern, StringComparison.OrdinalIgnoreCase)) return false;
        return Math.Abs(setup.DistanceNm - distanceNm) <= 0.05
            && Math.Abs(setup.HeightAboveRunwayFt - heightFt) <= 1;
    }

    public static bool Usable(ApproachSetup? setup, string airportIdent, string runwayIdent)
    {
        if (!ApproachTrack.HasAssignedPath(setup) || setup == null) return false;
        if (setup.Latitude == 0 && setup.Longitude == 0) return false;
        if (!string.IsNullOrWhiteSpace(setup.AirportIdent)
            && !string.Equals(setup.AirportIdent, airportIdent, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(setup.RunwayIdent)
            || string.Equals(setup.RunwayIdent, runwayIdent, StringComparison.OrdinalIgnoreCase);
    }

    private static AssignedStart? ParseAssignedStart(LandingReport report)
    {
        var item = report.Items.FirstOrDefault(score => score.Name == "Start conditions");
        if (item == null || string.IsNullOrWhiteSpace(item.Target)) return null;
        var match = AssignedStartPattern.Match(item.Target.Trim());
        if (!match.Success) return null;
        var pattern = match.Groups["pattern"].Value.Trim();
        if (!ApproachPlanner.Patterns.Contains(pattern)) return null;
        return new AssignedStart(
            pattern,
            double.Parse(match.Groups["height"].Value, CultureInvariant),
            double.Parse(match.Groups["speed"].Value, CultureInvariant));
    }

    private static double? DistanceFromTrack(LandingReport report)
    {
        if (report.Track.Count == 0) return null;
        var along = report.Track[0].AlongNm;
        return along < -0.4 ? Math.Round(-along, 2) : null;
    }

    private static ApproachSetup? FromTrack(
        LandingReport report,
        AirportLayout airport,
        RunwayEnd runway,
        AircraftProfile aircraft)
    {
        if (report.Track.Count == 0) return null;
        var start = report.Track[0];
        var (lat, lon) = PositionFromTrack(runway, start);
        var heading = HeadingFromTrack(runway, report.Track);
        var height = Math.Max(200, start.HeightFt);
        var path = new List<PathPoint>
        {
            new() { Latitude = lat, Longitude = lon, Label = "Start" },
            new() { Latitude = runway.Latitude, Longitude = runway.Longitude, Label = "Threshold" }
        };
        return new ApproachSetup
        {
            AirportIdent = airport.Ident,
            RunwayIdent = runway.Ident,
            DistanceNm = Math.Round(Math.Max(0.3, Math.Abs(start.AlongNm)), 2),
            HeightAboveRunwayFt = Math.Round(height),
            SeaLevelAltitudeFt = Math.Round(Geo.SeaLevelAltitudeFt(runway.ElevationFt, height)),
            HeadingTrueDeg = Math.Round(heading, 1),
            VerticalSpeedFpm = 0,
            AirspeedKt = Math.Round(aircraft.ApproachSpeedKt),
            Latitude = lat,
            Longitude = lon,
            RunwayReason = $"Runway {runway.Ident}, from the saved landing.",
            Pattern = "Straight-in",
            PatternBrief = $"Start from the same position as the saved landing for runway {runway.Ident}.",
            StartLeg = "Final",
            Path = path,
            PatternPoints = path.Select(CopyPoint).ToList()
        };
    }

    private static (double Lat, double Lon) PositionFromTrack(RunwayEnd runway, TrackPoint point)
    {
        var alongPoint = point.AlongNm < 0
            ? Geo.Destination(runway.Latitude, runway.Longitude, Geo.NormalizeHeading(runway.HeadingTrueDeg + 180), -point.AlongNm)
            : Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg, point.AlongNm);
        if (Math.Abs(point.CrossFt) < 1) return alongPoint;
        var side = Geo.NormalizeHeading(runway.HeadingTrueDeg + (point.CrossFt > 0 ? 90 : -90));
        return Geo.Destination(alongPoint.Lat, alongPoint.Lon, side, Math.Abs(point.CrossFt) / Geo.FeetPerNauticalMile);
    }

    private static double HeadingFromTrack(RunwayEnd runway, IReadOnlyList<TrackPoint> track)
    {
        if (track.Count < 2) return runway.HeadingTrueDeg;
        var alongFt = (track[1].AlongNm - track[0].AlongNm) * Geo.FeetPerNauticalMile;
        var crossFt = track[1].CrossFt - track[0].CrossFt;
        if (Math.Sqrt(alongFt * alongFt + crossFt * crossFt) < 40) return runway.HeadingTrueDeg;
        var relative = Math.Atan2(crossFt, alongFt) * 180.0 / Math.PI;
        return Geo.NormalizeHeading(runway.HeadingTrueDeg + relative);
    }

    private static PathPoint CopyPoint(PathPoint point) => new()
    {
        Latitude = point.Latitude,
        Longitude = point.Longitude,
        Label = point.Label
    };

    private static readonly CultureInfo CultureInvariant = CultureInfo.InvariantCulture;

    private readonly record struct AssignedStart(string Pattern, double HeightFt, double SpeedKt);
}
