using System.Text;

namespace MsfsLandingCoach.Core;

public static class DebriefWriter
{
    public static string Write(
        LandingScore score,
        AirportLayout airport,
        RunwayEnd runway,
        WeatherSnapshot weather,
        AircraftProfile aircraft,
        IReadOnlyList<TechniqueTip>? techniques = null)
    {
        var (head, cross) = Geo.WindComponents(runway.HeadingTrueDeg, weather.WindDirectionTrueDeg, weather.WindKt);
        var text = new StringBuilder();
        text.AppendLine(score.Summary);
        text.AppendLine($"Wind {weather.WindDirectionTrueDeg:0}° at {weather.WindKt:0} kt, headwind {head:0.0} kt, crosswind {cross:0.0} kt.");

        var lost = score.Items.Where(i => i.PointsLost > 0.2).OrderByDescending(i => i.PointsLost).Take(3).ToList();
        if (lost.Count == 0)
        {
            text.AppendLine("The scored items stayed inside their targets. Keep the same picture on the next approach.");
        }
        else
        {
            text.AppendLine("Next focus: " + string.Join(", ", lost.Select(item => item.Name.ToLowerInvariant())) + ".");
            text.AppendLine("The score table has the measured values, and the techniques above are the practice for those items.");
        }

        if (score.WentAroundRecommended)
        {
            text.AppendLine("The approach was not stable enough. A go-around and another final is the better next attempt.");
        }

        return text.ToString().Trim();
    }

    public static string WriteStats(LandingScore score, LandingReport report)
    {
        var text = new StringBuilder();
        text.AppendLine($"Score {score.Score}, {score.Grade}.");
        if (!string.IsNullOrWhiteSpace(score.Summary)) text.AppendLine(score.Summary);
        text.AppendLine($"Touchdown {report.VerticalSpeedFpm:0} fpm, {report.GLoad:0.00} G, pitch {report.PitchDeg:0.0}°, bank {Geo.BankText(report.BankDeg)}.");
        text.AppendLine($"Airspeed {report.IndicatedAirspeedKt:0} kt indicated, ground speed {report.GroundSpeedKt:0} kt, heading {report.HeadingTrueDeg:0}°, crab {report.CrabDeg:0.0}°, sideslip {report.SideslipDeg:0.0}°.");
        text.AppendLine($"Centreline {report.CenterlineFt:0} ft, touchdown {report.TouchdownDistanceFt:0} ft, {(report.InTouchdownZone ? "in the zone" : "outside the zone")}, {report.BounceCount} bounce{(report.BounceCount == 1 ? "" : "s")}.");
        text.AppendLine($"Wind {report.WindDirectionTrueDeg:0}° at {report.WindKt:0} kt, headwind {report.HeadwindKt:0.0} kt, crosswind {report.CrosswindKt:0.0} kt.");

        var lost = score.Items.Where(i => i.PointsLost > 0.2).OrderByDescending(i => i.PointsLost).Take(3).ToList();
        if (lost.Count > 0)
        {
            text.AppendLine("Largest point losses: " + string.Join(", ", lost.Select(item => $"{item.Name.ToLowerInvariant()} ({item.PointsLost:0.0})")) + ".");
        }

        if (score.WentAroundRecommended)
        {
            text.AppendLine("The approach was not stable enough for a normal landing.");
        }

        return text.ToString().Trim();
    }

    public static string FactsJson(
        LandingScore score,
        AirportLayout airport,
        RunwayEnd runway,
        WeatherSnapshot weather,
        AircraftProfile aircraft,
        string builtInDebrief)
    {
        var payload = new
        {
            instruction = "Coach a beginner pilot. Use only the numbers in this record. Do not invent measurements. Say whether the landing was clean. Mention weather and runway context. For each weak item, give one real-world technique a flight instructor would use, such as looking at the far end of the runway and using rudder to stay straight. Give the next practice focus.",
            airport = airport.Ident,
            airportName = airport.Name,
            runway = runway.Ident,
            runwayElevationFt = runway.ElevationFt,
            runwaySlopeDeg = runway.SlopeDeg,
            aircraft = aircraft.Title,
            approachSpeedKt = aircraft.ApproachSpeedKt,
            weather,
            score = score.Score,
            grade = score.Grade,
            summary = score.Summary,
            items = score.Items,
            builtInDebrief
        };
        return System.Text.Json.JsonSerializer.Serialize(payload);
    }
}
