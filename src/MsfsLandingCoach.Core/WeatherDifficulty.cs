namespace MsfsLandingCoach.Core;

public static class WeatherDifficulty
{
    public const string Caution = "caution";
    public const string Danger = "danger";

    public static string Wind(double windKt, double gustKt, bool variable)
    {
        var gust = Math.Max(gustKt, windKt);
        var spread = Math.Max(0, gust - windKt);
        if (windKt >= 25 || gust >= 30 || spread >= 15) return Danger;
        if (windKt >= 15 || gust >= 20 || spread >= 10 || variable) return Caution;
        return "";
    }

    public static string RunwayWind(double headwindKt, double crosswindKt, AircraftProfile? aircraft)
    {
        var cross = Math.Abs(crosswindKt);
        var (crossCaution, crossDanger) = CrosswindLimits(aircraft);
        if (cross >= crossDanger || headwindKt <= -10 || headwindKt >= 30) return Danger;
        if (cross >= crossCaution || headwindKt <= -3 || headwindKt >= 20) return Caution;
        return "";
    }

    public static string Visibility(double visibilityM)
    {
        if (visibilityM <= 0) return "";
        if (visibilityM < 1500) return Danger;
        if (visibilityM < 5000) return Caution;
        return "";
    }

    public static string Weather(string? weatherText)
    {
        var text = weatherText ?? "";
        if (string.IsNullOrWhiteSpace(text) || text.Equals("None", StringComparison.OrdinalIgnoreCase) || text.Equals("none", StringComparison.OrdinalIgnoreCase))
            return "";
        if (HasAny(text, "TS", "FZ", "GR", "GS", "SN", "FC", "SQ", "SS", "DS", "FG", "+RA", "+SN", "+SH", "+DZ", "PL"))
            return Danger;
        if (HasAny(text, "RA", "DZ", "BR", "HZ", "SH", "FG", "FU", "DU", "SA", "VA", "PY"))
            return Caution;
        return Caution;
    }

    public static string Clouds(double cloudBaseFt, string? cloudText)
    {
        var text = cloudText ?? "";
        if (text is "CAVOK" or "Clear" or "No significant cloud" or "Not reported" or "")
        {
            if (cloudBaseFt <= 0) return "";
        }
        if (cloudBaseFt > 0 && cloudBaseFt < 1000) return Danger;
        if (cloudBaseFt > 0 && cloudBaseFt < 3000) return Caution;
        if (text.Contains("Vertical visibility", StringComparison.OrdinalIgnoreCase)) return Danger;
        return "";
    }

    public static string FlightCategory(string? category)
    {
        var value = (category ?? "").Trim().ToUpperInvariant();
        if (value is "IFR" or "LIFR") return Danger;
        if (value is "MVFR") return Caution;
        return "";
    }

    public static string Temperature(double? temperatureC, double? dewpointC, string weatherLevel, string visibilityLevel)
    {
        if (temperatureC == null) return "";
        if (temperatureC <= 0 && (weatherLevel != "" || visibilityLevel != "")) return Danger;
        if (temperatureC <= 3 && dewpointC != null && temperatureC - dewpointC <= 2) return Caution;
        return "";
    }

    public static string Worst(params string[] levels)
    {
        if (levels.Any(level => level == Danger)) return Danger;
        if (levels.Any(level => level == Caution)) return Caution;
        return "";
    }

    public static string Label(string level) => level switch
    {
        Danger => "Difficult landing",
        Caution => "Caution",
        _ => ""
    };

    public static (double Caution, double Danger) CrosswindLimits(AircraftProfile? aircraft)
    {
        var speed = aircraft?.ApproachSpeedKt ?? 65;
        if (speed >= 120) return (20, 30);
        if (speed >= 90) return (15, 22);
        return (10, 15);
    }

    private static bool HasAny(string text, params string[] tokens)
    {
        return tokens.Any(token => text.Contains(token, StringComparison.OrdinalIgnoreCase));
    }
}
