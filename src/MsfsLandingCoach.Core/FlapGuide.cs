namespace MsfsLandingCoach.Core;

public sealed class FlapAdvice
{
    public double RecommendedDeg { get; set; }
    public double MinimumDeg { get; set; }
    public double MaximumDeg { get; set; }
    public bool UsesDegrees { get; set; }
    public string SettingText { get; set; } = "";
    public string Reason { get; set; } = "";
}

public static class FlapGuide
{
    public const double FullFlapsEarliestNm = 5.0;
    public const double FullFlapsEarliestFt = 1600;
    public const double LandingFlapsByFt = 500;
    public const double LateFlapsFt = 300;

    public static double Degrees(AircraftProfile aircraft, double flapsPercent)
    {
        if (aircraft.MaxFlapsDeg <= 0) return flapsPercent;
        return flapsPercent / 100.0 * aircraft.MaxFlapsDeg;
    }

    public static FlapAdvice For(AircraftProfile aircraft, RunwayEnd runway, WeatherSnapshot weather)
    {
        var (_, cross) = Geo.WindComponents(runway.HeadingTrueDeg, weather.WindDirectionTrueDeg, weather.WindKt);
        var crossKt = Math.Abs(cross);
        var gusty = weather.GustKt - weather.WindKt >= 8 || weather.WindKt >= 15;
        var shortField = runway.LengthFt > 0 && runway.LengthFt < Math.Max(3000, aircraft.MinRunwayFt * 1.2);

        if (aircraft.ApproachSpeedKt >= 110)
        {
            return new FlapAdvice
            {
                RecommendedDeg = 50,
                MinimumDeg = 20,
                MaximumDeg = 100,
                UsesDegrees = false,
                SettingText = aircraft.LandingFlapsTarget,
                Reason = "Use the landing flap setting for this aircraft, set before 500 ft."
            };
        }

        if (aircraft.MaxFlapsDeg <= 0 || aircraft.LandingFlapsDeg <= 0)
        {
            return new FlapAdvice
            {
                RecommendedDeg = 100,
                MinimumDeg = 20,
                MaximumDeg = 100,
                UsesDegrees = false,
                SettingText = aircraft.LandingFlapsTarget,
                Reason = "Extend the landing flaps on final, by 500 ft."
            };
        }

        var full = aircraft.LandingFlapsDeg;
        var partial = Math.Min(20, full);

        if (shortField)
        {
            return new FlapAdvice
            {
                RecommendedDeg = full,
                MinimumDeg = full - 1,
                MaximumDeg = full,
                UsesDegrees = true,
                SettingText = $"flaps {full:0}°",
                Reason = $"This runway is short for the aircraft, so flaps {full:0}° are the landing setting."
            };
        }

        if (crossKt >= 10 || gusty)
        {
            var wind = crossKt >= 10
                ? $"{crossKt:0} kt crosswind"
                : weather.WindKt >= 15
                    ? $"{weather.WindKt:0} kt of wind"
                    : "gusty wind";
            return new FlapAdvice
            {
                RecommendedDeg = partial,
                MinimumDeg = 10,
                MaximumDeg = full,
                UsesDegrees = true,
                SettingText = $"flaps {partial:0}°",
                Reason = $"With {wind}, flaps {partial:0}° are the usual landing setting. Full flaps are allowed, and a strong crosswind uses the smallest setting the runway length allows."
            };
        }

        return new FlapAdvice
        {
            RecommendedDeg = full,
            MinimumDeg = partial,
            MaximumDeg = full,
            UsesDegrees = true,
            SettingText = $"flaps {full:0}°",
            Reason = $"In this wind, flaps {full:0}° are the normal landing setting. Flaps {partial:0}° are acceptable."
        };
    }

    public static bool AtLeast(AircraftProfile aircraft, FlightSample sample, double amount) =>
        Degrees(aircraft, sample.FlapsPercent) + 0.6 >= amount;

    public static bool LandingSetting(AircraftProfile aircraft, FlightSample sample, FlapAdvice advice)
    {
        var amount = Degrees(aircraft, sample.FlapsPercent);
        return amount + 0.6 >= advice.MinimumDeg && amount - 0.6 <= advice.MaximumDeg;
    }

    public static bool FullFlaps(AircraftProfile aircraft, FlightSample sample, FlapAdvice advice) =>
        AtLeast(aircraft, sample, advice.UsesDegrees ? advice.MaximumDeg - 1 : 80);

    public static bool OnApproachCourse(FlightSample sample, RunwayEnd runway)
    {
        if (sample.OnGround) return false;
        var along = ApproachTrack.AlongTrackFt(sample, runway);
        if (along > 250) return false;

        var headingError = Math.Abs(Geo.HeadingDelta(runway.HeadingTrueDeg, sample.HeadingTrueDeg));
        if (headingError > 40) return false;

        var beforeFt = Math.Max(-along, 0);
        var maxCross = Math.Min(900, 180 + beforeFt * 0.10);
        return Math.Abs(ApproachTrack.CenterlineFt(sample, runway)) <= maxCross;
    }
}
