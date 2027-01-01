using System.Text.RegularExpressions;

namespace MsfsLandingCoach.Core;

public static class CallsignRules
{
    private static readonly Regex Allowed = new("^[A-Za-z0-9][A-Za-z0-9 _.-]{1,22}[A-Za-z0-9]$", RegexOptions.CultureInvariant);

    public static bool TryNormalize(string? callsign, out string normalized, out string error)
    {
        normalized = "";
        error = "";
        var value = (callsign ?? "").Trim();
        if (value.Length < 3 || value.Length > 24)
        {
            error = "A callsign must be 3 to 24 characters.";
            return false;
        }

        if (!Allowed.IsMatch(value))
        {
            error = "A callsign can use letters, numbers, spaces, dots, hyphens, and underscores.";
            return false;
        }

        normalized = value;
        return true;
    }

    public static string NormalizeKey(string callsign) => callsign.Trim().ToLowerInvariant();
}
