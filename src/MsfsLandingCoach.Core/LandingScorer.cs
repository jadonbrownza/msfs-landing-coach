namespace MsfsLandingCoach.Core;

public static class LandingScorer
{
    public static LandingScore Score(
        IReadOnlyList<FlightSample> samples,
        RunwayEnd runway,
        WeatherSnapshot weather,
        AircraftProfile aircraft,
        string? crashSummary = null,
        ApproachSetup? setup = null)
    {
        if (samples.Count == 0)
        {
            throw new ArgumentException("A landing needs recorded samples.", nameof(samples));
        }

        var touchdown = TouchdownSample.Contact(samples);
        var start = ApproachTrack.StartSample(samples, setup);
        var final = ApproachTrack.FinalSamples(samples, runway);
        var established = ApproachTrack.EstablishedFinalSamples(samples, runway);
        var items = new List<ScoreItem>
        {
            StartConditions(start, runway, aircraft, setup, 4),
            AssignedPath(samples, runway, aircraft, setup, final, 8),
            Gate(established, final, runway, aircraft, weather, 1000, 5),
            Gate(established, final, runway, aircraft, weather, 500, 8),
            Glidepath(established, runway, 6),
            LandingFlaps(samples, final, runway, weather, aircraft, 6),
            FinalCenterline(established, runway, 5),
            Speed(samples, aircraft, 10),
            Pitch(touchdown, aircraft, 5),
            Bank(touchdown, runway, weather, aircraft, 5),
            CrosswindCorrection(touchdown, runway, weather, 10),
            VerticalSpeed(touchdown, weather, 13),
            Load(samples, touchdown, 5),
            Zone(touchdown, runway, 5),
            BounceAndFloat(samples, touchdown, 5)
        };

        var lost = items.Sum(i => i.PointsLost);
        var score = (int)Math.Round(Math.Clamp(100 - lost, 0, 100));
        var unstable = items.Where(i => i.Name.StartsWith("Stable", StringComparison.Ordinal)).Any(i => i.PointsLost >= i.MaxPoints * 0.6);
        var offRunway = Math.Abs(CenterlineFt(touchdown, runway)) > Math.Max(runway.WidthFt, 40) / 2.0 + 10;
        if (!string.IsNullOrWhiteSpace(crashSummary))
        {
            score = Math.Min(score, 35);
        }

        return new LandingScore
        {
            Score = score,
            Grade = string.IsNullOrWhiteSpace(crashSummary) ? Grade(score) : "Unsafe",
            Items = items,
            WentAroundRecommended = unstable || !string.IsNullOrWhiteSpace(crashSummary),
            Summary = !string.IsNullOrWhiteSpace(crashSummary)
                ? crashSummary
                : offRunway
                    ? "The touchdown was off the runway."
                    : unstable
                        ? "The approach was not stable. A go-around was the safer choice."
                        : score >= 90
                            ? "This was a controlled approach and landing."
                            : "The landing is flyable, and the items below show what to tighten up."
        };
    }

    public static string Grade(int score)
    {
        if (score >= 90) return "Excellent";
        if (score >= 75) return "Good";
        if (score >= 50) return "Needs work";
        return "Unsafe";
    }

    private static ScoreItem StartConditions(FlightSample start, RunwayEnd runway, AircraftProfile aircraft, ApproachSetup? setup, double max)
    {
        if (!ApproachTrack.HasAssignedPath(setup))
        {
            return Item("Start conditions", "no assigned start", "the coach start, when one was given", 0, max, "This landing had no assigned start to compare.");
        }

        var distanceFt = Geo.DistanceNm(start.Latitude, start.Longitude, setup!.Latitude, setup.Longitude) * Geo.FeetPerNauticalMile;
        var headingError = Math.Abs(Geo.HeadingDelta(setup.HeadingTrueDeg, start.HeadingTrueDeg));
        var heightError = Math.Abs(ApproachTrack.HeightAboveRunwayFt(start, runway) - setup.HeightAboveRunwayFt);
        var speedError = Math.Abs(start.IndicatedAirspeedKt - setup.AirspeedKt);
        var lost = 0.0;
        lost += Ramp(distanceFt, 400, 2500, max * 0.35);
        lost += Ramp(headingError, 12, 45, max * 0.25);
        lost += Ramp(heightError, 80, 400, max * 0.25);
        lost += Ramp(speedError, 8, 25, max * 0.15);
        lost = Math.Min(max, lost);
        return Item(
            "Start conditions",
            $"{distanceFt:0} ft from the start, heading {start.HeadingTrueDeg:0}°, {ApproachTrack.HeightAboveRunwayFt(start, runway):0} ft above the runway, {start.IndicatedAirspeedKt:0} kt",
            $"{setup.Pattern}, heading {setup.HeadingTrueDeg:0}°, {setup.HeightAboveRunwayFt:0} ft, {setup.AirspeedKt:0} kt",
            lost,
            max,
            "The assigned start is the position, heading, height, and speed the approach began from.");
    }

    private static ScoreItem AssignedPath(
        IReadOnlyList<FlightSample> samples,
        RunwayEnd runway,
        AircraftProfile aircraft,
        ApproachSetup? setup,
        IReadOnlyList<FlightSample> final,
        double max)
    {
        var beforeFinal = samples.Where(sample => !sample.OnGround && (final.Count == 0 || sample.TimeSeconds < final[0].TimeSeconds)).ToList();
        if (ApproachTrack.HasAssignedPath(setup))
        {
            var track = beforeFinal.Count > 0 ? beforeFinal : samples.Where(sample => !sample.OnGround).Take(8).ToList();
            if (track.Count == 0)
            {
                return Item("Assigned path", "not recorded", setup!.Pattern, max * 0.5, max, "No samples before final.");
            }

            var pathError = track.Average(sample => ApproachTrack.DistanceToPathFt(sample, setup!.Path));
            var heightError = 0.0;
            if (ApproachTrack.IsCircuit(setup))
            {
                var downwind = track.Where(sample => ApproachTrack.NearestLeg(sample, setup!.Path) is "Downwind" or "").ToList();
                if (downwind.Count == 0) downwind = track;
                heightError = downwind.Average(sample => Math.Abs(ApproachTrack.HeightAboveRunwayFt(sample, runway) - setup!.HeightAboveRunwayFt));
            }
            var lost = Ramp(pathError, 250, 1800, max * 0.7) + Ramp(heightError, 120, 400, max * 0.3);
            lost = Math.Min(max, lost);
            return Item(
                "Assigned path",
                ApproachTrack.IsCircuit(setup)
                    ? $"{setup!.Pattern}, {pathError:0} ft from the pattern, {heightError:0} ft from downwind height"
                    : $"{setup!.Pattern}, {pathError:0} ft from the assigned track",
                ApproachTrack.IsCircuit(setup)
                    ? $"fly {setup.StartLeg.ToLowerInvariant()}, then base and final, near {setup.HeightAboveRunwayFt:0} ft on downwind"
                    : "follow the assigned start onto final",
                lost,
                max,
                "Downwind and base are scored against the assigned pattern. They are not treated as a straight-in final.");
        }

        if (final.Count == 0)
        {
            return Item("Assigned path", "no final recorded", "join a final to the runway", max, max, "The recording never joined a final.");
        }

        var join = final[0];
        var lostJoin = Ramp(Math.Abs(ApproachTrack.CenterlineFt(join, runway)), 200, 1200, max);
        return Item(
            "Assigned path",
            $"joined final {Math.Abs(ApproachTrack.CenterlineFt(join, runway)):0} ft from the centreline",
            "a final lined up with the runway",
            lostJoin,
            max,
            "No coach path was assigned, so the score uses the final that led to this landing.");
    }

    private static ScoreItem Gate(
        IReadOnlyList<FlightSample> established,
        IReadOnlyList<FlightSample> final,
        RunwayEnd runway,
        AircraftProfile aircraft,
        WeatherSnapshot weather,
        double gateFt,
        double max)
    {
        var sample = established.LastOrDefault(s => !s.OnGround && ApproachTrack.HeightAboveRunwayFt(s, runway) <= gateFt + 40 && ApproachTrack.HeightAboveRunwayFt(s, runway) >= gateFt - 80);
        var advice = FlapGuide.For(aircraft, runway, weather);
        var flapTarget = gateFt >= 1000 ? "flaps 10° or more" : advice.SettingText;
        if (sample == null)
        {
            var turningAtGate = final.Any(s => !s.OnGround
                && ApproachTrack.HeightAboveRunwayFt(s, runway) <= gateFt + 40
                && ApproachTrack.HeightAboveRunwayFt(s, runway) >= gateFt - 80
                && !ApproachTrack.EstablishedOnFinal(s, runway));
            if (turningAtGate)
            {
                return Item(
                    $"Stable at {gateFt:0} ft",
                    $"not established on final by {gateFt:0} ft",
                    "stable final",
                    max * 0.4,
                    max,
                    "Centreline is scored after the aircraft is established on final. Downwind, base, and the turn onto final are not used.");
            }

            var joinedBelow = established.Count > 0 && ApproachTrack.HeightAboveRunwayFt(established[0], runway) < gateFt - 80;
            return Item(
                $"Stable at {gateFt:0} ft",
                joinedBelow ? $"joined final below {gateFt:0} ft" : "not flown on final",
                "stable final",
                0,
                max,
                "This gate is scored only after the aircraft is established on final. Downwind and the spawn flap setting are not used.");
        }

        var distance = ApproachTrack.DistanceToThresholdNm(sample, runway);
        var expected = Geo.GlidepathHeightFt(Math.Max(distance, 0.05));
        var height = ApproachTrack.HeightAboveRunwayFt(sample, runway);
        var pathError = height - expected;
        var (slowKt, fastKt) = GateSpeedBand(aircraft, gateFt);
        var center = ApproachTrack.CenterlineFt(sample, runway);
        var lost = GateSpeedLoss(sample.IndicatedAirspeedKt, slowKt, fastKt, max);
        if (Math.Abs(pathError) > 100) lost += max * 0.25;
        if (Math.Abs(center) > 100) lost += max * 0.15;
        lost = Math.Min(max, lost);

        return Item(
            $"Stable at {gateFt:0} ft",
            $"{sample.IndicatedAirspeedKt:0} kt at {distance:0.0} nm, {height:0} ft above the runway, {center:0} ft from centerline, {aircraft.FormatFlaps(sample.FlapsPercent)}",
            $"{slowKt:0} to {fastKt:0} kt, about {expected:0} ft on a 3 degree path, near the centerline, {flapTarget}",
            lost,
            max,
            lost == 0
                ? "The approach was stable at this gate. A higher speed farther out is allowed; the speed window tightens closer to the runway."
                : "Speed, path, or alignment was outside the stable window for this distance. A higher speed farther out is allowed. Flap timing is scored on its own. Downwind and the turn onto final are not included.");
        }

    private static (double SlowKt, double FastKt) GateSpeedBand(AircraftProfile aircraft, double gateFt)
    {
        var target = aircraft.ApproachSpeedKt;
        return gateFt >= 1000
            ? (target - 5, target + 15)
            : (target - 5, target + 10);
    }

    private static double GateSpeedLoss(double speedKt, double slowKt, double fastKt, double max)
    {
        var outside = speedKt < slowKt ? slowKt - speedKt : speedKt > fastKt ? speedKt - fastKt : 0;
        if (outside <= 0) return 0;
        var lost = max * 0.3;
        if (outside > 10) lost += max * 0.2;
        return lost;
    }

    private static ScoreItem LandingFlaps(
        IReadOnlyList<FlightSample> samples,
        IReadOnlyList<FlightSample> final,
        RunwayEnd runway,
        WeatherSnapshot weather,
        AircraftProfile aircraft,
        double max)
    {
        var advice = FlapGuide.For(aircraft, runway, weather);
        var airborne = samples.Where(sample => !sample.OnGround).ToList();
        if (airborne.Count == 0)
        {
            return Item("Landing flaps", "not recorded", advice.SettingText, max * 0.5, max, advice.Reason);
        }

        var touchdown = TouchdownSample.Contact(samples);
        var beforeTouch = airborne.Where(sample => sample.TimeSeconds <= touchdown.TimeSeconds).ToList();
        var gate = beforeTouch.LastOrDefault(sample =>
                ApproachTrack.HeightAboveRunwayFt(sample, runway) <= FlapGuide.LandingFlapsByFt + 40
                && ApproachTrack.HeightAboveRunwayFt(sample, runway) >= FlapGuide.LandingFlapsByFt - 80)
            ?? beforeTouch.LastOrDefault(sample => ApproachTrack.HeightAboveRunwayFt(sample, runway) >= FlapGuide.LateFlapsFt)
            ?? beforeTouch[^1];
        var configured = FlapGuide.LandingSetting(aircraft, gate, advice);
        var usedFull = configured && FlapGuide.FullFlaps(aircraft, gate, advice);
        var need = configured ? FlapGuide.Degrees(aircraft, gate.FlapsPercent) : advice.MinimumDeg;
        var selected = beforeTouch.FirstOrDefault(sample => FlapGuide.AtLeast(aircraft, sample, need));
        var overspeed = aircraft.ApproachSpeedKt >= 110 || aircraft.MaxFlapsDeg <= 0
            ? null
            : beforeTouch.FirstOrDefault(sample =>
            {
                var degrees = FlapGuide.Degrees(aircraft, sample.FlapsPercent);
                return (degrees > 10.6 && sample.IndicatedAirspeedKt > 85)
                    || (degrees > 0.6 && degrees <= 10.6 && sample.IndicatedAirspeedKt > 110);
            });

        var lost = 0.0;
        var timing = "on time";
        string measured;
        if (!configured || selected == null)
        {
            lost += max * 0.75;
            timing = "too late";
            measured = $"{aircraft.FormatFlaps(gate.FlapsPercent)} at {ApproachTrack.HeightAboveRunwayFt(gate, runway):0} ft, landing flaps not set";
        }
        else
        {
            var height = ApproachTrack.HeightAboveRunwayFt(selected, runway);
            var distance = ApproachTrack.DistanceToThresholdNm(selected, runway);
            var onCourse = FlapGuide.OnApproachCourse(selected, runway) || final.Contains(selected);
            measured = $"{aircraft.FormatFlaps(selected.FlapsPercent)} selected at {distance:0.0} nm, {height:0} ft";
            var earlyFull = usedFull && (!onCourse || distance > FlapGuide.FullFlapsEarliestNm + 0.15 || height > FlapGuide.FullFlapsEarliestFt);
            var earlyPartial = !usedFull && onCourse && distance > FlapGuide.FullFlapsEarliestNm + 0.15 && height > FlapGuide.FullFlapsEarliestFt;
            if (earlyFull || earlyPartial)
            {
                lost += max * 0.45;
                timing = "too early";
            }
            else if (height < FlapGuide.LateFlapsFt)
            {
                lost += max * 0.55;
                timing = "too late";
            }
        }

        if (overspeed != null)
        {
            lost += max * 0.35;
        }

        lost = Math.Min(max, lost);
        var target = $"{advice.SettingText} by 500 ft. Full flaps belong on final, by 500 ft, and not before about {FlapGuide.FullFlapsEarliestNm:0} nm";
        var note = timing switch
        {
            "too early" => $"Landing flaps were selected too early. {advice.Reason}",
            "too late" => $"Landing flaps were selected too late. Set them on final, by 500 ft. {advice.Reason}",
            _ => $"Landing flaps were on time. {advice.Reason}"
        };
        if (configured && advice.UsesDegrees && FlapGuide.Degrees(aircraft, gate.FlapsPercent) + 0.6 < advice.RecommendedDeg)
        {
            note += $" {aircraft.FormatFlaps(gate.FlapsPercent)} was acceptable here. {advice.SettingText} is the usual setting.";
        }
        else if (configured && advice.UsesDegrees && FlapGuide.Degrees(aircraft, gate.FlapsPercent) > advice.RecommendedDeg + 1)
        {
            note += $" {aircraft.FormatFlaps(gate.FlapsPercent)} was allowed. {advice.SettingText} is the usual setting in this wind.";
        }
        if (overspeed != null)
        {
            note += $" Flaps were extended above the flap limit speed at {overspeed.IndicatedAirspeedKt:0} kt.";
        }

        return Item("Landing flaps", $"{measured}, {timing}", target, lost, max, note);
    }

    private static ScoreItem Glidepath(IReadOnlyList<FlightSample> samples, RunwayEnd runway, double max)
    {
        var onPath = samples
            .Where(s => !s.OnGround && ApproachTrack.HeightAboveRunwayFt(s, runway) is > 50 and < 1500)
            .ToList();
        if (onPath.Count == 0)
        {
            return Item("Glidepath", "not recorded", "within 150 ft of a 3 degree path", max * 0.5, max, "No final samples.");
        }

        var errors = onPath.Select(s => Math.Abs(ApproachTrack.HeightAboveRunwayFt(s, runway) - Geo.GlidepathHeightFt(Math.Max(ApproachTrack.DistanceToThresholdNm(s, runway), 0.05)))).ToList();
        var mean = errors.Average();
        var lost = Ramp(mean, 40, 250, max);
        return Item(
            "Glidepath",
            $"{mean:0} ft average height error from the 3 degree path",
            "within 40 ft",
            lost,
            max,
            "This is height on established final compared with a 3 degree path. It is not a centreline distance. Downwind, base, and the turn onto final are not included.");
    }

    private static ScoreItem FinalCenterline(IReadOnlyList<FlightSample> samples, RunwayEnd runway, double max)
    {
        var onFinal = samples.Where(s => !s.OnGround && ApproachTrack.HeightAboveRunwayFt(s, runway) is > 30 and <= 500).ToList();
        if (onFinal.Count == 0)
        {
            onFinal = samples.Where(s => !s.OnGround && ApproachTrack.HeightAboveRunwayFt(s, runway) is > 30 and < 800).ToList();
        }
        if (onFinal.Count == 0)
        {
            return Item("Final alignment", "not recorded", "within 25 ft of centerline", max * 0.5, max, "No final samples.");
        }
        var mean = onFinal.Average(s => Math.Abs(ApproachTrack.CenterlineFt(s, runway)));
        var lost = Ramp(mean, 25, Math.Max(runway.WidthFt, 80), max);
        return Item("Final alignment", $"{mean:0} ft average from centerline", "within 25 ft", lost, max, "Alignment after the aircraft is established on final, with the nose lined up with the runway. Downwind, base, and the turn onto final are not included.");
    }

    private static ScoreItem Speed(IReadOnlyList<FlightSample> samples, AircraftProfile aircraft, double max)
    {
        var touchdown = TouchdownSample.Speed(samples);
        var error = touchdown.IndicatedAirspeedKt - aircraft.ApproachSpeedKt;
        var lost = Ramp(Math.Abs(error), 4, 18, max);
        if (touchdown.IndicatedAirspeedKt < aircraft.StallSpeedKt + 5)
        {
            lost = max;
        }
        return Item(
            "Touchdown speed",
            $"{touchdown.IndicatedAirspeedKt:0.0} kt indicated",
            $"{aircraft.ApproachSpeedKt:0} kt indicated, and above {aircraft.StallSpeedKt + 5:0} kt",
            lost,
            max,
            touchdown.IndicatedAirspeedKt < aircraft.StallSpeedKt + 5
                ? "Touchdown speed was close to the stall."
                : "Indicated airspeed from the last airborne sample, at the moment the wheels arrived. This is the same kind of speed as the primary airspeed display.");
    }

    private static ScoreItem Pitch(FlightSample touchdown, AircraftProfile aircraft, double max)
    {
        var lost = Ramp(Math.Abs(touchdown.PitchDeg - aircraft.TargetPitchDeg), 2, 8, max);
        if (touchdown.PitchDeg < 0) lost = max;
        return Item(
            "Touchdown pitch",
            $"{touchdown.PitchDeg:+0.0;-0.0;0.0}° {(touchdown.PitchDeg >= 0 ? "nose up" : "nose down")}",
            $"about {aircraft.TargetPitchDeg:0}° nose up",
            lost,
            max,
            "Positive pitch is nose up. A nose-low touchdown loads the nosewheel.");
    }

    private static ScoreItem Bank(FlightSample touchdown, RunwayEnd runway, WeatherSnapshot weather, AircraftProfile aircraft, double max)
    {
        var (_, cross) = Geo.WindComponents(runway.HeadingTrueDeg, weather.WindDirectionTrueDeg, weather.WindKt);
        var wingLow = Math.Abs(cross) >= 3 && Math.Sign(touchdown.BankDeg) == -Math.Sign(cross) && Math.Abs(touchdown.BankDeg) <= aircraft.MaxTouchdownBankDeg;
        var lost = wingLow ? 0 : Ramp(Math.Abs(touchdown.BankDeg), 2, aircraft.MaxTouchdownBankDeg + 4, max);
        return Item(
            "Touchdown bank",
            Geo.BankText(touchdown.BankDeg),
            Math.Abs(cross) >= 3 ? $"level, or a wing-low correction within {aircraft.MaxTouchdownBankDeg:0}°" : $"within {aircraft.MaxTouchdownBankDeg:0}° of level",
            lost,
            max,
            wingLow ? "The bank matches a wing-low correction for the crosswind." : "Wings close to level at touchdown, unless a wing-low crosswind correction is in use.");
    }

    private static ScoreItem CrosswindCorrection(FlightSample touchdown, RunwayEnd runway, WeatherSnapshot weather, double max)
    {
        var (head, cross) = Geo.WindComponents(runway.HeadingTrueDeg, weather.WindDirectionTrueDeg, weather.WindKt);
        var crab = Geo.HeadingDelta(runway.HeadingTrueDeg, touchdown.HeadingTrueDeg);
        if (Math.Abs(cross) < 3)
        {
            var lostCalm = Ramp(Math.Abs(crab), 3, 12, max);
            return Item("Crosswind correction", $"wind {weather.WindKt:0} kt, crab {crab:0.0} deg", "little crab, wind under 3 kt across", lostCalm, max, "The wind was nearly straight down the runway. The crosswind itself is not a penalty.");
        }

        var crabIntoWind = Math.Sign(crab) == Math.Sign(cross) || Math.Abs(crab) < 1.5;
        var wingLow = Math.Sign(touchdown.BankDeg) == -Math.Sign(cross) || Math.Abs(touchdown.BankDeg) < 1.5;
        var corrected = crabIntoWind || wingLow;
        var lost = corrected ? Ramp(Math.Abs(touchdown.SideslipDeg), 4, 12, max * 0.4) : max * 0.8;
        if (Math.Abs(cross) >= 3 && Math.Abs(crab) < 1 && Math.Abs(touchdown.BankDeg) < 1 && Math.Abs(touchdown.SideslipDeg) > 3)
        {
            lost = max;
        }
        return Item(
            "Crosswind correction",
            $"crosswind {cross:0.0} kt, headwind {head:0.0} kt, crab {crab:0.0} deg, {Geo.BankText(touchdown.BankDeg)}",
            "crab into wind or a wing-low correction",
            Math.Min(max, lost),
            max,
            "The score judges the correction. The crosswind itself does not reduce the score.");
    }

    private static ScoreItem VerticalSpeed(FlightSample touchdown, WeatherSnapshot weather, double max)
    {
        var vs = Math.Abs(Math.Min(touchdown.VerticalSpeedFpm, 0));
        var firm = 180.0;
        var hard = 600.0;
        var lost = Ramp(vs, 120, hard, max);
        if (vs <= 120) lost = 0;
        var gusty = weather.GustKt - weather.WindKt >= 8;
        return Item(
            "Touchdown rate",
            $"{touchdown.VerticalSpeedFpm:0} fpm",
            "at or below 120 fpm is clean; 600 fpm loses the full item",
            lost,
            max,
            gusty
                ? "Gusts are recorded. A hard arrival is still a hard arrival."
                : vs > firm ? "The touchdown was firm." : "Touchdown rate against the ground.");
    }

    private static ScoreItem Load(IReadOnlyList<FlightSample> samples, FlightSample touchdown, double max)
    {
        var window = samples.Where(s => Math.Abs(s.TimeSeconds - touchdown.TimeSeconds) <= 1.0).Select(s => s.GForce).DefaultIfEmpty(touchdown.GForce);
        var peak = window.Max();
        var lost = Ramp(peak, 1.2, 2.0, max);
        return Item("Touchdown G", $"{peak:0.00} G", "at or below 1.20 G", lost, max, "Peak load around touchdown.");
    }

    private static ScoreItem Zone(FlightSample touchdown, RunwayEnd runway, double max)
    {
        var along = ApproachTrack.AlongTrackFt(touchdown, runway);
        var cross = ApproachTrack.CenterlineFt(touchdown, runway);
        var zone = Math.Min(3000, Math.Max(runway.LengthFt / 3.0, 1000));
        var halfWidth = Math.Max(runway.WidthFt, 40) / 2.0;
        var offRunway = Math.Abs(cross) > halfWidth + 10;
        var lost = offRunway || along < -50 || along > zone ? max : 0;
        return Item(
            "Touchdown zone",
            offRunway ? $"{cross:0} ft from the centerline, off the runway" : $"{along:0} ft from the threshold",
            $"on the runway, between the threshold and {zone:0} ft",
            lost,
            max,
            offRunway ? "The wheels touched down beside the runway." : "Touchdown inside the landing zone.");
    }

    private static ScoreItem BounceAndFloat(IReadOnlyList<FlightSample> samples, FlightSample touchdown, double max)
    {
        var after = samples.Where(s => s.TimeSeconds >= touchdown.TimeSeconds).ToList();
        var bounces = 0;
        for (var i = 1; i < after.Count; i++)
        {
            if (after[i - 1].OnGround && !after[i].OnGround) bounces++;
        }

        var before = samples.Where(s => s.TimeSeconds < touchdown.TimeSeconds && !s.OnGround).TakeLast(30).ToList();
        var floated = before.Count(s => s.AltitudeAglFt < 20 && Math.Abs(s.VerticalSpeedFpm) < 80) >= 8;
        var lost = Math.Min(max, bounces * 2.5 + (floated ? 2 : 0));
        return Item("Bounce and float", $"{bounces} bounce(s)" + (floated ? ", floated" : ""), "no bounce, no long float", lost, max, "A bounce or a long float uses runway and unsettles the touchdown.");
    }

    private static double DistanceToThresholdNm(FlightSample sample, RunwayEnd runway)
    {
        return ApproachTrack.DistanceToThresholdNm(sample, runway);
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

    private static double Ramp(double value, double start, double end, double max)
    {
        if (value <= start) return 0;
        if (value >= end) return max;
        return (value - start) / (end - start) * max;
    }

    private static ScoreItem Item(string name, string measured, string target, double lost, double max, string note)
    {
        return new ScoreItem
        {
            Name = name,
            Measured = measured,
            Target = target,
            PointsLost = Math.Round(lost, 1),
            MaxPoints = max,
            Note = note
        };
    }
}
