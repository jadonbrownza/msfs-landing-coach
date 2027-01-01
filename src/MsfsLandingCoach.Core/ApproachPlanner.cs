namespace MsfsLandingCoach.Core;

public static class ApproachPlanner
{
    public const double DefaultDistanceNm = 6.0;
    public const double DefaultGlideDeg = 3.0;

    public static readonly string[] Patterns =
    {
        "Straight-in",
        "Left downwind",
        "Right downwind",
        "Left base",
        "Right base",
        "Left traffic",
        "Right traffic",
        "Short final",
        "Long final",
        "High and close",
        "Offset left",
        "Offset right"
    };

    public static ApproachSetup ProperDefaults(
        AirportLayout airport,
        RunwayEnd runway,
        AircraftProfile aircraft,
        string runwayReason)
    {
        var height = Geo.GlidepathHeightFt(DefaultDistanceNm, DefaultGlideDeg);
        return Build(airport, runway, aircraft, DefaultDistanceNm, height, 0, runwayReason, "Straight-in");
    }

    public static ApproachSetup RandomizedDefaults(
        AirportLayout airport,
        RunwayEnd runway,
        AircraftProfile aircraft,
        string runwayReason,
        Random random,
        bool atcSurprises)
    {
        var pattern = atcSurprises ? Patterns[random.Next(Patterns.Length)] : "Straight-in";
        var distance = 5.0 + random.NextDouble() * 3.0;
        var pathHeight = Geo.GlidepathHeightFt(distance, DefaultGlideDeg);
        var height = pathHeight + (random.NextDouble() * 200.0 - 80.0);
        height = Math.Clamp(height, 1200, 2800);
        var offsetNm = atcSurprises ? 0 : (random.NextDouble() * 0.3) - 0.15;
        return Build(airport, runway, aircraft, distance, height, offsetNm, runwayReason, pattern);
    }

    public static ApproachSetup Build(
        AirportLayout airport,
        RunwayEnd runway,
        AircraftProfile aircraft,
        double distanceNm,
        double heightAboveRunwayFt,
        double lateralOffsetNm,
        string runwayReason,
        string pattern = "Straight-in")
    {
        pattern = Patterns.Contains(pattern) ? pattern : "Straight-in";
        var setup = pattern switch
        {
            "Left downwind" => PatternStart(runway, aircraft, runwayReason, pattern, side: -1, start: "Downwind", extraDownwindNm: 0.3),
            "Right downwind" => PatternStart(runway, aircraft, runwayReason, pattern, side: 1, start: "Downwind", extraDownwindNm: 0.3),
            "Left traffic" => PatternStart(runway, aircraft, runwayReason, pattern, side: -1, start: "Downwind", extraDownwindNm: 1.0),
            "Right traffic" => PatternStart(runway, aircraft, runwayReason, pattern, side: 1, start: "Downwind", extraDownwindNm: 1.0),
            "Left base" => BaseStart(runway, aircraft, runwayReason, pattern, side: -1),
            "Right base" => BaseStart(runway, aircraft, runwayReason, pattern, side: 1),
            "Short final" => Straight(airport, runway, aircraft, 2.5, Geo.GlidepathHeightFt(2.5), 0, runwayReason, pattern),
            "Long final" => Straight(airport, runway, aircraft, 10, Geo.GlidepathHeightFt(10), 0, runwayReason, pattern),
            "High and close" => Straight(airport, runway, aircraft, 3.0, Geo.GlidepathHeightFt(3.0) + 700, 0, runwayReason, pattern),
            "Offset left" => Straight(airport, runway, aircraft, distanceNm, heightAboveRunwayFt, -0.7, runwayReason, pattern),
            "Offset right" => Straight(airport, runway, aircraft, distanceNm, heightAboveRunwayFt, 0.7, runwayReason, pattern),
            _ => Straight(airport, runway, aircraft, distanceNm, heightAboveRunwayFt, lateralOffsetNm, runwayReason, "Straight-in")
        };

        setup.AirportIdent = airport.Ident;
        setup.SeaLevelAltitudeFt = Math.Round(Geo.SeaLevelAltitudeFt(runway.ElevationFt, setup.HeightAboveRunwayFt));
        setup.PatternBrief = Brief(setup.Pattern, runway.Ident);
        if (setup.PatternPoints.Count == 0)
        {
            setup.PatternPoints = setup.Path.ToList();
            setup.StartLeg = "Final";
        }
        return setup;
    }

    private static ApproachSetup Straight(
        AirportLayout airport,
        RunwayEnd runway,
        AircraftProfile aircraft,
        double distanceNm,
        double heightAboveRunwayFt,
        double lateralOffsetNm,
        string runwayReason,
        string pattern)
    {
        var backHeading = Geo.NormalizeHeading(runway.HeadingTrueDeg + 180.0);
        var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, backHeading, distanceNm);
        if (Math.Abs(lateralOffsetNm) > 0.001)
        {
            var side = Geo.NormalizeHeading(runway.HeadingTrueDeg + (lateralOffsetNm > 0 ? 90 : -90));
            (lat, lon) = Geo.Destination(lat, lon, side, Math.Abs(lateralOffsetNm));
        }

        var speed = aircraft.ApproachSpeedKt;
        var vs = -(heightAboveRunwayFt / Math.Max(distanceNm, 0.5)) * (speed / 60.0);
        var heading = runway.HeadingTrueDeg;
        if (Math.Abs(lateralOffsetNm) > 0.2)
        {
            heading = Geo.NormalizeHeading(runway.HeadingTrueDeg + (lateralOffsetNm > 0 ? -12 : 12));
        }

        return new ApproachSetup
        {
            AirportIdent = airport.Ident,
            RunwayIdent = runway.Ident,
            DistanceNm = Math.Round(distanceNm, 2),
            HeightAboveRunwayFt = Math.Round(heightAboveRunwayFt),
            HeadingTrueDeg = Math.Round(heading, 1),
            VerticalSpeedFpm = Math.Round(vs),
            AirspeedKt = Math.Round(speed),
            Latitude = lat,
            Longitude = lon,
            RunwayReason = runwayReason,
            Pattern = pattern,
            Path = FinalPath(runway, lat, lon)
        };
    }

    private static ApproachSetup PatternStart(
        RunwayEnd runway,
        AircraftProfile aircraft,
        string runwayReason,
        string pattern,
        int side,
        string start,
        double extraDownwindNm)
    {
        var legs = PatternLegs(runway, side, extraDownwindNm);
        var startPoint = start == "Base" ? legs.Base : legs.Downwind;
        var heading = start == "Base"
            ? Geo.NormalizeHeading(runway.HeadingTrueDeg - side * 90)
            : Geo.NormalizeHeading(runway.HeadingTrueDeg + 180);
        var path = start == "Base"
            ? new List<PathPoint> { legs.Base, legs.Final, legs.Threshold }
            : new List<PathPoint> { legs.Downwind, legs.Base, legs.Final, legs.Threshold };

        return new ApproachSetup
        {
            RunwayIdent = runway.Ident,
            DistanceNm = start == "Base" ? 1.0 : Math.Round((runway.LengthFt / Geo.FeetPerNauticalMile) + extraDownwindNm + 1.0, 2),
            HeightAboveRunwayFt = start == "Base" ? 800 : 1000,
            HeadingTrueDeg = Math.Round(heading, 1),
            VerticalSpeedFpm = start == "Base" ? -400 : 0,
            AirspeedKt = Math.Round(aircraft.ApproachSpeedKt + (start == "Base" ? 5 : 10)),
            Latitude = startPoint.Latitude,
            Longitude = startPoint.Longitude,
            RunwayReason = runwayReason,
            Pattern = pattern,
            StartLeg = start,
            Path = path,
            PatternPoints = new List<PathPoint> { legs.Downwind, legs.Base, legs.Final, legs.Threshold }
        };
    }

    private static ApproachSetup BaseStart(RunwayEnd runway, AircraftProfile aircraft, string runwayReason, string pattern, int side)
    {
        return PatternStart(runway, aircraft, runwayReason, pattern, side, "Base", 0.3);
    }

    private static (PathPoint Downwind, PathPoint Base, PathPoint Final, PathPoint Threshold) PatternLegs(RunwayEnd runway, int side, double extraDownwindNm)
    {
        var lengthNm = Math.Max(runway.LengthFt, 3000) / Geo.FeetPerNauticalMile;
        var back = Geo.NormalizeHeading(runway.HeadingTrueDeg + 180);
        var sideHeading = Geo.NormalizeHeading(runway.HeadingTrueDeg + (side > 0 ? 90 : -90));
        var far = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg, lengthNm + extraDownwindNm);
        var downwindAbeam = Geo.Destination(far.Lat, far.Lon, sideHeading, 1.0);
        var baseAbeam = Geo.Destination(runway.Latitude, runway.Longitude, back, 1.0);
        var baseTurn = Geo.Destination(baseAbeam.Lat, baseAbeam.Lon, sideHeading, 1.0);
        var final = Geo.Destination(runway.Latitude, runway.Longitude, back, 1.0);
        return (
            new PathPoint { Latitude = downwindAbeam.Lat, Longitude = downwindAbeam.Lon, Label = "Downwind" },
            new PathPoint { Latitude = baseTurn.Lat, Longitude = baseTurn.Lon, Label = "Base" },
            new PathPoint { Latitude = final.Lat, Longitude = final.Lon, Label = "Final" },
            new PathPoint { Latitude = runway.Latitude, Longitude = runway.Longitude, Label = "Threshold" }
        );
    }

    private static List<PathPoint> FinalPath(RunwayEnd runway, double lat, double lon) =>
    [
        new PathPoint { Latitude = lat, Longitude = lon, Label = "Start" },
        new PathPoint { Latitude = runway.Latitude, Longitude = runway.Longitude, Label = "Threshold" }
    ];

    private static string Brief(string pattern, string runway) => pattern switch
    {
        "Left downwind" => Lesson(runway, "Downwind", "left"),
        "Right downwind" => Lesson(runway, "Downwind", "right"),
        "Left traffic" => Lesson(runway, "Downwind", "left") + " This start is farther out on downwind.",
        "Right traffic" => Lesson(runway, "Downwind", "right") + " This start is farther out on downwind.",
        "Left base" => Lesson(runway, "Base", "left"),
        "Right base" => Lesson(runway, "Base", "right"),
        "Short final" => $"Start on final, close to runway {runway}. Final is the last leg: lined up with the runway, descending to land.",
        "Long final" => $"Start on a long final for runway {runway}. Final is the leg lined up with the runway. You have more distance to settle the speed and path.",
        "High and close" => $"Start on final for runway {runway}, higher than the normal path. Final is the leg lined up with the runway.",
        "Offset left" => $"Start left of final for runway {runway}, then join the leg that lines up with the runway.",
        "Offset right" => $"Start right of final for runway {runway}, then join the leg that lines up with the runway.",
        _ => $"Start on final for runway {runway}. Final is the leg lined up with the runway, descending to land."
    };

    private static string Lesson(string runway, string startLeg, string side)
    {
        var turn = side == "left" ? "left" : "right";
        if (startLeg == "Base")
        {
            return $"Start on {side} base for runway {runway}. Base is the leg across, toward the runway. Then turn {turn} onto final and line up with the runway.";
        }

        return $"Start on {side} downwind for runway {runway}. Downwind is parallel to the runway, flown opposite the landing direction, with the runway on your {side}. Then turn {turn} onto base, and turn {turn} again onto final.";
    }
}
