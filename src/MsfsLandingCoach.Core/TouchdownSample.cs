namespace MsfsLandingCoach.Core;

public static class TouchdownSample
{
    public static FlightSample Contact(IReadOnlyList<FlightSample> samples)
    {
        for (var i = 1; i < samples.Count; i++)
        {
            if (!samples[i - 1].OnGround && samples[i].OnGround)
            {
                return samples[i];
            }
        }

        return samples.LastOrDefault(sample => sample.OnGround) ?? samples[^1];
    }

    public static FlightSample Speed(IReadOnlyList<FlightSample> samples)
    {
        for (var i = 1; i < samples.Count; i++)
        {
            if (!samples[i - 1].OnGround && samples[i].OnGround)
            {
                return samples[i - 1];
            }
        }

        return Contact(samples);
    }
}
