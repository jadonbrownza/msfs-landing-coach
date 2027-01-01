namespace MsfsLandingCoach.Core;

public static class FuelLoad
{
    public static double ArrivalFraction(string? title, Random random)
    {
        var (low, high) = Band(title);
        return Math.Round(low + random.NextDouble() * (high - low), 2);
    }

    public static int Percent(double fraction) => (int)Math.Round(Clamp(fraction) * 100);

    public static double TankQuantity(double capacityGallons, double fraction)
    {
        if (capacityGallons <= 0) return 0;
        return capacityGallons * Clamp(fraction);
    }

    public static double Clamp(double fraction) => Math.Clamp(fraction, 0.15, 1.0);

    public static (double Low, double High) Band(string? title)
    {
        return IsAirliner(title) ? (0.20, 0.40) : (0.45, 0.70);
    }

    public static bool IsAirliner(string? title)
    {
        var name = title ?? "";
        return Contains(name, "737") || Contains(name, "747") || Contains(name, "757") || Contains(name, "767")
            || Contains(name, "777") || Contains(name, "787") || Contains(name, "A220") || Contains(name, "A319")
            || Contains(name, "A320") || Contains(name, "A321") || Contains(name, "A330") || Contains(name, "A350")
            || Contains(name, "A380") || Contains(name, "E190") || Contains(name, "E195") || Contains(name, "CRJ")
            || Contains(name, "MD-11") || Contains(name, "MD11");
    }

    private static bool Contains(string title, string token)
    {
        return title.Contains(token, StringComparison.OrdinalIgnoreCase);
    }
}
