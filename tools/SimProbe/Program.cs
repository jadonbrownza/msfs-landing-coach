using MsfsLandingCoach;
using MsfsLandingCoach.Core;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static async Task Main()
    {
        using var form = new Form { ShowInTaskbar = false, WindowState = FormWindowState.Minimized, Opacity = 0 };
        form.Show();
        using var sim = new SimConnectSession();
        sim.Connect(form.Handle);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (sim.Latest == null && DateTime.UtcNow < deadline)
        {
            sim.ReceiveMessage();
            Application.DoEvents();
            Thread.Sleep(50);
        }

        if (sim.Latest == null)
        {
            Console.WriteLine("NO_AIRCRAFT_DATA");
            return;
        }

        var snap = sim.Latest;
        Console.WriteLine($"AIRCRAFT {snap.Title}");
        Console.WriteLine($"POSITION {snap.Latitude:F4},{snap.Longitude:F4} MSL {snap.AltitudeMslFt:F0} AGL {snap.AltitudeAglFt:F0} IAS {snap.IndicatedAirspeedKt:F1} GND {snap.OnGround}");
        Console.WriteLine($"WIND {snap.WindDirectionTrueDeg:F0}/{snap.WindKt:F1} ATC_RWY '{snap.AtcLandingRunway}'");

        var airportTask = sim.RequestAirportAsync("FAOR");
        while (!airportTask.IsCompleted)
        {
            sim.ReceiveMessage();
            Application.DoEvents();
            Thread.Sleep(20);
        }

        var airport = await airportTask;
        Console.WriteLine($"FAOR {airport.Name} elev {airport.ElevationFt:F0} ft magvar {airport.MagneticVariationDeg:F1} runways {airport.Runways.Count}");
        foreach (var runway in airport.Runways)
        {
            Console.WriteLine($"RWY {runway.Ident} hdg {runway.HeadingTrueDeg:F1} elev {runway.ElevationFt:F0} len {runway.LengthFt:F0} land {runway.LandingAllowed} closed {runway.Closed} ils {runway.HasIls}");
        }

        var profile = AircraftProfiles.ForTitle(snap.Title, null, snap.SuggestedRunwayFt);
        var choice = RunwaySelector.Choose(airport, snap.ToWeather(), profile, snap.AtcLandingRunway);
        var setup = ApproachPlanner.ProperDefaults(airport, choice.Runway, profile, choice.Reason);
        Console.WriteLine($"CHOICE {choice.Runway.Ident} {choice.Reason}");
        Console.WriteLine($"SETUP AGL {setup.HeightAboveRunwayFt:F0} MSL {setup.SeaLevelAltitudeFt:F0} dist {setup.DistanceNm:F1}");
    }
}
