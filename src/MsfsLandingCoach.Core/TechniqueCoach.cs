namespace MsfsLandingCoach.Core;

public sealed class TechniqueTip
{
    public string Fault { get; set; } = "";
    public string Technique { get; set; } = "";
    public string Why { get; set; } = "";
}

public static class TechniqueCoach
{
    public static List<TechniqueTip> ForLanding(LandingScore score, LandingReport report, AircraftProfile aircraft)
    {
        var tips = new List<TechniqueTip>();
        foreach (var item in score.Items.Where(item => item.PointsLost > 0.2).OrderByDescending(item => item.PointsLost))
        {
            var tip = TipFor(item, report, aircraft);
            if (tip != null && tips.All(existing => existing.Fault != tip.Fault)) tips.Add(tip);
        }

        if (tips.Count == 0)
        {
            tips.Add(new TechniqueTip
            {
                Fault = "Keep the same standard",
                Technique = "On the next final, pick an aiming point, hold the approach speed with pitch, and use small power changes to stay on the path. In the flare, look at the far end of the runway.",
                Why = "A repeatable picture is what makes a good landing repeatable."
            });
        }

        if (score.WentAroundRecommended)
        {
            tips.Insert(0, GoAround());
        }

        return tips;
    }

    public static string Format(IEnumerable<TechniqueTip> tips)
    {
        var lines = new List<string> { "Techniques to practise:" };
        foreach (var tip in tips)
        {
            lines.Add($"- {tip.Fault}: {tip.Technique} {tip.Why}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static TechniqueTip? TipFor(ScoreItem item, LandingReport report, AircraftProfile aircraft)
    {
        if (item.Name is "Final alignment" || item.Name.StartsWith("Stable", StringComparison.Ordinal) && item.Measured.Contains("from centerline") && Math.Abs(report.CenterlineFt) > 20)
        {
            return Centerline();
        }

        if (item.Name == "Landing flaps") return Flaps(item);
        if (item.Name == "Crosswind correction") return Crosswind();
        if (item.Name is "Assigned path" or "Start conditions") return Pattern();
        if (item.Name == "Glidepath" || item.Name.StartsWith("Stable", StringComparison.Ordinal)) return Path();
        if (item.Name == "Touchdown speed")
        {
            var slow = report.IndicatedAirspeedKt < aircraft.ApproachSpeedKt;
            return new TechniqueTip
            {
                Fault = slow ? "Touchdown speed too low" : "Touchdown speed too high",
                Technique = slow
                    ? $"Trim for about {aircraft.ApproachSpeedKt:0} kt on final and leave the trim alone in the flare. If the speed is decaying, add a little power rather than pulling harder."
                    : "Set the approach speed earlier and trim for it. In the flare, let the speed bleed off instead of flying the aircraft onto the runway.",
                Why = "A stable speed gives you a predictable flare. Too little speed leaves no margin. Too much speed uses runway."
            };
        }

        if (item.Name is "Touchdown rate" or "Touchdown G")
        {
            return new TechniqueTip
            {
                Fault = "Firm touchdown",
                Technique = "Start the flare as the runway begins to widen, and move your look point to the far end. Raise the nose gradually and hold the aircraft just off the surface while the speed decays. Do not force it down, and do not pull suddenly at the last moment.",
                Why = "The flare changes the descent into flight just above the runway. A late or abrupt pull is what makes the arrival firm."
            };
        }

        if (item.Name == "Touchdown pitch")
        {
            return new TechniqueTip
            {
                Fault = "Touchdown attitude",
                Technique = "Touch down on the main wheels with the nose slightly up. Keep holding the nose off after the mains touch, and let the nosewheel settle as the speed falls. Do not push the nose down to stick the landing.",
                Why = "A nose-low touchdown loads the nosewheel and can start a bounce."
            };
        }

        if (item.Name == "Touchdown bank")
        {
            return new TechniqueTip
            {
                Fault = "Wings at touchdown",
                Technique = "Level the wings before the wheels touch, unless you are holding a deliberate wing-low correction for a crosswind. Keep that correction small enough that the wingtip stays clear.",
                Why = "An unintended wing-low touchdown puts the side load on one main wheel."
            };
        }

        if (item.Name == "Touchdown zone")
        {
            return new TechniqueTip
            {
                Fault = "Touchdown point",
                Technique = "Aim at the aiming-point markings and fly the aircraft down to them. If you float past the touchdown zone, or you are going to land long, go around rather than forcing it on.",
                Why = "The touchdown zone leaves runway remaining to stop."
            };
        }

        if (item.Name == "Bounce and float")
        {
            return new TechniqueTip
            {
                Fault = "Bounce or float",
                Technique = "If the aircraft skips back up, hold the landing attitude and let it settle. Do not push the nose down. If the bounce is high or the aircraft is drifting, go around.",
                Why = "A bounce that is chased with the stick usually gets worse."
            };
        }

        return null;
    }

    private static TechniqueTip Centerline() => new()
    {
        Fault = "Staying on the centreline",
        Technique = "Look at the far end of the runway, not at the nose. Use the rudder to keep the nose pointing straight down the runway, and use a small amount of bank to move the aircraft back over the centreline. Make the correction early, then take it out.",
        Why = "The centreline stays under you when the aircraft is tracking the runway direction. If the nose is wandering, the aircraft will drift even while you are busy with the stick."
    };

    private static TechniqueTip Flaps(ScoreItem item)
    {
        var early = item.Measured.Contains("too early", StringComparison.OrdinalIgnoreCase);
        var late = item.Measured.Contains("too late", StringComparison.OrdinalIgnoreCase);
        return new TechniqueTip
        {
            Fault = early ? "Landing flaps too early" : late ? "Landing flaps too late" : "Landing flap setting",
            Technique = early
                ? "Keep the first flap settings for slowing down. Select the landing flap setting on final, once the landing is assured, and not out at the start of a long final."
                : late
                    ? "Finish the landing flap setting on final, before 500 ft. A flap change close to the runway unsettles the speed and the path."
                    : "Use the flap setting that matches the wind and the runway. In a strong crosswind, use the smallest setting the runway length allows.",
            Why = "Flap timing changes drag and approach speed. Early full flaps make a long final harder to hold. Late flaps leave the aircraft unconfigured close to the ground."
        };
    }

    private static TechniqueTip Crosswind() => new()
    {
        Fault = "Crosswind correction",
        Technique = "On final, crab the nose into the wind so the aircraft tracks the centreline. Just before touchdown, use rudder to align the nose with the runway and lower the upwind wing enough to stop the drift. Keep that wing-low picture through the touchdown so the upwind main wheel touches first.",
        Why = "The crab keeps you on the centreline. The wing-low sideslip stops the drift at the moment the wheels take the side load."
    };

    private static TechniqueTip Pattern() => new()
    {
        Fault = "Flying the assigned path",
        Technique = "Fly the leg you were given. On downwind, stay parallel to the runway at pattern height. Turn onto base, then onto final, and only then fly the 3 degree path to the runway.",
        Why = "Downwind and base are not a straight-in final. The landing score follows the assigned path, then the final and the touchdown."
    };

    private static TechniqueTip Path() => new()
    {
        Fault = "Holding a stable approach",
        Technique = "Farther out, a higher speed is fine while you close on the runway. Slow toward the approach speed on final. Choose an aiming point and keep it fixed in the windscreen. If the aiming point moves up, you are going low: add a little power. If it moves down, you are high: reduce a little power. Use pitch to hold the approach speed. Be stable by 500 ft, or go around.",
        Why = "On a normal final, pitch sets the speed and power sets the descent. Changing both at once is what makes the path wander."
    };

    private static TechniqueTip GoAround() => new()
    {
        Fault = "Unstable approach",
        Technique = "Go around while you still have height and speed. Add power, stop the descent, then clean up in stages once the aircraft is climbing. A go-around is a normal landing technique.",
        Why = "If speed, path, or alignment is still moving around below 500 ft, continuing is no longer the safe choice."
    };
}
