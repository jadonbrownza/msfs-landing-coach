namespace MsfsLandingCoach.Core;

public sealed class RunwayChoice
{
    public RunwayEnd Runway { get; set; } = new();
    public string Reason { get; set; } = "";
    public List<string> Alternatives { get; set; } = new();
}

public static class RunwaySelector
{
    public static RunwayChoice Choose(
        AirportLayout airport,
        WeatherSnapshot weather,
        AircraftProfile aircraft,
        string? atcDesignatedLandingRunway)
    {
        var usable = airport.Runways
            .Where(r => !r.Closed && r.LandingAllowed && r.LengthFt + 1 >= aircraft.MinRunwayFt)
            .ToList();

        if (usable.Count == 0)
        {
            usable = airport.Runways.Where(r => !r.Closed && r.LandingAllowed).ToList();
        }

        if (usable.Count == 0)
        {
            throw new InvalidOperationException($"No landing runway is available at {airport.Ident}.");
        }

        var designated = NormalizeIdent(atcDesignatedLandingRunway);
        if (!string.IsNullOrWhiteSpace(designated))
        {
            var match = usable.FirstOrDefault(r => NormalizeIdent(r.Ident) == designated);
            if (match != null)
            {
                return new RunwayChoice
                {
                    Runway = match,
                    Reason = $"MSFS ATC designated runway {match.Ident} for landing.",
                    Alternatives = usable.Where(r => r.Ident != match.Ident).Select(r => r.Ident).ToList()
                };
            }
        }

        var poorWeather = weather.VisibilityM > 0 && weather.VisibilityM < 8000
            || weather.CloudBaseFt > 0 && weather.CloudBaseFt < 3000;

        var ranked = usable
            .Select(r =>
            {
                var windKt = weather.GustKt > weather.WindKt ? weather.GustKt : weather.WindKt;
                var (head, cross) = Geo.WindComponents(r.HeadingTrueDeg, weather.WindDirectionTrueDeg, windKt);
                return new { Runway = r, Head = head, Cross = Math.Abs(cross) };
            })
            .OrderByDescending(x => x.Head)
            .ThenByDescending(x => poorWeather && x.Runway.HasIls)
            .ThenByDescending(x => x.Runway.LengthFt)
            .ThenBy(x => x.Cross)
            .ToList();

        var best = ranked[0];
        var close = ranked
            .Skip(1)
            .Where(x => Math.Abs(x.Head - best.Head) <= 1.0)
            .Select(x => x.Runway.Ident)
            .ToList();

        var reason = $"Runway {best.Runway.Ident} has the most headwind ({best.Head:0.0} kt)";
        if (poorWeather && best.Runway.HasIls)
        {
            reason += " and an ILS, which suits the current visibility or cloud";
        }
        reason += ".";
        if (close.Count > 0)
        {
            reason += " Also close: " + string.Join(", ", close) + ".";
        }

        return new RunwayChoice
        {
            Runway = best.Runway,
            Reason = reason,
            Alternatives = ranked.Skip(1).Select(x => x.Runway.Ident).ToList()
        };
    }

    public static RunwayEnd MatchLanding(AirportLayout airport, double latitude, double longitude, double headingTrueDeg)
    {
        var candidates = airport.Runways.Where(r => !r.Closed).ToList();
        if (candidates.Count == 0) candidates = airport.Runways.ToList();
        if (candidates.Count == 0)
            throw new InvalidOperationException($"No runway is available at {airport.Ident}.");

        return candidates
            .Select(runway =>
            {
                var along = AlongTrackFt(latitude, longitude, runway);
                var cross = Math.Abs(CrossTrackFt(latitude, longitude, runway));
                var headingError = Math.Abs(Geo.HeadingDelta(runway.HeadingTrueDeg, headingTrueDeg));
                var onStrip = along >= -400 && along <= runway.LengthFt + 400 && cross <= Math.Max(runway.WidthFt, 80);
                var score = cross + Math.Abs(along < 0 ? along : Math.Max(0, along - runway.LengthFt)) + headingError * 8;
                if (!onStrip) score += 5000;
                if (!runway.LandingAllowed) score += 200;
                return new { Runway = runway, Score = score };
            })
            .OrderBy(item => item.Score)
            .First()
            .Runway;
    }

    public static double AlongTrackFt(double latitude, double longitude, RunwayEnd runway)
    {
        var distNm = Geo.DistanceNm(runway.Latitude, runway.Longitude, latitude, longitude);
        var bearing = Bearing(runway.Latitude, runway.Longitude, latitude, longitude);
        var relative = Geo.HeadingDelta(runway.HeadingTrueDeg, bearing) * Math.PI / 180.0;
        return distNm * Geo.FeetPerNauticalMile * Math.Cos(relative);
    }

    public static double CrossTrackFt(double latitude, double longitude, RunwayEnd runway)
    {
        var distNm = Geo.DistanceNm(runway.Latitude, runway.Longitude, latitude, longitude);
        var bearing = Bearing(runway.Latitude, runway.Longitude, latitude, longitude);
        var relative = Geo.HeadingDelta(runway.HeadingTrueDeg, bearing) * Math.PI / 180.0;
        return distNm * Geo.FeetPerNauticalMile * Math.Sin(relative);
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

    public static string NormalizeIdent(string? ident)
    {
        if (string.IsNullOrWhiteSpace(ident)) return "";
        var text = ident.Trim().ToUpperInvariant().Replace("RWY", "").Replace(" ", "");
        if (text.Length >= 1 && char.IsDigit(text[0]) && text.Length > 1 && char.IsDigit(text[1]) == false && text[0] != '0')
        {
            text = "0" + text;
        }
        return text;
    }
}
