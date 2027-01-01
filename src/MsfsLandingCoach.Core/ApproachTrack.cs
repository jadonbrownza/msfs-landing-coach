namespace MsfsLandingCoach.Core;

public static class ApproachTrack
{
    public static bool HasAssignedPath(ApproachSetup? setup) =>
        setup != null && setup.Path.Count >= 2;

    public static bool IsCircuit(ApproachSetup? setup) =>
        setup != null && setup.StartLeg is "Downwind" or "Base";

    public static FlightSample StartSample(IReadOnlyList<FlightSample> samples, ApproachSetup? setup)
    {
        var airborne = samples.Where(sample => !sample.OnGround).ToList();
        if (airborne.Count == 0) return samples[0];

        var window = airborne.Where(sample => sample.TimeSeconds <= airborne[0].TimeSeconds + 10).ToList();
        if (window.Count == 0) window = [airborne[0]];
        if (setup == null) return window.Count > 4 ? window[Math.Min(4, window.Count - 1)] : window[^1];

        return window
            .OrderBy(sample =>
                Geo.DistanceNm(sample.Latitude, sample.Longitude, setup.Latitude, setup.Longitude) * Geo.FeetPerNauticalMile
                + Math.Abs(sample.AltitudeAglFt - setup.HeightAboveRunwayFt)
                + Math.Abs(Geo.HeadingDelta(setup.HeadingTrueDeg, sample.HeadingTrueDeg)) * 20)
            .First();
    }

    public static List<FlightSample> FinalSamples(IReadOnlyList<FlightSample> samples, RunwayEnd runway) =>
        FinalRun(samples, runway, OnFinal, fallback: true);

    private static List<FlightSample> FinalRun(
        IReadOnlyList<FlightSample> samples,
        RunwayEnd runway,
        Func<FlightSample, RunwayEnd, bool> onFinal,
        bool fallback)
    {
        var airborne = samples.Where(sample => !sample.OnGround).ToList();
        if (airborne.Count == 0) return [];

        var lastFinal = -1;
        for (var i = airborne.Count - 1; i >= 0; i--)
        {
            if (!onFinal(airborne[i], runway)) continue;
            lastFinal = i;
            break;
        }

        if (lastFinal < 0)
        {
            return fallback ? airborne.TakeLast(Math.Min(12, airborne.Count)).ToList() : [];
        }

        var start = lastFinal;
        while (start > 0 && onFinal(airborne[start - 1], runway))
        {
            start--;
        }

        return airborne.Skip(start).Take(lastFinal - start + 1).ToList();
    }

    public static List<FlightSample> EstablishedFinalSamples(IReadOnlyList<FlightSample> samples, RunwayEnd runway) =>
        FinalRun(samples, runway, EstablishedOnFinal, fallback: false);

    public static bool OnFinal(FlightSample sample, RunwayEnd runway) =>
        OnFinal(sample, runway, 40);

    public static bool EstablishedOnFinal(FlightSample sample, RunwayEnd runway) =>
        OnFinal(sample, runway, 20);

    public static bool OnFinal(FlightSample sample, RunwayEnd runway, double maxHeadingErrorDeg)
    {
        if (sample.OnGround) return false;
        var along = AlongTrackFt(sample, runway);
        if (along > 250) return false;

        var beforeFt = Math.Max(-along, 0);
        if (beforeFt > 4.5 * Geo.FeetPerNauticalMile) return false;

        var headingError = Math.Abs(Geo.HeadingDelta(runway.HeadingTrueDeg, sample.HeadingTrueDeg));
        if (headingError > maxHeadingErrorDeg) return false;

        var cross = Math.Abs(CenterlineFt(sample, runway));
        var maxCross = Math.Min(900, 180 + beforeFt * 0.10);
        return cross <= maxCross;
    }

    public static double DistanceToPathFt(FlightSample sample, IReadOnlyList<PathPoint> path)
    {
        if (path.Count == 0) return 0;
        if (path.Count == 1)
        {
            return Geo.DistanceNm(sample.Latitude, sample.Longitude, path[0].Latitude, path[0].Longitude) * Geo.FeetPerNauticalMile;
        }

        var best = double.MaxValue;
        for (var i = 1; i < path.Count; i++)
        {
            best = Math.Min(best, DistanceToSegmentFt(sample, path[i - 1], path[i]));
        }
        return best;
    }

    public static string NearestLeg(FlightSample sample, IReadOnlyList<PathPoint> path)
    {
        if (path.Count < 2) return path.Count == 1 ? path[0].Label : "";

        var best = double.MaxValue;
        var label = path[1].Label;
        for (var i = 1; i < path.Count; i++)
        {
            var distance = DistanceToSegmentFt(sample, path[i - 1], path[i]);
            if (distance >= best) continue;
            best = distance;
            label = string.IsNullOrWhiteSpace(path[i - 1].Label) ? path[i].Label : path[i - 1].Label;
        }
        return label;
    }

    public static double AlongTrackFt(FlightSample sample, RunwayEnd runway)
    {
        var distNm = Geo.DistanceNm(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var bearing = Bearing(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var relative = Geo.HeadingDelta(runway.HeadingTrueDeg, bearing) * Math.PI / 180.0;
        return distNm * Geo.FeetPerNauticalMile * Math.Cos(relative);
    }

    public static double CenterlineFt(FlightSample sample, RunwayEnd runway)
    {
        var distNm = Geo.DistanceNm(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var bearing = Bearing(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var relative = Geo.HeadingDelta(runway.HeadingTrueDeg, bearing) * Math.PI / 180.0;
        return distNm * Geo.FeetPerNauticalMile * Math.Sin(relative);
    }

    public static double DistanceToThresholdNm(FlightSample sample, RunwayEnd runway)
    {
        var along = AlongTrackFt(sample, runway);
        if (along < 0) return -along / Geo.FeetPerNauticalMile;
        return Geo.DistanceNm(sample.Latitude, sample.Longitude, runway.Latitude, runway.Longitude);
    }

    public static double HeightAboveRunwayFt(FlightSample sample, RunwayEnd runway)
    {
        if (Math.Abs(sample.AltitudeMslFt) > 1)
        {
            return sample.AltitudeMslFt - runway.ElevationFt;
        }

        return sample.AltitudeAglFt;
    }

    private static double DistanceToSegmentFt(FlightSample sample, PathPoint from, PathPoint to)
    {
        var ax = EastNm(from.Latitude, from.Longitude, sample.Latitude, sample.Longitude);
        var ay = NorthNm(from.Latitude, sample.Latitude);
        var bx = EastNm(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
        var by = NorthNm(from.Latitude, to.Latitude);
        var length2 = bx * bx + by * by;
        var t = length2 <= 0.0000001 ? 0 : Math.Clamp((ax * bx + ay * by) / length2, 0, 1);
        var dx = ax - bx * t;
        var dy = ay - by * t;
        return Math.Sqrt(dx * dx + dy * dy) * Geo.FeetPerNauticalMile;
    }

    private static double EastNm(double lat1, double lon1, double lat2, double lon2) =>
        Geo.DistanceNm(lat1, lon1, lat1, lon2) * Math.Sign(lon2 - lon1 == 0 ? 1 : lon2 - lon1);

    private static double NorthNm(double lat1, double lat2) =>
        Geo.DistanceNm(lat1, 0, lat2, 0) * Math.Sign(lat2 - lat1 == 0 ? 1 : lat2 - lat1);

    private static double Bearing(double lat1, double lon1, double lat2, double lon2)
    {
        var p1 = lat1 * Math.PI / 180.0;
        var p2 = lat2 * Math.PI / 180.0;
        var dl = (lon2 - lon1) * Math.PI / 180.0;
        var y = Math.Sin(dl) * Math.Cos(p2);
        var x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
        return Geo.NormalizeHeading(Math.Atan2(y, x) * 180.0 / Math.PI);
    }
}
