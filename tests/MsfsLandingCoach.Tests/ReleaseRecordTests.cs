using MsfsLandingCoach.Core;
using Xunit;

namespace MsfsLandingCoach.Tests;

public class ReleaseRecordTests
{
    [Fact]
    public void FamilyKeyUsesTheSameGroupsAsScoringProfiles()
    {
        Assert.Equal("cessna-172", AircraftFamily.FromTitle("Cessna 172 Skyhawk G1000"));
        Assert.Equal("cessna-152", AircraftProfiles.FamilyKey("Cessna 152"));
        Assert.Equal("light-single", AircraftProfiles.FamilyKey("Beechcraft Bonanza G36"));
        Assert.Equal("jet-airliner", AircraftProfiles.FamilyKey("Boeing 737-800"));
        Assert.StartsWith("other-", AircraftProfiles.FamilyKey("TBM 930"));
        Assert.Equal(AircraftProfiles.FamilyKey("TBM 930"), AircraftProfiles.FamilyKey("TBM 930"));
    }

    [Fact]
    public void LandingRecordRoundTripRescoresToTheSameScore()
    {
        var runway = new RunwayEnd { Ident = "03L", HeadingTrueDeg = 30, Latitude = -26.15, Longitude = 28.23, LengthFt = 14000, WidthFt = 200, ElevationFt = 5558, LandingAllowed = true };
        var samples = Samples(runway);
        var weather = new WeatherSnapshot { WindDirectionTrueDeg = 30, WindKt = 3 };
        var profile = AircraftProfiles.ForTitle("Cessna 172", 48, 2500);
        var score = LandingScorer.Score(samples, runway, weather, profile);
        var record = new LandingRecord
        {
            Samples = samples,
            Runway = runway,
            Weather = weather,
            Profile = profile,
            ClaimedScore = score.Score,
            ClaimedGrade = score.Grade,
            AirportIdent = "FAOR",
            RunwayIdent = "03L",
            AircraftTitle = "Cessna 172",
            AircraftFamily = AircraftFamily.FromTitle("Cessna 172"),
            AppVersion = "1.0.0",
            ScorerVersion = LandingRecord.CurrentScorerVersion
        };

        var restored = LandingRecord.FromJson(record.ToJson());
        Assert.Equal(score.Score, restored.Rescore().Score);
        var gzip = record.ToGzip();
        var fromGzip = LandingRecord.FromGzip(gzip);
        Assert.Equal(score.Score, fromGzip.Rescore().Score);
        Assert.False(string.IsNullOrWhiteSpace(LandingRecord.Sha256Hex(gzip)));
        Assert.True(fromGzip.CanSubmit);
    }

    [Fact]
    public void CallsignMustBeThreeToTwentyFourCharacters()
    {
        Assert.False(CallsignRules.TryNormalize("ab", out _, out _));
        Assert.True(CallsignRules.TryNormalize("FAOR-1", out var normalized, out _));
        Assert.Equal("FAOR-1", normalized);
        Assert.Equal("faor-1", CallsignRules.NormalizeKey("FAOR-1"));
        Assert.False(CallsignRules.TryNormalize(new string('a', 25), out _, out _));
    }

    private static List<FlightSample> Samples(RunwayEnd runway)
    {
        var samples = new List<FlightSample>();
        for (var i = 0; i < 40; i++)
        {
            var distance = 2.0 - i * 0.04;
            var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg + 180, Math.Max(distance, 0.02));
            var agl = Geo.GlidepathHeightFt(Math.Max(distance, 0.02));
            samples.Add(new FlightSample
            {
                TimeSeconds = i,
                Latitude = lat,
                Longitude = lon,
                AltitudeAglFt = agl,
                AltitudeMslFt = runway.ElevationFt + agl,
                IndicatedAirspeedKt = 65,
                VerticalSpeedFpm = -350,
                PitchDeg = 4,
                HeadingTrueDeg = runway.HeadingTrueDeg,
                GForce = 1,
                FlapsPercent = 100
            });
        }
        samples.Add(new FlightSample
        {
            TimeSeconds = 41,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            AltitudeMslFt = runway.ElevationFt,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -120,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.2,
            FlapsPercent = 100,
            OnGround = true
        });
        return samples;
    }
}
