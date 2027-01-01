using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MsfsLandingCoach.Core;

public sealed class LandingRecord
{
    public const int CurrentSchema = 1;
    public const string CurrentScorerVersion = "1.0.0";

    public int RecordSchema { get; set; } = CurrentSchema;
    public List<FlightSample> Samples { get; set; } = new();
    public AirportLayout? Airport { get; set; }
    public RunwayEnd Runway { get; set; } = new();
    public WeatherSnapshot Weather { get; set; } = new();
    public AircraftProfile Profile { get; set; } = new();
    public ApproachSetup? Setup { get; set; }
    public string? CrashSummary { get; set; }
    public int ClaimedScore { get; set; }
    public string ClaimedGrade { get; set; } = "";
    public string AppVersion { get; set; } = "";
    public string ScorerVersion { get; set; } = CurrentScorerVersion;
    public string TouchdownUtc { get; set; } = "";
    public string AirportIdent { get; set; } = "";
    public string RunwayIdent { get; set; } = "";
    public string AircraftTitle { get; set; } = "";
    public string AircraftFamily { get; set; } = "";
    public bool CoachStarted { get; set; }
    public bool FreeFlight { get; set; }
    public bool Crash { get; set; }
    public LandingReport? Report { get; set; }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static LandingRecord FromJson(string json) =>
        JsonSerializer.Deserialize<LandingRecord>(json, JsonOptions)
        ?? throw new InvalidOperationException("The landing record JSON was empty.");

    public byte[] ToGzip()
    {
        var json = Encoding.UTF8.GetBytes(ToJson());
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            gzip.Write(json, 0, json.Length);
        }
        return output.ToArray();
    }

    public static LandingRecord FromGzip(byte[] gzipBytes)
    {
        using var input = new MemoryStream(gzipBytes);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return FromJson(reader.ReadToEnd());
    }

    public static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public LandingScore Rescore()
    {
        if (Samples.Count == 0)
        {
            throw new InvalidOperationException("This landing record has no samples to re-score.");
        }

        return LandingScorer.Score(Samples, Runway, Weather, Profile, CrashSummary, Setup);
    }

    public bool CanSubmit => RecordSchema >= 1 && Samples.Count > 0 && !string.IsNullOrWhiteSpace(AirportIdent);
}
