namespace MsfsLandingCoach.Core;

public static class AircraftProfiles
{
    public static string FamilyKey(string title)
    {
        var name = title ?? "";
        if (Contains(name, "172") || Contains(name, "Cessna 172")) return "cessna-172";
        if (Contains(name, "152")) return "cessna-152";
        if (Contains(name, "Bonanza") || Contains(name, "Baron") || Contains(name, "DA40") || Contains(name, "DA62") || Contains(name, "SR22"))
            return "light-single";
        if (Contains(name, "737") || Contains(name, "A320") || Contains(name, "A319") || Contains(name, "A321") || Contains(name, "747") || Contains(name, "777") || Contains(name, "787"))
            return "jet-airliner";
        var slug = Slug(name);
        return string.IsNullOrWhiteSpace(slug) ? "other" : "other-" + slug;
    }

    public static AircraftProfile ForTitle(string title, double? stallSpeedKt, double? suggestedRunwayFt)
    {
        var profile = new AircraftProfile { Title = title };
        var name = title ?? "";

        if (Contains(name, "172") || Contains(name, "Cessna 172"))
        {
            profile.ApproachSpeedKt = 65;
            profile.StallSpeedKt = 48;
            profile.MinRunwayFt = 2500;
            profile.TargetPitchDeg = 5;
            SetLightFlaps(profile, 30, "This aircraft has flap settings 0°, 10°, 20°, and 30°. 10° on downwind and 20° on base are normal. 30° full is the usual landing setting, selected on final by 500 ft. 20° is common in gusts or a strong crosswind.");
        }
        else if (Contains(name, "152"))
        {
            profile.ApproachSpeedKt = 60;
            profile.StallSpeedKt = 43;
            profile.MinRunwayFt = 2200;
            profile.TargetPitchDeg = 5;
            SetLightFlaps(profile, 30, "This aircraft has flap settings 0°, 10°, 20°, and 30°. 30° full is the usual landing setting.");
        }
        else if (Contains(name, "Bonanza") || Contains(name, "Baron") || Contains(name, "DA40") || Contains(name, "DA62") || Contains(name, "SR22"))
        {
            profile.ApproachSpeedKt = 80;
            profile.StallSpeedKt = 60;
            profile.MinRunwayFt = 3500;
            profile.TargetPitchDeg = 3;
        }
        else if (Contains(name, "737") || Contains(name, "A320") || Contains(name, "A319") || Contains(name, "A321") || Contains(name, "747") || Contains(name, "777") || Contains(name, "787"))
        {
            profile.ApproachSpeedKt = 140;
            profile.StallSpeedKt = 115;
            profile.MinRunwayFt = 7000;
            profile.TargetPitchDeg = 3;
            profile.MaxTouchdownBankDeg = 4;
        }
        else if (stallSpeedKt is > 20)
        {
            profile.StallSpeedKt = stallSpeedKt.Value;
            profile.ApproachSpeedKt = Math.Round(stallSpeedKt.Value * 1.3);
            profile.MinRunwayFt = profile.ApproachSpeedKt >= 110 ? 6000 : 3000;
        }

        if (suggestedRunwayFt is > 1000)
        {
            profile.MinRunwayFt = Math.Max(profile.MinRunwayFt, suggestedRunwayFt.Value);
        }

        if (profile.LandingFlapsDeg <= 0 && profile.ApproachSpeedKt < 110)
        {
            profile.LandingFlapsNote = "Use the landing flap setting for this aircraft. Spawn flaps at 0% are expected; extend them before the 500 ft gate.";
        }
        else if (profile.ApproachSpeedKt >= 110)
        {
            profile.LandingFlapsNote = "Use the landing flap setting published for this aircraft.";
        }

        return profile;
    }

    private static void SetLightFlaps(AircraftProfile profile, double fullDeg, string note)
    {
        profile.MaxFlapsDeg = fullDeg;
        profile.LandingFlapsDeg = fullDeg;
        profile.LandingFlapsNote = note;
    }

    private static bool Contains(string title, string token)
    {
        return title.Contains(token, StringComparison.OrdinalIgnoreCase);
    }

    private static string Slug(string title)
    {
        var chars = title.Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
        var slug = new string(chars);
        while (slug.Contains("--", StringComparison.Ordinal)) slug = slug.Replace("--", "-", StringComparison.Ordinal);
        slug = slug.Trim('-');
        return slug.Length > 48 ? slug[..48].Trim('-') : slug;
    }
}
