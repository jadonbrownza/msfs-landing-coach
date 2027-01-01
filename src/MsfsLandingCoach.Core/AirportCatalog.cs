using System.Globalization;

namespace MsfsLandingCoach.Core;

public static class AirportCatalog
{
    public static List<CatalogAirport> Load(string csvPath)
    {
        var airports = new List<CatalogAirport>();
        foreach (var line in File.ReadLines(csvPath).Skip(1))
        {
            var parts = Split(line);
            var modern = parts.Length >= 11;
            if (!modern && parts.Length < 9) continue;
            var latIndex = modern ? 7 : 5;
            var lonIndex = modern ? 8 : 6;
            var elevIndex = modern ? 9 : 7;
            var runwayIndex = modern ? 10 : 8;
            if (!double.TryParse(parts[latIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)) continue;
            if (!double.TryParse(parts[lonIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)) continue;
            double.TryParse(parts[elevIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out var elev);
            double.TryParse(parts[runwayIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out var runway);
            var country = modern ? parts[5] : parts[3];
            airports.Add(new CatalogAirport
            {
                Ident = parts[0],
                Name = parts[1],
                Municipality = modern ? parts[2] : "",
                Iata = modern ? parts[3] : "",
                Continent = modern ? parts[4] : parts[2],
                Country = country,
                CountryName = CountryNames.Name(country),
                Region = modern && parts.Length >= 12 ? parts[11] : "",
                RegionName = modern && parts.Length >= 13 ? parts[12] : "",
                Size = modern ? parts[6] : parts[4],
                Latitude = lat,
                Longitude = lon,
                ElevationFt = elev,
                LongestRunwayFt = runway
            });
        }
        return airports;
    }

    public static List<CatalogAirport> Filter(IEnumerable<CatalogAirport> airports, AirportFilter filter)
    {
        return airports.Where(a =>
        {
            if (!string.IsNullOrWhiteSpace(filter.Continent) && !a.Continent.Equals(filter.Continent, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrWhiteSpace(filter.Country) && !a.Country.Equals(filter.Country, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!SizeMatches(a.Size, filter.Size))
                return false;
            if (!DaylightMatches(a, filter))
                return false;
            if (filter.MinRunwayFt > 0 && a.LongestRunwayFt > 0 && a.LongestRunwayFt < filter.MinRunwayFt)
                return false;
            return a.Ident.Length >= 3;
        }).ToList();
    }

    public static CatalogAirport? PickRandom(IReadOnlyList<CatalogAirport> airports, Random random, string? avoidIdent = null)
    {
        var pool = airports.Where(a => !string.Equals(a.Ident, avoidIdent, StringComparison.OrdinalIgnoreCase)).ToList();
        if (pool.Count == 0) pool = airports.ToList();
        if (pool.Count == 0) return null;
        return pool[random.Next(pool.Count)];
    }

    public static List<CatalogAirport> Search(IEnumerable<CatalogAirport> airports, string query, int limit = 8)
    {
        var text = query.Trim();
        if (text.Length < 2) return new List<CatalogAirport>();
        return airports
            .Select(airport => (Airport: airport, Score: RankedScore(airport, text)))
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => SizeRank(item.Airport.Size))
            .ThenByDescending(item => item.Airport.LongestRunwayFt)
            .Take(limit)
            .Select(item => item.Airport)
            .ToList();
    }

    public static bool ScoreAllowsNext(int score, int minimum, int maximum)
    {
        return score >= minimum && score <= maximum;
    }

    private static int RankedScore(CatalogAirport airport, string query)
    {
        var score = MatchScore(airport, query);
        if (score == 0) return 0;
        score += SizeRank(airport.Size) * 6;
        if (airport.LongestRunwayFt >= 5000) score += 4;
        return score;
    }

    private static int MatchScore(CatalogAirport airport, string query)
    {
        if (airport.Ident.Equals(query, StringComparison.OrdinalIgnoreCase)) return 100;
        if (!string.IsNullOrWhiteSpace(airport.Iata) && airport.Iata.Equals(query, StringComparison.OrdinalIgnoreCase)) return 96;
        if (airport.Ident.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 84;
        if (!string.IsNullOrWhiteSpace(airport.Iata) && airport.Iata.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 80;
        if (airport.Municipality.Equals(query, StringComparison.OrdinalIgnoreCase)) return 78;
        if (WordEquals(airport.Municipality, query)) return 76;
        if (airport.Name.Equals(query, StringComparison.OrdinalIgnoreCase)) return 74;
        if (WordEquals(airport.Name, query)) return 70;
        if (airport.Municipality.StartsWith(query, StringComparison.OrdinalIgnoreCase) || WordStartsWith(airport.Municipality, query)) return 64;
        if (airport.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) || WordStartsWith(airport.Name, query)) return 58;
        if (airport.Municipality.Contains(query, StringComparison.OrdinalIgnoreCase)) return 48;
        if (airport.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) return 40;
        if (airport.CountryName.Equals(query, StringComparison.OrdinalIgnoreCase) || airport.Country.Equals(query, StringComparison.OrdinalIgnoreCase)) return 24;
        if (airport.CountryName.Contains(query, StringComparison.OrdinalIgnoreCase)) return 16;
        if (!string.IsNullOrWhiteSpace(airport.RegionName) && airport.RegionName.Equals(query, StringComparison.OrdinalIgnoreCase)) return 20;
        if (!string.IsNullOrWhiteSpace(airport.RegionName) && airport.RegionName.Contains(query, StringComparison.OrdinalIgnoreCase)) return 12;
        return 0;
    }

    private static bool WordEquals(string text, string query)
    {
        return Words(text).Any(word => word.Equals(query, StringComparison.OrdinalIgnoreCase));
    }

    private static bool WordStartsWith(string text, string query)
    {
        return Words(text).Any(word => word.StartsWith(query, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> Words(string text)
    {
        return text.Split(new[] { ' ', '-', '.', ',', '/', '\'' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool DaylightMatches(CatalogAirport airport, AirportFilter filter)
    {
        if (string.IsNullOrWhiteSpace(filter.Daylight) || filter.Daylight.StartsWith("always-", StringComparison.OrdinalIgnoreCase)) return true;
        var day = SolarClock.IsDay(airport.Latitude, airport.Longitude, filter.UtcNow);
        if (filter.Daylight.Equals("day", StringComparison.OrdinalIgnoreCase)) return day;
        if (filter.Daylight.Equals("night", StringComparison.OrdinalIgnoreCase)) return !day;
        return true;
    }

    private static bool SizeMatches(string airportSize, string? filterSize)
    {
        if (string.IsNullOrWhiteSpace(filterSize)) return true;
        return filterSize
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(size => airportSize.Equals(size, StringComparison.OrdinalIgnoreCase));
    }

    private static int SizeRank(string size) => size switch
    {
        "international" => 3,
        "regional" => 2,
        _ => 1
    };

    private static string[] Split(string line)
    {
        var values = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        foreach (var ch in line)
        {
            if (ch == '"')
            {
                quoted = !quoted;
                continue;
            }
            if (ch == ',' && !quoted)
            {
                values.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(ch);
        }
        values.Add(current.ToString());
        return values.ToArray();
    }
}
