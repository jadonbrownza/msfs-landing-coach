using System.Xml.Linq;

namespace MsfsLandingCoach.Core;

public static class PauseKeybind
{
    public const string ActionName = "KEY_ACTIVE_PAUSE_TOGGLE";

    public static string? ReadProfile(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml) || !xml.Contains(ActionName, StringComparison.Ordinal)) return null;
        XDocument doc;
        try { doc = XDocument.Parse(Wrap(xml)); }
        catch { return null; }

        var device = doc.Descendants("Device").FirstOrDefault();
        var action = doc.Descendants("Action").FirstOrDefault(node => (string?)node.Attribute("ActionName") == ActionName);
        if (action == null) return null;

        var chords = new[] { "Primary", "Secondary" }
            .Select(name => Chord(action.Element(name)))
            .Where(chord => !string.IsNullOrWhiteSpace(chord))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (chords.Count == 0) return null;
        var keyboard = string.Equals((string?)device?.Attribute("DeviceName"), "Keyboard", StringComparison.OrdinalIgnoreCase);
        return (keyboard ? "K|" : "D|") + string.Join(" or ", chords);
    }

    public static string? Choose(IEnumerable<string?> profiles)
    {
        var parsed = profiles.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item!).ToList();
        var keyboard = parsed.FirstOrDefault(item => item.StartsWith("K|", StringComparison.Ordinal));
        var chosen = keyboard ?? parsed.FirstOrDefault();
        return chosen == null ? null : chosen[2..];
    }

    public static string StartFlyingPrompt(string? keys) =>
        string.IsNullOrWhiteSpace(keys)
            ? "Press your unpause button to start flying"
            : "Press " + keys + " to start flying";

    public static string UnpauseHint(string? keys) =>
        string.IsNullOrWhiteSpace(keys)
            ? "your unpause button or Start flying"
            : keys + " or Start flying";

    public static IReadOnlyList<string> PrimaryKeys(string? keys)
    {
        if (string.IsNullOrWhiteSpace(keys)) return ["P"];
        var first = keys.Split(" or ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(first)) return ["P"];
        var parts = first.Split(" + ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? ["P"] : parts;
    }

    private static string? Chord(XElement? slot)
    {
        if (slot == null) return null;
        var keys = slot.Elements("KEY")
            .Select(key => Pretty((string?)key.Attribute("Information")))
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .ToList();
        return keys.Count == 0 ? null : string.Join(" + ", keys);
    }

    private static string Wrap(string xml)
    {
        var body = xml.Trim();
        if (body.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
        {
            var end = body.IndexOf("?>", StringComparison.Ordinal);
            if (end >= 0) body = body[(end + 2)..];
        }
        return "<Root>" + body + "</Root>";
    }

    private static string Pretty(string? information)
    {
        if (string.IsNullOrWhiteSpace(information)) return "";
        var key = information.Trim();
        return key.Length == 1 ? key.ToUpperInvariant() : key;
    }
}
