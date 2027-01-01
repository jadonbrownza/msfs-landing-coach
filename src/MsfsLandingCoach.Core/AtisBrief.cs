namespace MsfsLandingCoach.Core;

public sealed class AtisBrief
{
    public string Station { get; set; } = "";
    public string Raw { get; set; } = "";
    public string Observed { get; set; } = "";
    public string Wind { get; set; } = "";
    public string Visibility { get; set; } = "";
    public string Weather { get; set; } = "";
    public string Clouds { get; set; } = "";
    public string Temperature { get; set; } = "";
    public string Pressure { get; set; } = "";
    public string FlightCategory { get; set; } = "";
    public string Runway { get; set; } = "";
    public string RunwayWind { get; set; } = "";
    public string RunwayReason { get; set; } = "";
    public string Source { get; set; } = "";
    public string Note { get; set; } = "";
    public string WindLevel { get; set; } = "";
    public string VisibilityLevel { get; set; } = "";
    public string WeatherLevel { get; set; } = "";
    public string CloudsLevel { get; set; } = "";
    public string TemperatureLevel { get; set; } = "";
    public string FlightCategoryLevel { get; set; } = "";
    public string RunwayWindLevel { get; set; } = "";
    public string Difficulty { get; set; } = "";
    public string DifficultyLabel { get; set; } = "";

    public static AtisBrief Build(string airportIdent, MetarReport? metar, RunwayEnd? runway, string? runwayReason, WeatherSnapshot? weather, AircraftProfile? aircraft = null)
    {
        var brief = new AtisBrief
        {
            Station = metar?.Station ?? airportIdent,
            Raw = metar?.Raw ?? "",
            Observed = FormatObserved(metar?.ObservedUtc),
            Wind = metar?.WindText() ?? WindFromWeather(weather),
            Visibility = metar?.VisibilityText ?? VisibilityFromWeather(weather),
            Weather = metar?.WeatherText ?? (weather == null || weather.Precipitation == "none" ? "None" : weather.Precipitation),
            Clouds = metar?.CloudText ?? "Not reported",
            Temperature = metar?.TemperatureText() ?? (weather == null ? "Not reported" : $"{weather.TemperatureC:0}°C"),
            Pressure = metar?.PressureText() ?? (weather?.QnhMb > 0 ? $"{weather.QnhMb:0} hPa" : "Not reported"),
            FlightCategory = metar?.FlightCategory ?? "",
            Runway = runway?.Ident ?? "",
            RunwayReason = runwayReason ?? "",
            Source = metar != null ? "Live METAR" : weather != null ? "Simulator weather" : "",
            Note = metar == null ? "No METAR was available for this airport." : ""
        };

        var displayedWind = metar != null
            ? new WeatherSnapshot { WindDirectionTrueDeg = metar.WindDirectionTrueDeg ?? 0, WindKt = metar.WindKt, GustKt = metar.GustKt > 0 ? metar.GustKt : metar.WindKt }
            : weather;
        brief.WindLevel = displayedWind == null ? "" : WeatherDifficulty.Wind(displayedWind.WindKt, displayedWind.GustKt, metar?.WindVariable == true);
        brief.VisibilityLevel = WeatherDifficulty.Visibility(metar?.VisibilityM ?? weather?.VisibilityM ?? 0);
        brief.WeatherLevel = WeatherDifficulty.Weather(brief.Weather);
        brief.CloudsLevel = WeatherDifficulty.Clouds(metar?.CloudBaseFt ?? weather?.CloudBaseFt ?? 0, brief.Clouds);
        brief.FlightCategoryLevel = WeatherDifficulty.FlightCategory(brief.FlightCategory);
        brief.TemperatureLevel = WeatherDifficulty.Temperature(metar?.TemperatureC ?? weather?.TemperatureC, metar?.DewpointC, brief.WeatherLevel, brief.VisibilityLevel);

        var wind = weather ?? metar?.ToWeather();
        if (runway != null && wind != null)
        {
            var speed = wind.GustKt > wind.WindKt ? wind.GustKt : wind.WindKt;
            var (head, cross) = Geo.WindComponents(runway.HeadingTrueDeg, wind.WindDirectionTrueDeg, speed);
            brief.RunwayWind = RunwayWindText(head, cross);
            brief.RunwayWindLevel = WeatherDifficulty.RunwayWind(head, cross, aircraft);
        }

        brief.Difficulty = WeatherDifficulty.Worst(
            brief.WindLevel, brief.VisibilityLevel, brief.WeatherLevel, brief.CloudsLevel,
            brief.TemperatureLevel, brief.FlightCategoryLevel, brief.RunwayWindLevel);
        brief.DifficultyLabel = WeatherDifficulty.Label(brief.Difficulty);
        return brief;
    }

    private static string RunwayWindText(double headwindKt, double crosswindKt)
    {
        var along = headwindKt >= 0
            ? $"Headwind {headwindKt:0.0} kt"
            : $"Tailwind {Math.Abs(headwindKt):0.0} kt";
        if (Math.Abs(crosswindKt) < 0.5) return along + ", crosswind calm";
        var side = crosswindKt > 0 ? "right" : "left";
        return $"{along}, crosswind {Math.Abs(crosswindKt):0.0} kt from the {side}";
    }

    private static string WindFromWeather(WeatherSnapshot? weather)
    {
        if (weather == null) return "Not reported";
        if (weather.WindKt < 0.5) return "Calm";
        return $"{weather.WindDirectionTrueDeg:000}° at {weather.WindKt:0} kt";
    }

    private static string VisibilityFromWeather(WeatherSnapshot? weather)
    {
        if (weather == null || weather.VisibilityM <= 0) return "Not reported";
        return weather.VisibilityM >= 10000 ? "10 km or more" : weather.VisibilityM >= 1000 ? $"{weather.VisibilityM / 1000.0:0.#} km" : $"{weather.VisibilityM:0} m";
    }

    private static string FormatObserved(string? observed)
    {
        if (string.IsNullOrWhiteSpace(observed) || observed.Length < 7) return "";
        return $"{observed[..2]} {observed[2..4]}:{observed[4..6]} UTC";
    }
}
