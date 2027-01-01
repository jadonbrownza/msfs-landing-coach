using System.Globalization;
using System.Text.Json;
using MsfsLandingCoach.Core;

namespace MsfsLandingCoach;

internal static class MetarClient
{
    private static readonly HttpClient Http = CreateClient();

    public static async Task<MetarReport?> FetchAsync(string ident, double latitude, double longitude)
    {
        var station = await FetchStationAsync(ident).ConfigureAwait(false);
        if (station != null) return station;
        return await FetchNearestAsync(latitude, longitude).ConfigureAwait(false);
    }

    private static async Task<MetarReport?> FetchStationAsync(string ident)
    {
        if (string.IsNullOrWhiteSpace(ident)) return null;
        var url = "https://aviationweather.gov/api/data/metar?ids=" + Uri.EscapeDataString(ident.Trim().ToUpperInvariant()) + "&format=json";
        return First(await ReadAsync(url).ConfigureAwait(false));
    }

    private static async Task<MetarReport?> FetchNearestAsync(double latitude, double longitude)
    {
        var minLat = (latitude - 1.2).ToString("0.###", CultureInfo.InvariantCulture);
        var maxLat = (latitude + 1.2).ToString("0.###", CultureInfo.InvariantCulture);
        var minLon = (longitude - 1.2).ToString("0.###", CultureInfo.InvariantCulture);
        var maxLon = (longitude + 1.2).ToString("0.###", CultureInfo.InvariantCulture);
        var url = $"https://aviationweather.gov/api/data/metar?format=json&bbox={minLat},{minLon},{maxLat},{maxLon}";
        var reports = await ReadAsync(url).ConfigureAwait(false);
        return reports
            .Select(item => (Report: item, Distance: Geo.DistanceNm(latitude, longitude, item.Latitude, item.Longitude)))
            .OrderBy(item => item.Distance)
            .Select(item => item.Report.Metar)
            .FirstOrDefault();
    }

    private static async Task<List<StationMetar>> ReadAsync(string url)
    {
        try
        {
            using var response = await Http.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return [];
            await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
            var list = new List<StationMetar>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var raw = item.TryGetProperty("rawOb", out var rawOb) ? rawOb.GetString() : null;
                var parsed = MetarReport.Parse(raw);
                if (parsed == null) continue;
                if (item.TryGetProperty("fltCat", out var cat)) parsed.FlightCategory = cat.GetString() ?? "";
                if (item.TryGetProperty("icaoId", out var icao) && !string.IsNullOrWhiteSpace(icao.GetString()))
                    parsed.Station = icao.GetString()!;
                list.Add(new StationMetar(
                    parsed,
                    item.TryGetProperty("lat", out var lat) ? lat.GetDouble() : 0,
                    item.TryGetProperty("lon", out var lon) ? lon.GetDouble() : 0));
            }
            return list;
        }
        catch
        {
            return [];
        }
    }

    private static MetarReport? First(List<StationMetar> reports) => reports.FirstOrDefault()?.Metar;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MsfsLandingCoach/1.0");
        return client;
    }

    private sealed record StationMetar(MetarReport Metar, double Latitude, double Longitude);
}
