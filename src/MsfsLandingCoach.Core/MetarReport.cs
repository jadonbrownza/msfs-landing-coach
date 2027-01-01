using System.Globalization;
using System.Text.RegularExpressions;

namespace MsfsLandingCoach.Core;

public sealed class MetarReport
{
    public string Station { get; set; } = "";
    public string Raw { get; set; } = "";
    public string ObservedUtc { get; set; } = "";
    public double? WindDirectionTrueDeg { get; set; }
    public bool WindVariable { get; set; }
    public double WindKt { get; set; }
    public double GustKt { get; set; }
    public double VisibilityM { get; set; }
    public string VisibilityText { get; set; } = "";
    public string WeatherText { get; set; } = "";
    public string CloudText { get; set; } = "";
    public double CloudBaseFt { get; set; }
    public double? TemperatureC { get; set; }
    public double? DewpointC { get; set; }
    public double? QnhMb { get; set; }
    public string FlightCategory { get; set; } = "";
    public string Source { get; set; } = "METAR";

    public WeatherSnapshot ToWeather() => new()
    {
        WindDirectionTrueDeg = WindDirectionTrueDeg ?? 0,
        WindKt = WindKt,
        GustKt = GustKt > 0 ? GustKt : WindKt,
        VisibilityM = VisibilityM,
        TemperatureC = TemperatureC ?? 0,
        QnhMb = QnhMb ?? 0,
        Precipitation = string.IsNullOrWhiteSpace(WeatherText) || WeatherText == "None" ? "none" : WeatherText,
        CloudBaseFt = CloudBaseFt
    };

    public static MetarReport? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = Regex.Replace(raw.Trim(), @"\s+", " ");
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return null;

        var index = 0;
        if (tokens[index] is "METAR" or "SPECI") index++;
        if (index >= tokens.Length) return null;

        var report = new MetarReport { Raw = text, Station = tokens[index++] };
        if (index < tokens.Length && Regex.IsMatch(tokens[index], @"^\d{6}Z$"))
        {
            report.ObservedUtc = tokens[index++];
        }

        for (; index < tokens.Length; index++)
        {
            var token = tokens[index];
            if (token is "AUTO" or "COR") continue;
            if (token is "NOSIG" or "NIL" or "RMK" or "TEMPO" or "BECMG" || token.StartsWith("PROB", StringComparison.Ordinal)) break;
            if (token == "CAVOK")
            {
                report.VisibilityM = 10000;
                report.VisibilityText = "CAVOK, 10 km or more";
                report.CloudText = "CAVOK";
                continue;
            }

            var wind = Regex.Match(token, @"^(VRB|\d{3})(\d{2,3})(G(\d{2,3}))?(KT|MPS)$");
            if (wind.Success)
            {
                report.WindVariable = wind.Groups[1].Value == "VRB";
                if (!report.WindVariable) report.WindDirectionTrueDeg = double.Parse(wind.Groups[1].Value, CultureInfo.InvariantCulture);
                var speed = double.Parse(wind.Groups[2].Value, CultureInfo.InvariantCulture);
                var gust = wind.Groups[4].Success ? double.Parse(wind.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
                if (wind.Groups[5].Value == "MPS")
                {
                    speed *= 1.94384;
                    gust *= 1.94384;
                }
                report.WindKt = speed;
                report.GustKt = gust;
                continue;
            }

            if (Regex.IsMatch(token, @"^\d{3}V\d{3}$")) continue;

            if (TryVisibility(token, report)) continue;
            if (TryCloud(token, report)) continue;
            if (TryTemp(token, report)) continue;
            if (TryPressure(token, report)) continue;
            if (IsWeather(token))
            {
                report.WeatherText = string.IsNullOrWhiteSpace(report.WeatherText) ? token : report.WeatherText + " " + token;
            }
        }

        if (string.IsNullOrWhiteSpace(report.VisibilityText)) report.VisibilityText = "Not reported";
        if (string.IsNullOrWhiteSpace(report.CloudText)) report.CloudText = "Not reported";
        if (string.IsNullOrWhiteSpace(report.WeatherText)) report.WeatherText = "None";
        return report;
    }

    public string WindText()
    {
        if (WindKt < 0.5) return "Calm";
        var from = WindVariable || WindDirectionTrueDeg == null ? "variable" : $"{WindDirectionTrueDeg:000}°";
        var gust = GustKt > WindKt + 0.4 ? $", gusting {GustKt:0} kt" : "";
        return $"{from} at {WindKt:0} kt{gust}";
    }

    public string TemperatureText()
    {
        if (TemperatureC == null && DewpointC == null) return "Not reported";
        if (DewpointC == null) return $"{TemperatureC:0}°C";
        if (TemperatureC == null) return $"Dewpoint {DewpointC:0}°C";
        return $"{TemperatureC:0}°C, dewpoint {DewpointC:0}°C";
    }

    public string PressureText() => QnhMb == null ? "Not reported" : $"{QnhMb:0} hPa";

    private static bool TryVisibility(string token, MetarReport report)
    {
        if (token.EndsWith("SM", StringComparison.Ordinal))
        {
            var number = token[..^2].Replace("P", "").Replace("M", "");
            if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var miles)) return false;
            report.VisibilityM = miles * 1609.344;
            report.VisibilityText = token.StartsWith('P') ? $"More than {miles:0.##} SM" : $"{miles:0.##} SM";
            return true;
        }

        var metersToken = Regex.Match(token, @"^(\d{4})(?:NDV|[NSEW]{1,2})?$");
        if (metersToken.Success)
        {
            var meters = int.Parse(metersToken.Groups[1].Value, CultureInfo.InvariantCulture);
            report.VisibilityM = meters >= 9999 ? 10000 : meters;
            report.VisibilityText = meters >= 9999 ? "10 km or more" : meters >= 1000 ? $"{meters / 1000.0:0.#} km" : $"{meters} m";
            return true;
        }

        return false;
    }

    private static bool TryCloud(string token, MetarReport report)
    {
        if (token is "SKC" or "CLR" or "NSC" or "NCD")
        {
            report.CloudText = token switch
            {
                "SKC" or "CLR" => "Clear",
                _ => "No significant cloud"
            };
            return true;
        }

        var match = Regex.Match(token, @"^(FEW|SCT|BKN|OVC|VV)(\d{3})");
        if (!match.Success) return false;
        var cover = match.Groups[1].Value switch
        {
            "FEW" => "Few",
            "SCT" => "Scattered",
            "BKN" => "Broken",
            "OVC" => "Overcast",
            _ => "Vertical visibility"
        };
        var feet = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) * 100;
        var piece = $"{cover} at {feet} ft";
        report.CloudText = report.CloudText is "" or "CAVOK" or "Not reported" ? piece : report.CloudText + ", " + piece;
        if (match.Groups[1].Value is "BKN" or "OVC" or "VV")
        {
            if (report.CloudBaseFt <= 0 || feet < report.CloudBaseFt) report.CloudBaseFt = feet;
        }
        return true;
    }

    private static bool TryTemp(string token, MetarReport report)
    {
        var match = Regex.Match(token, @"^(M?\d{2})/(M?\d{2})$");
        if (!match.Success) return false;
        report.TemperatureC = ParseTemp(match.Groups[1].Value);
        report.DewpointC = ParseTemp(match.Groups[2].Value);
        return true;
    }

    private static bool TryPressure(string token, MetarReport report)
    {
        if (Regex.IsMatch(token, @"^Q\d{4}$"))
        {
            report.QnhMb = int.Parse(token[1..], CultureInfo.InvariantCulture);
            return true;
        }
        if (Regex.IsMatch(token, @"^A\d{4}$"))
        {
            report.QnhMb = int.Parse(token[1..], CultureInfo.InvariantCulture) * 0.3386389;
            return true;
        }
        return false;
    }

    private static bool IsWeather(string token) =>
        Regex.IsMatch(token, @"^(\+|-|VC)?(MI|BC|PR|DR|BL|SH|TS|FZ)?(DZ|RA|SN|SG|IC|PL|GR|GS|UP|BR|FG|FU|VA|DU|SA|HZ|PY|PO|SQ|FC|SS|DS)+$");

    private static double ParseTemp(string text) =>
        text.StartsWith('M') ? -double.Parse(text[1..], CultureInfo.InvariantCulture) : double.Parse(text, CultureInfo.InvariantCulture);
}
