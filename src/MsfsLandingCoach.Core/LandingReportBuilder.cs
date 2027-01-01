namespace MsfsLandingCoach.Core;

public static class LandingReportBuilder
{
    public static LandingReport Build(
        IReadOnlyList<FlightSample> samples,
        AirportLayout airport,
        RunwayEnd runway,
        WeatherSnapshot weather,
        AircraftProfile aircraft,
        LandingScore score,
        string debrief,
        string? aiDebrief,
        ApproachSetup? setup = null)
    {
        var touchdown = TouchdownSample.Contact(samples);
        var speed = TouchdownSample.Speed(samples);

        var (head, cross) = Geo.WindComponents(runway.HeadingTrueDeg, weather.WindDirectionTrueDeg, weather.WindKt);
        var zone = Math.Min(3000, Math.Max(runway.LengthFt / 3.0, 1000));
        var along = AlongTrackFt(touchdown, runway);
        var bounces = 0;
        var seenTouch = false;
        for (var i = 1; i < samples.Count; i++)
        {
            if (!samples[i - 1].OnGround && samples[i].OnGround) seenTouch = true;
            if (seenTouch && samples[i - 1].OnGround && !samples[i].OnGround) bounces++;
        }

        var track = samples
            .Where((_, index) => index % 4 == 0 || samples[index].OnGround)
            .Select(sample =>
            {
                var alongFt = AlongTrackFt(sample, runway);
                var height = ApproachTrack.HeightAboveRunwayFt(sample, runway);
                return new TrackPoint
                {
                    AlongNm = alongFt / Geo.FeetPerNauticalMile,
                    CrossFt = CenterlineFt(sample, runway),
                    HeightFt = height,
                    GlideFt = GlideReferenceFt(sample, runway, setup, alongFt),
                    OnGround = sample.OnGround
                };
            })
            .ToList();
        track = TrackFilter.Apply(track);

        return new LandingReport
        {
            Airport = airport.Ident,
            AirportName = airport.Name,
            Runway = runway.Ident,
            Aircraft = aircraft.Title,
            Score = score.Score,
            Grade = score.Grade,
            Summary = score.Summary,
            VerticalSpeedFpm = touchdown.VerticalSpeedFpm,
            GLoad = touchdown.GForce,
            PitchDeg = touchdown.PitchDeg,
            BankDeg = touchdown.BankDeg,
            HeadingTrueDeg = touchdown.HeadingTrueDeg,
            CrabDeg = Geo.HeadingDelta(runway.HeadingTrueDeg, touchdown.HeadingTrueDeg),
            SideslipDeg = touchdown.SideslipDeg,
            GroundSpeedKt = speed.GroundSpeedKt,
            IndicatedAirspeedKt = speed.IndicatedAirspeedKt,
            CenterlineFt = CenterlineFt(touchdown, runway),
            TouchdownDistanceFt = along,
            InTouchdownZone = along >= -50 && along <= zone && Math.Abs(CenterlineFt(touchdown, runway)) <= Math.Max(runway.WidthFt, 40) / 2.0 + 10,
            BounceCount = bounces,
            HeadwindKt = head,
            CrosswindKt = cross,
            WindDirectionTrueDeg = weather.WindDirectionTrueDeg,
            WindKt = weather.WindKt,
            RunwayLengthFt = runway.LengthFt,
            RunwayWidthFt = runway.WidthFt,
            TouchdownZoneFt = zone,
            Debrief = debrief,
            AiDebrief = aiDebrief ?? "",
            Items = score.Items,
            Track = track,
            Runways = airport.Runways,
            AirportLatitude = airport.Latitude,
            AirportLongitude = airport.Longitude,
            Setup = setup == null ? null : ApproachRestore.Copy(setup)
        };
    }

    private static double GlideReferenceFt(FlightSample sample, RunwayEnd runway, ApproachSetup? setup, double alongFt)
    {
        if (sample.OnGround || alongFt >= 0)
        {
            return 0;
        }

        if (ApproachTrack.OnFinal(sample, runway) || !ApproachTrack.IsCircuit(setup))
        {
            return Geo.GlidepathHeightFt(Math.Max(-alongFt / Geo.FeetPerNauticalMile, 0.02));
        }

        return setup!.HeightAboveRunwayFt;
    }

    private static double CenterlineFt(FlightSample sample, RunwayEnd runway)
    {
        var distNm = Geo.DistanceNm(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var bearing = Bearing(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var relative = Geo.HeadingDelta(runway.HeadingTrueDeg, bearing) * Math.PI / 180.0;
        return distNm * Geo.FeetPerNauticalMile * Math.Sin(relative);
    }

    private static double AlongTrackFt(FlightSample sample, RunwayEnd runway)
    {
        var distNm = Geo.DistanceNm(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var bearing = Bearing(runway.Latitude, runway.Longitude, sample.Latitude, sample.Longitude);
        var relative = Geo.HeadingDelta(runway.HeadingTrueDeg, bearing) * Math.PI / 180.0;
        return distNm * Geo.FeetPerNauticalMile * Math.Cos(relative);
    }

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
