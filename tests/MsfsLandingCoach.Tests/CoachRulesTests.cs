using MsfsLandingCoach.Core;
using Xunit;

namespace MsfsLandingCoach.Tests;

public class CoachRulesTests
{
    [Fact]
    public void NegativeBankMeansRightWingDown()
    {
        Assert.Contains("right wing down", Geo.BankText(-6.7));
        Assert.Contains("left wing down", Geo.BankText(1.8));
        Assert.Equal("level", Geo.BankText(0));
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        samples.First(sample => sample.OnGround).BankDeg = -6.7;
        var item = LandingScorer.Score(samples, runway, Calm(), C172()).Items.Single(i => i.Name == "Touchdown bank");
        Assert.Contains("right wing down", item.Measured);
        Assert.Contains("within 5° of level", item.Target);
        Assert.True(item.PointsLost > 0);
    }

    [Fact]
    public void NoseUpTouchdownPitchIsPositive()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        samples.First(sample => sample.OnGround).PitchDeg = 6.4;
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var item = score.Items.Single(i => i.Name == "Touchdown pitch");
        Assert.Contains("nose up", item.Measured);
        Assert.Contains("nose up", item.Target);
        Assert.True(item.PointsLost < 2, item.Measured);
    }

    [Fact]
    public void TouchdownSpeedIsReportedAsIndicatedAirspeed()
    {
        var runway = Faor().Runways[0];
        var score = LandingScorer.Score(ApproachSamples(runway, 0, 0), runway, Calm(), C172());
        var item = score.Items.Single(i => i.Name == "Touchdown speed");
        Assert.Contains("indicated", item.Measured);
        Assert.Contains("indicated", item.Target);
    }

    [Fact]
    public void TouchdownSpeedUsesTheLastAirborneSample()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        samples.First(sample => sample.OnGround).IndicatedAirspeedKt = 46.3;
        samples.Last(sample => sample.OnGround).IndicatedAirspeedKt = 18;
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var item = score.Items.Single(i => i.Name == "Touchdown speed");
        Assert.Contains("65", item.Measured);
        Assert.Contains("indicated", item.Measured);
        Assert.DoesNotContain("46", item.Measured);
        Assert.DoesNotContain("18", item.Measured);
    }

    [Fact]
    public void Cessna172LandingFlapsAreFullThirtyDegrees()
    {
        var aircraft = C172();
        Assert.Equal(30, aircraft.LandingFlapsDeg);
        Assert.Equal("flaps 30° full", aircraft.LandingFlapsTarget);
        Assert.Equal("flaps 20°", aircraft.FormatFlaps(67));
        Assert.Equal("flaps 0°", aircraft.FormatFlaps(0));
        Assert.Contains("30°", aircraft.LandingFlapsNote);
    }

    [Fact]
    public void HeightAboveRunwayAddsElevation()
    {
        Assert.Equal(7058, Geo.SeaLevelAltitudeFt(5558, 1500));
    }

    [Fact]
    public void ProperDefaultsUseHeightAboveTheRunway()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.ProperDefaults(airport, runway, C172(), "test");
        Assert.Equal(Math.Round(Geo.GlidepathHeightFt(6)), setup.HeightAboveRunwayFt);
        Assert.Equal(Math.Round(runway.ElevationFt + setup.HeightAboveRunwayFt), setup.SeaLevelAltitudeFt);
        Assert.True(setup.SeaLevelAltitudeFt > 7000);
    }

    [Fact]
    public void LeftAndRightDownwindStartOnOppositeSides()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var left = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left downwind");
        var right = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Right downwind");
        Assert.Equal(Geo.NormalizeHeading(runway.HeadingTrueDeg + 180), left.HeadingTrueDeg);
        Assert.Equal(left.HeadingTrueDeg, right.HeadingTrueDeg);
        Assert.True(left.Path.Count >= 3);
        Assert.NotEqual(left.Latitude, right.Latitude);
        Assert.Contains("left downwind", left.PatternBrief);
        Assert.Contains("right downwind", right.PatternBrief);
        Assert.Equal("Downwind", left.StartLeg);
        Assert.Equal(new[] { "Downwind", "Base", "Final", "Threshold" }, left.PatternPoints.Select(point => point.Label).ToArray());
        var leftBase = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left base");
        Assert.Equal("Base", leftBase.StartLeg);
        Assert.Equal("Base", leftBase.Path[0].Label);
    }

    [Fact]
    public void AtcRunwayWinsWhenItIsUsable()
    {
        var choice = RunwaySelector.Choose(Faor(), Calm(), C172(), "03L");
        Assert.Equal("03L", choice.Runway.Ident);
        Assert.Contains("ATC", choice.Reason);
    }

    [Fact]
    public void WindPicksTheHeadwindRunwayWhenAtcHasNotChosen()
    {
        var weather = new WeatherSnapshot { WindDirectionTrueDeg = 210, WindKt = 12 };
        var choice = RunwaySelector.Choose(Faor(), weather, C172(), null);
        Assert.Equal("21R", choice.Runway.Ident);
    }

    [Fact]
    public void AirportSearchFindsACityName()
    {
        var airports = new[]
        {
            new CatalogAirport { Ident = "FAOR", Name = "O.R. Tambo International Airport", Municipality = "Johannesburg", Iata = "JNB", Country = "ZA", CountryName = "South Africa", Size = "international", LongestRunwayFt = 14000 },
            new CatalogAirport { Ident = "FACT", Name = "Cape Town International Airport", Municipality = "Cape Town", Iata = "CPT", Country = "ZA", CountryName = "South Africa", Size = "international", LongestRunwayFt = 10000 }
        };
        var found = AirportCatalog.Search(airports, "Johannesburg");
        Assert.Equal("FAOR", found[0].Ident);
        Assert.Equal("FACT", AirportCatalog.Search(airports, "Cape Town")[0].Ident);
        Assert.Equal("FAOR", AirportCatalog.Search(airports, "JNB")[0].Ident);
    }

    [Fact]
    public void CatalogSearchFindsJohannesburg()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "airports.csv"));
        var catalog = AirportCatalog.Load(path);
        var found = AirportCatalog.Search(catalog, "Johannesburg");
        Assert.Equal("FAOR", found[0].Ident);
        Assert.Equal("FAOR", AirportCatalog.Search(catalog, "Tambo")[0].Ident);
        Assert.Equal("FACT", AirportCatalog.Search(catalog, "Cape Town")[0].Ident);
        Assert.Contains(AirportCatalog.Search(catalog, "South Africa"), airport => airport.Ident == "FAOR");
        Assert.Equal("South Africa", found[0].CountryName);
        Assert.Equal("Gauteng", found[0].RegionName);
        Assert.Equal("ZA-GT", found[0].Region);
    }

    [Fact]
    public void AirportFilterKeepsCountryAndSize()
    {
        var airports = new[]
        {
            new CatalogAirport { Ident = "FAOR", Continent = "AF", Country = "ZA", Size = "international", LongestRunwayFt = 14000 },
            new CatalogAirport { Ident = "FACT", Continent = "AF", Country = "ZA", Size = "international", LongestRunwayFt = 10000 },
            new CatalogAirport { Ident = "FAGC", Continent = "AF", Country = "ZA", Size = "local", LongestRunwayFt = 4000 },
            new CatalogAirport { Ident = "FAKN", Continent = "AF", Country = "ZA", Size = "regional", LongestRunwayFt = 7000 },
            new CatalogAirport { Ident = "EGLL", Continent = "EU", Country = "GB", Size = "international", LongestRunwayFt = 12000 }
        };
        var filtered = AirportCatalog.Filter(airports, new AirportFilter { Continent = "AF", Country = "ZA", Size = "international", MinRunwayFt = 2500 });
        Assert.Equal(new[] { "FAOR", "FACT" }, filtered.Select(a => a.Ident).ToArray());
        var mixed = AirportCatalog.Filter(airports, new AirportFilter { Size = "international,regional" });
        Assert.DoesNotContain(mixed, airport => airport.Size == "local");
        Assert.Contains(mixed, airport => airport.Ident == "FAOR");
        Assert.Contains(mixed, airport => airport.Ident == "FAKN");
    }

    [Fact]
    public void DaylightFilterKeepsAirportsWhereTheSunIsUp()
    {
        var utc = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
        Assert.False(SolarClock.IsDay(-26.14, 28.24, utc));
        Assert.True(SolarClock.IsDay(34.05, -118.25, utc));

        var airports = new[]
        {
            new CatalogAirport { Ident = "FAOR", Latitude = -26.14, Longitude = 28.24, Size = "international", LongestRunwayFt = 14000 },
            new CatalogAirport { Ident = "KLAX", Latitude = 33.94, Longitude = -118.41, Size = "international", LongestRunwayFt = 12000 }
        };
        var day = AirportCatalog.Filter(airports, new AirportFilter { Daylight = "day", UtcNow = utc });
        var night = AirportCatalog.Filter(airports, new AirportFilter { Daylight = "night", UtcNow = utc });
        Assert.Equal(new[] { "KLAX" }, day.Select(a => a.Ident).ToArray());
        Assert.Equal(new[] { "FAOR" }, night.Select(a => a.Ident).ToArray());
        var always = AirportCatalog.Filter(airports, new AirportFilter { Daylight = "always-day", UtcNow = utc });
        Assert.Equal(2, always.Count);
    }

    [Fact]
    public void AlwaysDayPicksTheBrightestHourAtTheAirport()
    {
        var utc = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
        var day = SolarClock.UtcForForcedDaylight(-26.14, 28.24, utc, true);
        var night = SolarClock.UtcForForcedDaylight(-26.14, 28.24, utc, false);
        Assert.True(SolarClock.IsDay(-26.14, 28.24, day));
        Assert.False(SolarClock.IsDay(-26.14, 28.24, night));
        Assert.True(SolarClock.ElevationDegrees(-26.14, 28.24, day) > SolarClock.ElevationDegrees(-26.14, 28.24, night));
    }

    [Fact]
    public void NextAirportNeedsTheScoreRange()
    {
        Assert.False(AirportCatalog.ScoreAllowsNext(89, 90, 100));
        Assert.True(AirportCatalog.ScoreAllowsNext(90, 90, 100));
        Assert.True(AirportCatalog.ScoreAllowsNext(100, 90, 100));
    }

    [Fact]
    public void CrosswindItselfDoesNotCreateTheCorrectionPenalty()
    {
        var calm = Score(crosswind: false, corrected: true);
        var wind = Score(crosswind: true, corrected: true);
        var calmItem = calm.Items.Single(i => i.Name == "Crosswind correction");
        var windItem = wind.Items.Single(i => i.Name == "Crosswind correction");
        Assert.True(calmItem.PointsLost < 1);
        Assert.True(windItem.PointsLost < 2);
    }

    [Fact]
    public void OffCenterlineLandingGetsTheCentrelineTechnique()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        foreach (var sample in samples.Where(s => !s.OnGround))
        {
            var (lat, lon) = Geo.Destination(sample.Latitude, sample.Longitude, runway.HeadingTrueDeg + 90, 0.02);
            sample.Latitude = lat;
            sample.Longitude = lon;
        }
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var report = new LandingReport { CenterlineFt = 120, IndicatedAirspeedKt = 62 };
        var tips = TechniqueCoach.ForLanding(score, report, C172());
        Assert.Contains(tips, tip => tip.Fault.Contains("centreline"));
        Assert.Contains("rudder", tips.Single(tip => tip.Fault.Contains("centreline")).Technique, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StatsDebriefListsMeasuredValuesWithoutCoaching()
    {
        var score = new LandingScore
        {
            Score = 74,
            Grade = "Fair",
            Summary = "The touchdown was firm.",
            Items = [new ScoreItem { Name = "Touchdown rate", Measured = "-280 fpm", Target = "at or below 120 fpm", PointsLost = 8.4 }]
        };
        var report = new LandingReport
        {
            VerticalSpeedFpm = -280,
            GLoad = 1.42,
            PitchDeg = 4.1,
            BankDeg = 1.2,
            IndicatedAirspeedKt = 64,
            GroundSpeedKt = 61,
            HeadingTrueDeg = 36,
            CrabDeg = 2.4,
            SideslipDeg = 1.1,
            CenterlineFt = 18,
            TouchdownDistanceFt = 1420,
            InTouchdownZone = true,
            BounceCount = 1,
            WindDirectionTrueDeg = 100,
            WindKt = 12,
            HeadwindKt = 6.2,
            CrosswindKt = 9.4
        };
        var text = DebriefWriter.WriteStats(score, report);
        Assert.Contains("Score 74, Fair.", text);
        Assert.Contains("-280 fpm", text);
        Assert.Contains($"crosswind {9.4:0.0} kt", text);
        Assert.Contains($"touchdown rate ({8.4:0.0})", text);
        Assert.DoesNotContain("technique", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("practise", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LandingEndsWhenTheAircraftStops()
    {
        var watch = new LandingWatch();
        var start = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
        watch.Arm();
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start, onGround: false, ground: 70, air: 70)));
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(6), onGround: true, ground: 55, air: 50)));
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(14), onGround: true, ground: 20, air: 18)));
        Assert.True(watch.Recording);
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(16), onGround: true, ground: 0.4, air: 0)));
        Assert.Equal(LandingEnd.Stopped, watch.Observe(Frame(start.AddSeconds(17.1), onGround: true, ground: 0.2, air: 0)));
        Assert.False(watch.Recording);
    }

    [Fact]
    public void FreeFlightLandingIsGradedWithoutArmingTheWatch()
    {
        var watch = new LandingWatch();
        var start = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
        Assert.False(watch.Recording);
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start, onGround: false, ground: 70, air: 70)));
        Assert.True(watch.Recording);
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(6), onGround: true, ground: 40, air: 38)));
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(10), onGround: true, ground: 0.3, air: 0)));
        Assert.Equal(LandingEnd.Stopped, watch.Observe(Frame(start.AddSeconds(11.2), onGround: true, ground: 0.1, air: 0)));
    }

    [Fact]
    public void MatchLandingPicksTheRunwayTheAircraftLandedOn()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg, 0.3);
        var matched = RunwaySelector.MatchLanding(airport, lat, lon, runway.HeadingTrueDeg + 4);
        Assert.Equal(runway.Ident, matched.Ident);
        var opposite = airport.Runways[1];
        var (backLat, backLon) = Geo.Destination(opposite.Latitude, opposite.Longitude, opposite.HeadingTrueDeg, 0.25);
        Assert.Equal(opposite.Ident, RunwaySelector.MatchLanding(airport, backLat, backLon, opposite.HeadingTrueDeg).Ident);
    }

    [Fact]
    public void PauseDoesNotCountAsAStop()
    {
        var watch = new LandingWatch();
        var start = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
        watch.Arm();
        watch.Observe(Frame(start, onGround: false, ground: 70, air: 70));
        watch.Observe(Frame(start.AddSeconds(6), onGround: true, ground: 40, air: 40));
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(8), onGround: true, ground: 0, air: 0, paused: true)));
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(10), onGround: true, ground: 0, air: 0, paused: true)));
        Assert.True(watch.Recording);
    }

    [Fact]
    public void CrashEndsTheLandingImmediately()
    {
        var watch = new LandingWatch();
        var start = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
        watch.Arm();
        watch.Observe(Frame(start, onGround: false, ground: 70, air: 70));
        Assert.Equal(LandingEnd.Crashed, watch.Observe(Frame(start.AddSeconds(3), onGround: false, ground: 70, air: 70, crashed: true, crashFlag: 2)));
        Assert.Equal("The aircraft crashed into terrain.", LandingWatch.CrashSummary(watch.CrashFlag));
    }

    [Fact]
    public void GoAroundKeepsRecordingUntilTheAircraftStops()
    {
        var watch = new LandingWatch();
        var start = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
        watch.Arm();
        watch.Observe(Frame(start, onGround: false, ground: 70, air: 70));
        watch.Observe(Frame(start.AddSeconds(6), onGround: true, ground: 50, air: 48));
        Assert.Equal(LandingEnd.None, watch.Observe(Frame(start.AddSeconds(8), onGround: false, ground: 60, air: 62)));
        Assert.True(watch.Recording);
        watch.Observe(Frame(start.AddSeconds(20), onGround: true, ground: 45, air: 42));
        watch.Observe(Frame(start.AddSeconds(24), onGround: true, ground: 0.3, air: 0));
        Assert.Equal(LandingEnd.Stopped, watch.Observe(Frame(start.AddSeconds(25.2), onGround: true, ground: 0.1, air: 0)));
    }

    [Fact]
    public void DownwindIsScoredAgainstTheAssignedPattern()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left downwind");
        var samples = DownwindThenFinal(runway, setup);
        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: setup);
        var path = score.Items.Single(item => item.Name == "Assigned path");
        var glide = score.Items.Single(item => item.Name == "Glidepath");
        var align = score.Items.Single(item => item.Name == "Final alignment");
        Assert.True(path.PointsLost < 2, path.Measured);
        Assert.True(glide.PointsLost < 2, glide.Measured);
        Assert.True(align.PointsLost < 2, align.Measured);
        Assert.True(score.Score >= 85, score.Score.ToString());
    }

    [Fact]
    public void TurnOntoFinalIsNotScoredAsCentrelineAlignment()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.Build(airport, runway, C172(), 6, 1000, 0, "test", "Left downwind");
        var samples = new List<FlightSample>();
        var time = 0.0;
        void Add(double lat, double lon, double agl, double heading, double flaps)
        {
            samples.Add(new FlightSample
            {
                TimeSeconds = time++,
                Latitude = lat,
                Longitude = lon,
                AltitudeAglFt = agl,
                AltitudeMslFt = runway.ElevationFt + agl,
                IndicatedAirspeedKt = 70,
                VerticalSpeedFpm = -250,
                PitchDeg = 4,
                HeadingTrueDeg = heading,
                GForce = 1,
                FlapsPercent = flaps,
                OnGround = false
            });
        }

        var downwind = setup.Path[0];
        var basePoint = setup.Path[1];
        for (var i = 0; i <= 6; i++)
        {
            var t = i / 6.0;
            Add(
                downwind.Latitude + (basePoint.Latitude - downwind.Latitude) * t,
                downwind.Longitude + (basePoint.Longitude - downwind.Longitude) * t,
                1000,
                setup.HeadingTrueDeg,
                33);
        }

        var turnHeading = Geo.NormalizeHeading(runway.HeadingTrueDeg + 35);
        var overshoot = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg + 90, 450.0 / Geo.FeetPerNauticalMile);
        var (overLat, overLon) = Geo.Destination(overshoot.Lat, overshoot.Lon, runway.HeadingTrueDeg + 180, 0.75);
        Add(overLat, overLon, 500, turnHeading, 67);

        for (var i = 0; i < 12; i++)
        {
            var distance = 0.55 - i * 0.04;
            var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg + 180, Math.Max(distance, 0.02));
            Add(lat, lon, Math.Max(Geo.GlidepathHeightFt(Math.Max(distance, 0.02)), 40), runway.HeadingTrueDeg, 100);
        }

        samples.Add(new FlightSample
        {
            TimeSeconds = time,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            AltitudeMslFt = runway.ElevationFt,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });

        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: setup);
        var align = score.Items.Single(item => item.Name == "Final alignment");
        var gate = score.Items.Single(item => item.Name == "Stable at 500 ft");
        Assert.DoesNotContain("450", align.Measured);
        Assert.True(align.PointsLost < 2, align.Measured);
        Assert.DoesNotContain("from centerline", gate.Measured);
        Assert.Contains("not established", gate.Measured);
    }

    [Fact]
    public void DownwindSamplesAreNotScoredAsAStraightFinal()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left downwind");
        var samples = DownwindDescendThenJoinFinal(runway, setup);
        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: setup);
        var start = score.Items.Single(item => item.Name == "Start conditions");
        var gate1000 = score.Items.Single(item => item.Name == "Stable at 1000 ft");
        var gate500 = score.Items.Single(item => item.Name == "Stable at 500 ft");
        var align = score.Items.Single(item => item.Name == "Final alignment");
        var glide = score.Items.Single(item => item.Name == "Glidepath");

        Assert.DoesNotContain("457", start.Measured);
        Assert.Contains("1000 ft above the runway", start.Measured);
        Assert.DoesNotContain("6040", gate1000.Measured);
        Assert.DoesNotContain("6,040", gate1000.Measured);
        Assert.True(gate1000.Measured.Contains("joined final below") || !gate1000.Measured.Contains("flaps 0%"), gate1000.Measured);
        Assert.Contains("flaps", gate500.Measured);
        Assert.DoesNotContain("flaps 0%", gate500.Measured);
        Assert.DoesNotContain("3461", align.Measured);
        Assert.True(align.PointsLost < 3, align.Measured);
        Assert.Contains("downwind", glide.Note, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("height error", glide.Measured);
    }

    [Fact]
    public void CrashCapsTheLandingAsUnsafe()
    {
        var runway = Faor().Runways[0];
        var score = LandingScorer.Score(ApproachSamples(runway, 0, 0), runway, Calm(), C172(), "The aircraft crashed.");
        Assert.Equal("Unsafe", score.Grade);
        Assert.True(score.Score <= 35);
        Assert.Equal("The aircraft crashed.", score.Summary);
    }

    [Fact]
    public void TouchdownBesideTheRunwayIsReportedAsOffTheRunway()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        var touchdown = samples.First(sample => sample.OnGround);
        var (lat, lon) = Geo.Destination(touchdown.Latitude, touchdown.Longitude, runway.HeadingTrueDeg + 90, 0.08);
        touchdown.Latitude = lat;
        touchdown.Longitude = lon;
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var zone = score.Items.Single(item => item.Name == "Touchdown zone");
        Assert.Contains("off the runway", zone.Measured);
        Assert.Equal("The touchdown was off the runway.", score.Summary);
    }

    [Fact]
    public void UncorrectedCrosswindLosesCorrectionPoints()
    {
        var score = Score(crosswind: true, corrected: false);
        var item = score.Items.Single(i => i.Name == "Crosswind correction");
        Assert.True(item.PointsLost > 2);
    }

    private static LandingScore Score(bool crosswind, bool corrected)
    {
        var runway = Faor().Runways[0];
        var weather = crosswind
            ? new WeatherSnapshot { WindDirectionTrueDeg = runway.HeadingTrueDeg + 90, WindKt = 12 }
            : new WeatherSnapshot { WindDirectionTrueDeg = runway.HeadingTrueDeg, WindKt = 4 };
        var samples = ApproachSamples(runway, corrected ? (crosswind ? 8 : 0) : 0, corrected ? 0 : 6);
        return LandingScorer.Score(samples, runway, weather, C172());
    }

    private static List<FlightSample> ApproachSamples(RunwayEnd runway, double crabDeg, double sideslip)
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
                BankDeg = 0,
                HeadingTrueDeg = runway.HeadingTrueDeg + crabDeg,
                SideslipDeg = sideslip,
                GForce = 1.0,
                FlapsPercent = 100,
                OnGround = false
            });
        }

        samples.Add(new FlightSample
        {
            TimeSeconds = 40,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg + crabDeg,
            SideslipDeg = sideslip,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });
        samples.Add(new FlightSample
        {
            TimeSeconds = 48,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            IndicatedAirspeedKt = 20,
            GForce = 1.0,
            OnGround = true
        });
        return samples;
    }

    private static List<FlightSample> DownwindThenFinal(RunwayEnd runway, ApproachSetup setup)
    {
        var samples = new List<FlightSample>();
        var time = 0.0;
        void Add(double lat, double lon, double agl, double heading, double speed, double flaps)
        {
            samples.Add(new FlightSample
            {
                TimeSeconds = time++,
                Latitude = lat,
                Longitude = lon,
                AltitudeAglFt = agl,
                AltitudeMslFt = runway.ElevationFt + agl,
                IndicatedAirspeedKt = speed,
                VerticalSpeedFpm = agl > 50 ? -200 : -110,
                PitchDeg = 4,
                HeadingTrueDeg = heading,
                GForce = 1.0,
                FlapsPercent = flaps,
                OnGround = false
            });
        }

        var downwind = setup.Path[0];
        var basePoint = setup.Path[1];
        var final = setup.Path[2];
        Add(setup.Latitude, setup.Longitude, setup.HeightAboveRunwayFt, setup.HeadingTrueDeg, setup.AirspeedKt, 33);
        for (var i = 1; i <= 8; i++)
        {
            var t = i / 8.0;
            Add(
                downwind.Latitude + (basePoint.Latitude - downwind.Latitude) * t,
                downwind.Longitude + (basePoint.Longitude - downwind.Longitude) * t,
                setup.HeightAboveRunwayFt,
                setup.HeadingTrueDeg,
                setup.AirspeedKt,
                33);
        }

        var baseHeading = Geo.NormalizeHeading(runway.HeadingTrueDeg + 90);
        for (var i = 1; i <= 6; i++)
        {
            var t = i / 6.0;
            Add(
                basePoint.Latitude + (final.Latitude - basePoint.Latitude) * t,
                basePoint.Longitude + (final.Longitude - basePoint.Longitude) * t,
                setup.HeightAboveRunwayFt - 200 * t,
                baseHeading,
                setup.AirspeedKt,
                67);
        }

        for (var i = 0; i < 20; i++)
        {
            var distance = 1.0 - i * 0.045;
            var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg + 180, Math.Max(distance, 0.02));
            Add(lat, lon, Geo.GlidepathHeightFt(Math.Max(distance, 0.02)), runway.HeadingTrueDeg, 65, 100);
        }

        samples.Add(new FlightSample
        {
            TimeSeconds = time,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });
        return samples;
    }

    private static List<FlightSample> DownwindDescendThenJoinFinal(RunwayEnd runway, ApproachSetup setup)
    {
        var samples = new List<FlightSample>();
        var time = 0.0;
        void Add(double lat, double lon, double agl, double heading, double speed, double flaps)
        {
            samples.Add(new FlightSample
            {
                TimeSeconds = time++,
                Latitude = lat,
                Longitude = lon,
                AltitudeAglFt = agl,
                AltitudeMslFt = runway.ElevationFt + agl,
                IndicatedAirspeedKt = speed,
                VerticalSpeedFpm = -250,
                PitchDeg = 4,
                HeadingTrueDeg = heading,
                GForce = 1.0,
                FlapsPercent = flaps,
                OnGround = false
            });
        }

        Add(setup.Latitude, setup.Longitude, 457, setup.HeadingTrueDeg, setup.AirspeedKt, 0);
        Add(setup.Latitude, setup.Longitude, setup.HeightAboveRunwayFt, setup.HeadingTrueDeg, setup.AirspeedKt, 0);

        var downwind = setup.Path[0];
        var basePoint = setup.Path[1];
        var final = setup.Path[2];
        for (var i = 1; i <= 10; i++)
        {
            var t = i / 10.0;
            Add(
                downwind.Latitude + (basePoint.Latitude - downwind.Latitude) * t,
                downwind.Longitude + (basePoint.Longitude - downwind.Longitude) * t,
                setup.HeightAboveRunwayFt - 480 * t,
                setup.HeadingTrueDeg,
                setup.AirspeedKt,
                0);
        }

        var baseHeading = Geo.NormalizeHeading(runway.HeadingTrueDeg + 90);
        for (var i = 1; i <= 6; i++)
        {
            var t = i / 6.0;
            Add(
                basePoint.Latitude + (final.Latitude - basePoint.Latitude) * t,
                basePoint.Longitude + (final.Longitude - basePoint.Longitude) * t,
                520,
                baseHeading,
                setup.AirspeedKt,
                67);
        }

        for (var i = 0; i < 24; i++)
        {
            var distance = 1.7 - i * 0.07;
            var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg + 180, Math.Max(distance, 0.02));
            Add(lat, lon, Math.Max(Geo.GlidepathHeightFt(Math.Max(distance, 0.02)), 40), runway.HeadingTrueDeg, 65, 100);
        }

        samples.Add(new FlightSample
        {
            TimeSeconds = time,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });
        return samples;
    }

    [Fact]
    public void ContinuationUsesTheMinimumPassingScore()
    {
        Assert.True(Continuation.Passed(90, 90));
        Assert.True(Continuation.Passed(100, 90));
        Assert.False(Continuation.Passed(89, 90));
        Assert.False(Continuation.Passed(70, 90));
        Assert.True(Continuation.Passed(80, 80));
    }

    [Fact]
    public void SceneryIsStillLoadingUntilTheFlightCameraReturns()
    {
        Assert.True(SceneryLoad.StillLoading(simRunning: false, cameraState: 2, pauseFlags: 0));
        Assert.True(SceneryLoad.StillLoading(simRunning: true, cameraState: 0, pauseFlags: 0));
        Assert.True(SceneryLoad.StillLoading(simRunning: true, cameraState: 9, pauseFlags: 0));
        Assert.False(SceneryLoad.StillLoading(simRunning: true, cameraState: 2, pauseFlags: 8));
        Assert.False(SceneryLoad.StillLoading(simRunning: true, cameraState: 3, pauseFlags: 12));
        Assert.False(SceneryLoad.StillLoading(simRunning: true, cameraState: 2, pauseFlags: 4));
        Assert.False(SceneryLoad.StillLoading(simRunning: true, cameraState: 3, pauseFlags: 4));
        Assert.True(SceneryLoad.Arrived(-26.15, 28.23, -26.15, 28.23));
        Assert.False(SceneryLoad.GroundStable(1200, 1400));
        Assert.True(SceneryLoad.GroundStable(1200, 1204));
        Assert.True(SceneryLoad.Ready(arrived: true, simRunning: true, cameraState: 3, pauseFlags: 12, groundStable: true, waited: TimeSpan.FromSeconds(3), sawLoad: true));
        Assert.True(SceneryLoad.Ready(arrived: true, simRunning: true, cameraState: 3, pauseFlags: 8, groundStable: false, waited: TimeSpan.FromSeconds(8), sawLoad: true));
        Assert.False(SceneryLoad.Ready(arrived: true, simRunning: true, cameraState: 0, pauseFlags: 0, groundStable: true, waited: TimeSpan.FromSeconds(12), sawLoad: true));
        Assert.True(SceneryLoad.WaitTimeout <= TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void PlacementWaitsUntilAFreeFlightIsRunning()
    {
        Assert.False(FlightReady.CanPlace(connected: true, simRunning: false, cameraState: 2, pauseFlags: 0, aircraftTitle: "Cessna 172"));
        Assert.False(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 10, pauseFlags: 0, aircraftTitle: "Cessna 172"));
        Assert.True(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 2, pauseFlags: 8, aircraftTitle: "Cessna 172"));
        Assert.True(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 3, pauseFlags: 12, aircraftTitle: "C172SP G1000 Passengers"));
        Assert.False(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 34, pauseFlags: 12, aircraftTitle: "C172SP G1000 Passengers"));
        Assert.False(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 0, pauseFlags: 0, aircraftTitle: "Cessna 172"));
        Assert.False(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 2, pauseFlags: 0, aircraftTitle: ""));
        Assert.True(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 2, pauseFlags: 4, aircraftTitle: "C172SP G1000 Passengers"));
        Assert.True(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 3, pauseFlags: 4, aircraftTitle: "C172SP G1000 Passengers"));
    }

    [Fact]
    public void StartFlyingStaysAvailableAfterPlacementEvenIfTheSimIsPaused()
    {
        Assert.False(FlightReady.CanResume(connected: true, loading: true, placed: true, paused: true, aircraftTitle: "C172SP G1000 Passengers"));
        Assert.False(FlightReady.CanResume(connected: true, loading: true, placed: false, paused: true, aircraftTitle: "C172SP G1000 Passengers", sceneryWait: true));
        Assert.False(FlightReady.CanResume(connected: true, loading: false, placed: false, paused: false, aircraftTitle: "C172SP G1000 Passengers"));
        Assert.True(FlightReady.CanResume(connected: true, loading: false, placed: true, paused: true, aircraftTitle: "C172SP G1000 Passengers"));
        Assert.True(FlightReady.WaitingToUnpause(placed: true, scored: false, paused: true, loadingScenery: false));
        Assert.True(FlightReady.WaitingToUnpause(placed: true, scored: false, paused: true, loadingScenery: false, pauseFlags: 4));
        Assert.True(FlightReady.WaitingToUnpause(placed: true, scored: false, paused: true, loadingScenery: false, pauseFlags: 8, cameraState: 2));
        Assert.True(FlightReady.WaitingToUnpause(placed: true, scored: false, paused: true, loadingScenery: false, pauseFlags: 12, cameraState: 2));
        Assert.False(FlightReady.WaitingToUnpause(placed: true, scored: false, paused: true, loadingScenery: false, pauseFlags: 12, cameraState: 34));
        Assert.False(FlightReady.WaitingToUnpause(placed: true, scored: false, paused: true, loadingScenery: true));
        Assert.False(FlightReady.WaitingToUnpause(placed: true, scored: false, paused: false, loadingScenery: false));
        Assert.False(FlightReady.WaitingToUnpause(placed: true, scored: true, paused: true, loadingScenery: false));
        Assert.True(FlightReady.ShowGameOverlay(scenery: true, waiting: false, pauseFlags: 4));
        Assert.True(FlightReady.ShowGameOverlay(scenery: true, waiting: false, pauseFlags: 12, cameraState: 2));
        Assert.False(FlightReady.ShowGameOverlay(scenery: true, waiting: false, pauseFlags: 12, cameraState: 34));
        Assert.True(FlightReady.ShowGameOverlay(scenery: false, waiting: true, pauseFlags: 12, cameraState: 2));
        Assert.False(FlightReady.ShowGameOverlay(scenery: false, waiting: true, pauseFlags: 8, cameraState: 34));
        Assert.True(SceneryLoad.MenuPaused(1));
        Assert.True(SceneryLoad.MenuPaused(8));
        Assert.True(SceneryLoad.MenuPaused(12));
        Assert.False(SceneryLoad.MenuPaused(4));
        Assert.False(SceneryLoad.MenuPaused(0));
        Assert.True(SceneryLoad.ReadyToUnpause(4));
        Assert.False(SceneryLoad.ReadyToUnpause(12));
        Assert.True(SceneryLoad.CameraInMenu(34));
        Assert.False(SceneryLoad.CameraInMenu(2));
        Assert.True(FlightReady.CanResume(connected: true, loading: false, placed: false, paused: true, aircraftTitle: "C172SP G1000 Passengers"));
        Assert.True(FlightReady.CanPlace(connected: true, simRunning: true, cameraState: 3, pauseFlags: 12, aircraftTitle: "C172SP G1000 Passengers"));
    }

    [Fact]
    public void TrackFilterDropsTheTeleportJumpAndKeepsTheApproach()
    {
        var kept = TrackFilter.Apply(new[]
        {
            new TrackPoint { AlongNm = -1264, CrossFt = 622619, HeightFt = 4, OnGround = true },
            new TrackPoint { AlongNm = -6, CrossFt = -560, HeightFt = 1668 },
            new TrackPoint { AlongNm = 0.3, CrossFt = -6, HeightFt = 5, OnGround = true }
        });
        Assert.Equal(2, kept.Count);
        Assert.Equal(-6, kept[0].AlongNm);
        Assert.Equal(0.3, kept[1].AlongNm);
    }

    [Fact]
    public void TrackFilterRemovesAShortHeightSpike()
    {
        var kept = TrackFilter.SteadyHeight(new[]
        {
            new TrackPoint { AlongNm = -1.2, HeightFt = 930 },
            new TrackPoint { AlongNm = -1.2, HeightFt = 928 },
            new TrackPoint { AlongNm = -1.19, HeightFt = 758 },
            new TrackPoint { AlongNm = -1.19, HeightFt = 926 },
            new TrackPoint { AlongNm = -1.18, HeightFt = 920 }
        });
        Assert.True(kept[2].HeightFt > 900, kept[2].HeightFt.ToString());

        var notch = TrackFilter.SteadyHeight(new[]
        {
            new TrackPoint { HeightFt = 1023 },
            new TrackPoint { HeightFt = 1023 },
            new TrackPoint { HeightFt = 1023 },
            new TrackPoint { HeightFt = 983 },
            new TrackPoint { HeightFt = 983 },
            new TrackPoint { HeightFt = 982 },
            new TrackPoint { HeightFt = 982 },
            new TrackPoint { HeightFt = 1020 },
            new TrackPoint { HeightFt = 1019 },
            new TrackPoint { HeightFt = 1019 }
        });
        Assert.True(notch[4].HeightFt > 1000, notch[4].HeightFt.ToString());
    }

    [Fact]
    public void SideProfileUsesHeightAboveTheRunwayWhenGroundHeightSpikes()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        samples[8].AltitudeAglFt -= 170;
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var report = LandingReportBuilder.Build(samples, airport, runway, Calm(), C172(), score, "", null);
        var spiked = report.Track.OrderBy(point => Math.Abs(point.HeightFt - (samples[8].AltitudeMslFt - runway.ElevationFt))).First();
        Assert.True(Math.Abs(spiked.HeightFt - (samples[8].AltitudeMslFt - runway.ElevationFt)) < 20, spiked.HeightFt.ToString());
        Assert.All(report.Track.Where(point => !point.OnGround && point.AlongNm >= 0), point => Assert.Equal(0, point.GlideFt));
    }

    [Fact]
    public void GlidepathScoreIgnoresDownwindHeight()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left downwind");
        var samples = DownwindThenFinal(runway, setup);
        foreach (var sample in samples.Where(sample => !sample.OnGround && sample.HeadingTrueDeg == setup.HeadingTrueDeg))
        {
            sample.AltitudeAglFt = 1400;
            sample.AltitudeMslFt = runway.ElevationFt + 1400;
        }

        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: setup);
        var glide = score.Items.Single(item => item.Name == "Glidepath");
        Assert.True(glide.PointsLost < 2, glide.Measured);
    }

    [Fact]
    public void ScoreItemsStillAddUpToOneHundred()
    {
        var runway = Faor().Runways[0];
        var score = LandingScorer.Score(ApproachSamples(runway, 0, 0), runway, Calm(), C172());
        Assert.Equal(100, score.Items.Sum(item => item.MaxPoints));
    }

    [Fact]
    public void FullFlapsOnALongFinalAreEarly()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        samples.Clear();
        for (var i = 0; i < 40; i++)
        {
            var distance = 6.0 - i * 0.14;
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
                GForce = 1.0,
                FlapsPercent = 100,
                OnGround = false
            });
        }
        samples.Add(new FlightSample
        {
            TimeSeconds = 40,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            AltitudeMslFt = runway.ElevationFt,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var flaps = score.Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("too early", flaps.Measured);
        Assert.True(flaps.PointsLost > 1, flaps.Measured);
    }

    [Fact]
    public void LandingFlapsSelectedOnShortFinalAreOnTime()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        foreach (var sample in samples.Where(sample => !sample.OnGround))
        {
            var distance = Geo.DistanceNm(sample.Latitude, sample.Longitude, runway.Latitude, runway.Longitude);
            sample.FlapsPercent = distance > 1.8 ? 33 : 100;
        }
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var flaps = score.Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("on time", flaps.Measured);
        Assert.True(flaps.PointsLost < 0.3, flaps.Note);
    }

    [Fact]
    public void LandingFlapsStillUpBelowFiveHundredFeetAreLate()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        foreach (var sample in samples) sample.FlapsPercent = sample.OnGround || sample.AltitudeAglFt < 180 ? 100 : 0;
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var flaps = score.Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("too late", flaps.Measured);
        Assert.True(flaps.PointsLost > 1, flaps.Measured);
    }

    [Fact]
    public void CrosswindLandingAcceptsTwentyDegreesOfFlap()
    {
        var runway = Faor().Runways[0];
        var weather = new WeatherSnapshot { WindDirectionTrueDeg = runway.HeadingTrueDeg + 90, WindKt = 12 };
        var samples = ApproachSamples(runway, 8, 0);
        foreach (var sample in samples.Where(sample => !sample.OnGround))
        {
            var distance = Geo.DistanceNm(sample.Latitude, sample.Longitude, runway.Latitude, runway.Longitude);
            sample.FlapsPercent = distance > 1.8 ? 33 : 67;
        }
        foreach (var sample in samples.Where(sample => sample.OnGround)) sample.FlapsPercent = 67;
        var score = LandingScorer.Score(samples, runway, weather, C172());
        var flaps = score.Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("on time", flaps.Measured);
        Assert.Contains("20°", flaps.Target);
        Assert.True(flaps.PointsLost < 0.3, flaps.Note);
    }

    [Fact]
    public void TwentyDegreesOnBaseThenFullFlapsOnFinalAreOnTime()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left downwind");
        var score = LandingScorer.Score(DownwindThenFinal(runway, setup), runway, Calm(), C172(), setup: setup);
        var flaps = score.Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("flaps 30°", flaps.Measured);
        Assert.Contains("on time", flaps.Measured);
        Assert.True(flaps.PointsLost < 0.3, flaps.Note);
    }

    [Fact]
    public void FullFlapsAtOneThousandFeetAreOnTime()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        samples.Clear();
        for (var i = 0; i < 40; i++)
        {
            var distance = 4.2 - i * 0.1;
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
                GForce = 1.0,
                FlapsPercent = distance > 3.2 ? 33 : 100,
                OnGround = false
            });
        }
        samples.Add(new FlightSample
        {
            TimeSeconds = 40,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            AltitudeMslFt = runway.ElevationFt,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var flaps = score.Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("on time", flaps.Measured);
        Assert.True(flaps.PointsLost < 0.3, flaps.Note);
    }

    [Fact]
    public void TenDegreesAtFiveHundredFeetInCalmAirLosesFlapPoints()
    {
        var runway = Faor().Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        foreach (var sample in samples) sample.FlapsPercent = 33;
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var flaps = score.Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("too late", flaps.Measured);
        Assert.True(flaps.PointsLost > 1, flaps.Measured);
    }

    [Fact]
    public void SavedReportKeepsTheOriginalStart()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left downwind");
        var samples = DownwindThenFinal(runway, setup);
        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: setup);
        var report = LandingReportBuilder.Build(samples, airport, runway, Calm(), C172(), score, "", null, setup);

        Assert.NotNull(report.Setup);
        Assert.Equal("Left downwind", report.Setup!.Pattern);
        Assert.Equal(setup.Latitude, report.Setup.Latitude);
        Assert.Equal(setup.Longitude, report.Setup.Longitude);
        Assert.Equal(setup.HeadingTrueDeg, report.Setup.HeadingTrueDeg);
        Assert.Equal(setup.HeightAboveRunwayFt, report.Setup.HeightAboveRunwayFt);
        Assert.Equal(setup.AirspeedKt, report.Setup.AirspeedKt);
    }

    [Fact]
    public void RedoRestoresADownwindStartInsteadOfAStraightInDefault()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var original = ApproachPlanner.Build(airport, runway, C172(), 6, 1500, 0, "test", "Left downwind");
        var samples = DownwindThenFinal(runway, original);
        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: original);
        var report = LandingReportBuilder.Build(samples, airport, runway, Calm(), C172(), score, "", null, original);
        report.Setup = null;

        var restored = ApproachRestore.FromReport(report, airport, runway, C172());
        var straight = ApproachPlanner.Build(airport, runway, C172(), 6, Geo.GlidepathHeightFt(6), 0, "test", "Straight-in");

        Assert.NotNull(restored);
        Assert.Equal("Left downwind", restored!.Pattern);
        Assert.Equal("Downwind", restored.StartLeg);
        Assert.Equal(original.Latitude, restored.Latitude, 5);
        Assert.Equal(original.Longitude, restored.Longitude, 5);
        Assert.Equal(original.HeadingTrueDeg, restored.HeadingTrueDeg);
        Assert.Equal(original.HeightAboveRunwayFt, restored.HeightAboveRunwayFt);
        Assert.True(Geo.DistanceNm(restored.Latitude, restored.Longitude, straight.Latitude, straight.Longitude) > 1);
    }

    [Fact]
    public void RedoRestoresAnOffsetStartAtTheSavedDistance()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var original = ApproachPlanner.Build(airport, runway, C172(), 6, 1911, 0, "test", "Offset right");
        var samples = ApproachSamples(runway, 0, 0);
        samples[0].Latitude = original.Latitude;
        samples[0].Longitude = original.Longitude;
        samples[0].AltitudeAglFt = original.HeightAboveRunwayFt;
        samples[0].AltitudeMslFt = original.SeaLevelAltitudeFt;
        samples[0].HeadingTrueDeg = original.HeadingTrueDeg;
        samples[0].IndicatedAirspeedKt = original.AirspeedKt;
        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: original);
        var report = LandingReportBuilder.Build(samples, airport, runway, Calm(), C172(), score, "", null, original);
        report.Setup = null;

        var restored = ApproachRestore.FromReport(report, airport, runway, C172());

        Assert.NotNull(restored);
        Assert.Equal("Offset right", restored!.Pattern);
        Assert.Equal(original.DistanceNm, restored.DistanceNm);
        Assert.Equal(original.Latitude, restored.Latitude, 5);
        Assert.Equal(original.Longitude, restored.Longitude, 5);
        Assert.Equal(original.HeadingTrueDeg, restored.HeadingTrueDeg);
        Assert.Equal(original.HeightAboveRunwayFt, restored.HeightAboveRunwayFt);
    }

    [Fact]
    public void FasterSpeedAtOneThousandFeetIsAllowed()
    {
        var runway = Faor().Runways[0];
        var samples = FinalSpeedSamples(runway, height => height > 700 ? 78 : 68);
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var gate1000 = score.Items.Single(item => item.Name == "Stable at 1000 ft");
        var gate500 = score.Items.Single(item => item.Name == "Stable at 500 ft");
        Assert.Contains("78 kt", gate1000.Measured);
        Assert.Contains("nm", gate1000.Measured);
        Assert.Contains("60 to 80 kt", gate1000.Target);
        Assert.True(gate1000.PointsLost < 0.3, gate1000.Measured + " " + gate1000.Note);
        Assert.Contains("60 to 75 kt", gate500.Target);
        Assert.True(gate500.PointsLost < 0.3, gate500.Measured);
    }

    [Fact]
    public void ApproachSpeedStillTooHighAtFiveHundredFeetLosesPoints()
    {
        var runway = Faor().Runways[0];
        var samples = FinalSpeedSamples(runway, _ => 86);
        var score = LandingScorer.Score(samples, runway, Calm(), C172());
        var gate500 = score.Items.Single(item => item.Name == "Stable at 500 ft");
        Assert.Contains("86 kt", gate500.Measured);
        Assert.True(gate500.PointsLost > 1, gate500.Measured);
    }

    private static List<FlightSample> FinalSpeedSamples(RunwayEnd runway, Func<double, double> speedForHeight)
    {
        var samples = new List<FlightSample>();
        for (var i = 0; i < 40; i++)
        {
            var distance = 4.2 - i * 0.1;
            var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg + 180, Math.Max(distance, 0.02));
            var agl = Geo.GlidepathHeightFt(Math.Max(distance, 0.02));
            samples.Add(new FlightSample
            {
                TimeSeconds = i,
                Latitude = lat,
                Longitude = lon,
                AltitudeAglFt = agl,
                AltitudeMslFt = runway.ElevationFt + agl,
                IndicatedAirspeedKt = speedForHeight(agl),
                VerticalSpeedFpm = -350,
                PitchDeg = 4,
                HeadingTrueDeg = runway.HeadingTrueDeg,
                GForce = 1.0,
                FlapsPercent = 100,
                OnGround = false
            });
        }
        samples.Add(new FlightSample
        {
            TimeSeconds = 40,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            AltitudeMslFt = runway.ElevationFt,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });
        return samples;
    }

    [Fact]
    public void StartResetFlapsAreNotScoredAsAnEarlySelection()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var setup = ApproachPlanner.Build(airport, runway, C172(), 5.35, 1454, 0, "test", "Straight-in");
        var samples = new List<FlightSample>();
        void Add(double distance, double flaps, double speed)
        {
            var (lat, lon) = Geo.Destination(runway.Latitude, runway.Longitude, runway.HeadingTrueDeg + 180, Math.Max(distance, 0.02));
            var agl = distance > 5.2 ? setup.HeightAboveRunwayFt : Geo.GlidepathHeightFt(Math.Max(distance, 0.02));
            samples.Add(new FlightSample
            {
                TimeSeconds = samples.Count,
                Latitude = distance > 5.2 ? setup.Latitude : lat,
                Longitude = distance > 5.2 ? setup.Longitude : lon,
                AltitudeAglFt = agl,
                AltitudeMslFt = runway.ElevationFt + agl,
                IndicatedAirspeedKt = speed,
                VerticalSpeedFpm = -300,
                PitchDeg = 4,
                HeadingTrueDeg = setup.HeadingTrueDeg,
                GForce = 1,
                FlapsPercent = flaps,
                OnGround = false
            });
        }

        Add(5.35, 100, 65);
        Add(5.35, 67, 65);
        Add(5.35, 33, 65);
        Add(5.35, 0, 65);
        for (var distance = 5.2; distance > 0.05; distance -= 0.12)
        {
            var flaps = distance > 1.8 ? 0 : 100;
            Add(distance, flaps, 65);
        }
        samples.Add(new FlightSample
        {
            TimeSeconds = samples.Count,
            Latitude = runway.Latitude,
            Longitude = runway.Longitude,
            AltitudeAglFt = 0,
            AltitudeMslFt = runway.ElevationFt,
            IndicatedAirspeedKt = 62,
            VerticalSpeedFpm = -110,
            PitchDeg = 5,
            HeadingTrueDeg = runway.HeadingTrueDeg,
            GForce = 1.15,
            FlapsPercent = 100,
            OnGround = true
        });

        var trimmed = ApproachReset.Trim(samples, setup);
        Assert.True(trimmed[0].FlapsPercent <= ApproachReset.RetractedFlapsPercent);
        var raw = LandingScorer.Score(samples, runway, Calm(), C172(), setup: setup).Items.Single(item => item.Name == "Landing flaps");
        var scored = LandingScorer.Score(trimmed, runway, Calm(), C172(), setup: setup).Items.Single(item => item.Name == "Landing flaps");
        Assert.Contains("too early", raw.Measured);
        Assert.Contains("on time", scored.Measured);
        Assert.DoesNotContain("5.4 nm", scored.Measured);
        Assert.True(scored.PointsLost < 0.3, scored.Measured);
    }

    [Fact]
    public void FreeFlightKeepsFlapsThatAreAlreadyExtended()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var samples = ApproachSamples(runway, 0, 0);
        foreach (var sample in samples) sample.FlapsPercent = 100;
        var trimmed = ApproachReset.Trim(samples, null);
        Assert.Equal(samples.Count, trimmed.Count);
        Assert.Equal(100, trimmed[0].FlapsPercent);
        var item = LandingScorer.Score(trimmed, runway, Calm(), C172()).Items.Single(score => score.Name == "Landing flaps");
        Assert.Contains("selected", item.Measured);
    }

    [Fact]
    public void StartResetWaitsForFlapsToRetractUnlessTheTimeoutHasPassed()
    {
        Assert.False(ApproachReset.Ready(100, 40, 2, flapsFalling: true));
        Assert.True(ApproachReset.Ready(0, 40, 2, flapsFalling: false));
        Assert.True(ApproachReset.Ready(100, 40, 12, flapsFalling: false));
        Assert.False(ApproachReset.Ready(80, 40, 12, flapsFalling: true));
    }

    [Fact]
    public void RedoKeepsTheSavedLatitudeAndLongitude()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var original = ApproachPlanner.Build(airport, runway, C172(), 5.35, 1454, 0, "test", "Straight-in");
        var (lat, lon) = Geo.Destination(original.Latitude, original.Longitude, runway.HeadingTrueDeg + 90, 0.53);
        original.Latitude = lat;
        original.Longitude = lon;
        original.VerticalSpeedFpm = 0;
        original.Path[0].Latitude = lat;
        original.Path[0].Longitude = lon;
        var samples = ApproachSamples(runway, 0, 0);
        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: original);
        var report = LandingReportBuilder.Build(samples, airport, runway, Calm(), C172(), score, "", null, original);

        var restored = ApproachRestore.FromReport(report, airport, runway, C172());
        var rebuilt = ApproachPlanner.Build(airport, runway, C172(), 5.35, 1454, 0, "test", "Straight-in");

        Assert.NotNull(restored);
        Assert.Equal(original.Latitude, restored!.Latitude);
        Assert.Equal(original.Longitude, restored.Longitude);
        Assert.Equal(0, restored.VerticalSpeedFpm);
        Assert.True(Geo.DistanceNm(restored.Latitude, restored.Longitude, rebuilt.Latitude, rebuilt.Longitude) > 0.4);
        Assert.True(ApproachRestore.SameFormStart(restored, runway.Ident, "Straight-in", 5.35, 1454));
    }

    [Fact]
    public void RedoWithoutASavedSetupKeepsAnOffsetTrackStart()
    {
        var airport = Faor();
        var runway = airport.Runways[0];
        var centre = ApproachPlanner.Build(airport, runway, C172(), 5.35, 1454, 0, "test", "Straight-in");
        var (lat, lon) = Geo.Destination(centre.Latitude, centre.Longitude, runway.HeadingTrueDeg + 90, 0.53);
        var samples = ApproachSamples(runway, 0, 0);
        samples[0].Latitude = lat;
        samples[0].Longitude = lon;
        samples[0].AltitudeAglFt = 1454;
        samples[0].AltitudeMslFt = runway.ElevationFt + 1454;
        samples[0].HeadingTrueDeg = centre.HeadingTrueDeg;
        var score = LandingScorer.Score(samples, runway, Calm(), C172(), setup: centre);
        var report = LandingReportBuilder.Build(samples, airport, runway, Calm(), C172(), score, "", null, centre);
        report.Setup = null;

        var restored = ApproachRestore.FromReport(report, airport, runway, C172());

        Assert.NotNull(restored);
        Assert.True(Geo.DistanceNm(restored!.Latitude, restored.Longitude, lat, lon) < 0.05);
        Assert.True(Geo.DistanceNm(restored.Latitude, restored.Longitude, centre.Latitude, centre.Longitude) > 0.4);
    }

    [Fact]
    public void DirectRoutePlanPointsAtTheChosenAirport()
    {
        var xml = DirectRoutePlan.Build("FAOR", -26.1392, 28.246, 6500, 5558);
        Assert.Contains("<DestinationID>FAOR</DestinationID>", xml);
        Assert.Contains("<ATCWaypointType>User</ATCWaypointType>", xml);
        Assert.Contains("S26° 8' 21.12\"", xml);
        Assert.Contains("E28° 14' 45.60\"", xml);
        Assert.Contains("<AppVersionMajor>12</AppVersionMajor>", xml);
    }

    private static LandingFrame Frame(
        DateTime utc,
        bool onGround,
        double ground,
        double air,
        bool paused = false,
        bool crashed = false,
        int crashFlag = 0,
        bool slew = false) =>
        new(utc, onGround, ground, air, paused, crashed, crashFlag, slew);

    [Fact]
    public void PausePromptUsesTheBoundUnpauseKeys()
    {
        var keyboard = """
            <?xml version="1.0" encoding="UTF-8"?>
            <Version Num="-1"/>
            <FriendlyName>My new general profile</FriendlyName>
            <Device DeviceName="Keyboard">
              <Action ActionName="KEY_ACTIVE_PAUSE_TOGGLE">
                <Primary><KEY Information="p">80</KEY></Primary>
                <Secondary><KEY Information="Pause">19</KEY></Secondary>
              </Action>
            </Device>
            """;
        var stick = """
            <Device DeviceName="T.Flight Hotas 5">
              <Action ActionName="KEY_ACTIVE_PAUSE_TOGGLE">
                <Primary><KEY Information="Joystick Button 12">11</KEY></Primary>
              </Action>
            </Device>
            """;
        var unbound = """
            <Device DeviceName="Keyboard">
              <Action ActionName="KEY_ACTIVE_PAUSE_TOGGLE" Flag="2"/>
            </Device>
            """;
        var chord = """
            <Device DeviceName="Keyboard">
              <Action ActionName="KEY_ACTIVE_PAUSE_TOGGLE">
                <Primary>
                  <KEY Information="Ctrl">162</KEY>
                  <KEY Information="p">80</KEY>
                </Primary>
              </Action>
            </Device>
            """;

        Assert.Equal("P or Pause", PauseKeybind.Choose(new[] { PauseKeybind.ReadProfile(stick), PauseKeybind.ReadProfile(keyboard) }));
        Assert.Equal("Joystick Button 12", PauseKeybind.Choose(new[] { PauseKeybind.ReadProfile(stick), PauseKeybind.ReadProfile(unbound) }));
        Assert.Null(PauseKeybind.Choose(new[] { PauseKeybind.ReadProfile(unbound) }));
        Assert.Equal("Ctrl + P", PauseKeybind.Choose(new[] { PauseKeybind.ReadProfile(chord) }));
        Assert.Equal("Press P or Pause to start flying", PauseKeybind.StartFlyingPrompt("P or Pause"));
        Assert.Equal("Press your unpause button to start flying", PauseKeybind.StartFlyingPrompt(null));
        Assert.Equal(["P"], PauseKeybind.PrimaryKeys("P or Pause"));
        Assert.Equal(["Ctrl", "P"], PauseKeybind.PrimaryKeys("Ctrl + P"));
        Assert.Equal(["P"], PauseKeybind.PrimaryKeys(null));
    }

    [Fact]
    public void MetarBreaksDownWindCloudsAndPressure()
    {
        var metar = MetarReport.Parse("METAR FAOR 301930Z 10006KT 050V130 CAVOK 24/17 Q1025 NOSIG");
        Assert.NotNull(metar);
        Assert.Equal("FAOR", metar!.Station);
        Assert.Equal(100, metar.WindDirectionTrueDeg);
        Assert.Equal(6, metar.WindKt);
        Assert.Equal("CAVOK, 10 km or more", metar.VisibilityText);
        Assert.Equal(24, metar.TemperatureC);
        Assert.Equal(17, metar.DewpointC);
        Assert.Equal(1025, metar.QnhMb);
        Assert.Equal("100° at 6 kt", metar.WindText());
    }

    [Fact]
    public void AutoMetarKeepsTheCurrentWindAndIgnoresTempo()
    {
        var metar = MetarReport.Parse("METAR EDDW 311120Z AUTO 23012KT 9999 SCT016 SCT025 06/03 Q0992 TEMPO 22015G25KT");
        Assert.NotNull(metar);
        Assert.Equal(230, metar!.WindDirectionTrueDeg);
        Assert.Equal(12, metar.WindKt);
        Assert.Equal(0, metar.GustKt);
        Assert.Equal("10 km or more", metar.VisibilityText);
        Assert.Contains("Scattered at 1600 ft", metar.CloudText);
        Assert.Equal(6, metar.TemperatureC);
        Assert.Equal(992, metar.QnhMb);
        Assert.Equal("230° at 12 kt", metar.WindText());
    }

    [Fact]
    public void MetarVisibilityKeepsNdvReports()
    {
        var metar = MetarReport.Parse("METAR SKSP 311100Z AUTO 07003KT 040V100 1300NDV -RA BKN086 24/24 Q1011");
        Assert.NotNull(metar);
        Assert.Equal(1300, metar!.VisibilityM);
        Assert.Contains("km", metar.VisibilityText);
        Assert.DoesNotContain("Not reported", metar.VisibilityText);
        Assert.Equal("070° at 3 kt", metar.WindText());
    }

    [Fact]
    public void LandingFuelIsAnArrivalLoadRatherThanFullTanks()
    {
        var random = new Random(7);
        var trainer = FuelLoad.ArrivalFraction("Cessna 172 Skyhawk", random);
        var airliner = FuelLoad.ArrivalFraction("Boeing 737-800", random);
        Assert.InRange(trainer, 0.45, 0.70);
        Assert.InRange(airliner, 0.20, 0.40);
        Assert.True(trainer < 1);
        Assert.True(airliner < 1);
        Assert.Equal(26.5, FuelLoad.TankQuantity(53, 0.50), 3);
        Assert.Equal(0, FuelLoad.TankQuantity(0, 0.50));
        Assert.Equal(58, FuelLoad.Percent(0.58));
        Assert.Equal(FuelLoad.ArrivalFraction("Cessna 172 Skyhawk", new Random(7)), FuelLoad.ArrivalFraction("Cessna 172 Skyhawk", new Random(7)));
    }

    [Fact]
    public void AtisBriefIncludesLandingRunwayWind()
    {
        var airport = Faor();
        var metar = MetarReport.Parse("METAR FAOR 301930Z 03010KT 9999 FEW040 18/08 Q1020");
        var brief = AtisBrief.Build("FAOR", metar, airport.Runways[0], "Runway 03L has the most headwind.", metar!.ToWeather());
        Assert.Equal("03L", brief.Runway);
        Assert.Contains("Headwind", brief.RunwayWind);
        Assert.Equal("Live METAR", brief.Source);
        Assert.Contains("Few at 4000 ft", brief.Clouds);
        Assert.Equal("", brief.Difficulty);
        Assert.Equal("", brief.WindLevel);
        Assert.Equal("", brief.RunwayWindLevel);
    }

    [Fact]
    public void DifficultWeatherIsMarkedOnTheAtis()
    {
        var airport = Faor();
        var metar = MetarReport.Parse("METAR FAOR 301930Z 12028G40KT 0800 +TSRA BKN008 12/11 Q0998");
        Assert.NotNull(metar);
        metar!.FlightCategory = "IFR";
        var brief = AtisBrief.Build("FAOR", metar, airport.Runways[0], "Runway 03L.", metar.ToWeather(), C172());
        Assert.Equal(WeatherDifficulty.Danger, brief.WindLevel);
        Assert.Equal(WeatherDifficulty.Danger, brief.VisibilityLevel);
        Assert.Equal(WeatherDifficulty.Danger, brief.WeatherLevel);
        Assert.Equal(WeatherDifficulty.Danger, brief.CloudsLevel);
        Assert.Equal(WeatherDifficulty.Danger, brief.FlightCategoryLevel);
        Assert.Equal(WeatherDifficulty.Danger, brief.RunwayWindLevel);
        Assert.Equal(WeatherDifficulty.Danger, brief.Difficulty);
        Assert.Equal("Difficult landing", brief.DifficultyLabel);
        Assert.Equal(WeatherDifficulty.Caution, WeatherDifficulty.RunwayWind(8, 12, C172()));
        Assert.Equal(WeatherDifficulty.Caution, WeatherDifficulty.Wind(16, 16, false));
    }

    private static AirportLayout Faor()
    {
        return new AirportLayout
        {
            Ident = "FAOR",
            Name = "O. R. Tambo",
            ElevationFt = 5558,
            Runways =
            {
                new RunwayEnd { Ident = "03L", HeadingTrueDeg = 30, Latitude = -26.15, Longitude = 28.23, LengthFt = 14000, WidthFt = 200, ElevationFt = 5558, LandingAllowed = true },
                new RunwayEnd { Ident = "21R", HeadingTrueDeg = 210, Latitude = -26.12, Longitude = 28.25, LengthFt = 14000, WidthFt = 200, ElevationFt = 5558, LandingAllowed = true }
            }
        };
    }

    private static WeatherSnapshot Calm() => new() { WindDirectionTrueDeg = 30, WindKt = 3 };
    private static AircraftProfile C172() => AircraftProfiles.ForTitle("Cessna 172", 48, 2500);
}
