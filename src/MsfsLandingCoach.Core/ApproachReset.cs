namespace MsfsLandingCoach.Core;

public static class ApproachReset
{
    public const double RetractedFlapsPercent = 8;
    public const double StartWindowFt = 800;
    public const double RecordTimeoutSeconds = 12;

    public static bool Ready(double flapsPercent, double distanceToStartFt, double secondsSincePlace, bool flapsFalling)
    {
        if (secondsSincePlace >= RecordTimeoutSeconds && !flapsFalling) return true;
        if (distanceToStartFt > StartWindowFt) return false;
        return flapsPercent <= RetractedFlapsPercent;
    }

    public static List<FlightSample> Trim(IReadOnlyList<FlightSample> samples, ApproachSetup? setup)
    {
        if (samples.Count == 0) return [];
        var start = 0;
        if (ApproachTrack.HasAssignedPath(setup))
        {
            var near = -1;
            for (var i = 0; i < samples.Count; i++)
            {
                if (DistanceToStartFt(samples[i], setup!) <= StartWindowFt)
                {
                    near = i;
                    break;
                }
            }

            if (near > 0) start = near;
        }

        if (!ApproachTrack.HasAssignedPath(setup))
        {
            return samples.Skip(start).ToList();
        }

        var end = start;
        var opening = samples[start].FlapsPercent;
        var lowest = opening;
        var retracted = opening <= RetractedFlapsPercent;
        for (var i = start; i < samples.Count; i++)
        {
            var flaps = samples[i].FlapsPercent;
            if (flaps < lowest - 0.5) lowest = flaps;
            if (flaps <= RetractedFlapsPercent)
            {
                retracted = true;
                end = i;
                break;
            }

            if (lowest <= opening - 8 && flaps > lowest + 5)
            {
                retracted = true;
                end = Math.Max(start, i - 1);
                break;
            }

            end = i;
        }

        if (!retracted) end = start;
        if (end >= samples.Count - 1) end = start;
        return samples.Skip(end).ToList();
    }

    public static double DistanceToStartFt(FlightSample sample, ApproachSetup setup) =>
        Geo.DistanceNm(sample.Latitude, sample.Longitude, setup.Latitude, setup.Longitude) * Geo.FeetPerNauticalMile;
}
