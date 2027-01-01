using System.Globalization;
using System.Text;

namespace MsfsLandingCoach.Core;

public static class DirectRoutePlan
{
    public static string Build(string destinationIdent, double startLatitude, double startLongitude, double startAltitudeFt, double destinationAltitudeFt)
    {
        var ident = destinationIdent.Trim().ToUpperInvariant();
        var xml = new StringBuilder();
        xml.AppendLine("<SimBase.Document>");
        xml.AppendLine("  <FlightPlan.FlightPlan>");
        xml.AppendLine($"    <Title>Direct to {ident}</Title>");
        xml.AppendLine($"    <Descr>Direct route to {ident}</Descr>");
        xml.AppendLine("    <FPType>VFR</FPType>");
        xml.AppendLine($"    <CruisingAlt>{Math.Max(1000, Math.Round(startAltitudeFt)).ToString(CultureInfo.InvariantCulture)}</CruisingAlt>");
        xml.AppendLine("    <AppVersion>");
        xml.AppendLine("      <AppVersionMajor>12</AppVersionMajor>");
        xml.AppendLine("    </AppVersion>");
        xml.AppendLine($"    <DestinationID>{ident}</DestinationID>");
        xml.AppendLine("    <ATCWaypoint id=\"START\">");
        xml.AppendLine("      <ATCWaypointType>User</ATCWaypointType>");
        xml.AppendLine($"      <WorldPosition>{WorldPosition(startLatitude, startLongitude, startAltitudeFt)}</WorldPosition>");
        xml.AppendLine("      <ICAO>");
        xml.AppendLine("        <ICAOIdent>START</ICAOIdent>");
        xml.AppendLine("      </ICAO>");
        xml.AppendLine("    </ATCWaypoint>");
        xml.AppendLine($"    <ATCWaypoint id=\"{ident}\">");
        xml.AppendLine("      <ATCWaypointType>Airport</ATCWaypointType>");
        xml.AppendLine("      <ICAO>");
        xml.AppendLine($"        <ICAOIdent>{ident}</ICAOIdent>");
        xml.AppendLine("      </ICAO>");
        xml.AppendLine("    </ATCWaypoint>");
        xml.AppendLine("  </FlightPlan.FlightPlan>");
        xml.AppendLine("</SimBase.Document>");
        return xml.ToString();
    }

    public static string WorldPosition(double latitude, double longitude, double altitudeFt)
    {
        return $"{Dms(latitude, true)}, {Dms(longitude, false)},{SignedAltitude(altitudeFt)}";
    }

    private static string Dms(double value, bool latitude)
    {
        var hemisphere = latitude ? (value >= 0 ? "N" : "S") : (value >= 0 ? "E" : "W");
        var absolute = Math.Abs(value);
        var degrees = (int)Math.Floor(absolute);
        var minutesFull = (absolute - degrees) * 60;
        var minutes = (int)Math.Floor(minutesFull);
        var seconds = (minutesFull - minutes) * 60;
        return $"{hemisphere}{degrees}° {minutes}' {seconds.ToString("00.00", CultureInfo.InvariantCulture)}\"";
    }

    private static string SignedAltitude(double altitudeFt)
    {
        var rounded = (int)Math.Round(altitudeFt);
        return rounded < 0 ? $"-{Math.Abs(rounded):000000.00}" : $"+{rounded:000000.00}";
    }
}
