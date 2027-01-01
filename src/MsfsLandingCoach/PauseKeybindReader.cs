using Microsoft.Win32;
using MsfsLandingCoach.Core;

namespace MsfsLandingCoach;

internal static class PauseKeybindReader
{
    private static DateTime _readAt = DateTime.MinValue;
    private static string? _keys = "P";
    private static bool _known;

    public static string? Keys()
    {
        if (_known && DateTime.UtcNow - _readAt < TimeSpan.FromSeconds(5)) return _keys;
        _readAt = DateTime.UtcNow;
        _known = true;
        var files = ProfileFiles().ToList();
        if (files.Count == 0)
        {
            _keys = "P";
            return _keys;
        }

        var parsed = new List<string?>();
        var foundPauseAction = false;
        foreach (var file in files.OrderByDescending(File.GetLastWriteTimeUtc))
        {
            try
            {
                var xml = File.ReadAllText(file);
                if (xml.Contains(PauseKeybind.ActionName, StringComparison.Ordinal)) foundPauseAction = true;
                parsed.Add(PauseKeybind.ReadProfile(xml));
            }
            catch { }
        }

        var chosen = PauseKeybind.Choose(parsed);
        _keys = chosen ?? (foundPauseAction ? null : "P");
        return _keys;
    }

    public static IReadOnlyList<string> PrimaryKeys() => PauseKeybind.PrimaryKeys(Keys());

    public static string StartFlyingPrompt() => PauseKeybind.StartFlyingPrompt(Keys());

    public static string UnpauseHint() => PauseKeybind.UnpauseHint(Keys());

    private static IEnumerable<string> ProfileFiles()
    {
        foreach (var folder in ProfileFolders())
        {
            if (!Directory.Exists(folder)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(folder, "inputprofile*", SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var file in files)
            {
                if (file.Contains(".bak", StringComparison.OrdinalIgnoreCase)) continue;
                yield return file;
            }
        }

        foreach (var folder in StoreFolders())
        {
            if (!Directory.Exists(folder)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var file in files)
            {
                if (LooksLikeProfile(file)) yield return file;
            }
        }
    }

    private static IEnumerable<string> ProfileFolders()
    {
        var steam = SteamPath();
        if (!string.IsNullOrWhiteSpace(steam))
        {
            var userdata = Path.Combine(steam, "userdata");
            if (Directory.Exists(userdata))
            {
                foreach (var user in Directory.EnumerateDirectories(userdata))
                    yield return Path.Combine(user, "2537590", "remote");
            }
        }
    }

    private static IEnumerable<string> StoreFolders()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(local, @"Packages\Microsoft.Limitless_8wekyb3d8bbwe\SystemAppData\wgs");
    }

    private static string? SteamPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var path = key?.GetValue("SteamPath") as string;
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path)) return path;
        }
        catch { }

        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        return Directory.Exists(fallback) ? fallback : null;
    }

    private static bool LooksLikeProfile(string file)
    {
        try
        {
            var info = new FileInfo(file);
            if (info.Length < 40 || info.Length > 2_000_000) return false;
            using var stream = File.OpenRead(file);
            Span<byte> buffer = stackalloc byte[64];
            var read = stream.Read(buffer);
            var start = System.Text.Encoding.UTF8.GetString(buffer[..read]);
            return start.Contains("<?xml", StringComparison.OrdinalIgnoreCase) || start.Contains("<FriendlyName", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }
}
