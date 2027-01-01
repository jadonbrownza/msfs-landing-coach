using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MsfsLandingCoach.Core;

namespace MsfsLandingCoach;

internal sealed class AppSettings
{
    public int ScoreMinimum { get; set; } = 90;
    public int ScoreMaximum { get; set; } = 100;
    public string Continent { get; set; } = "";
    public string Country { get; set; } = "";
    public string AirportSize { get; set; } = "";
    public string Daylight { get; set; } = "";
    public string OpenAiModel { get; set; } = "gpt-4.1-mini";
    public string OpenAiKeyProtected { get; set; } = "";
    public bool HasOpenAiKey => !string.IsNullOrWhiteSpace(OpenAiKeyProtected);
    public bool UseRandomDefaults { get; set; }
    public bool AtcSurprises { get; set; }
    public bool StartImmediately { get; set; }
    public bool MatchGlideHeight { get; set; } = true;
    public bool ShowMfdRoute { get; set; }
    public bool ContinuationMode { get; set; }
    public bool CelebrationSound { get; set; } = true;
    public string Pattern { get; set; } = "Straight-in";
    public int? WindowLeft { get; set; }
    public int? WindowTop { get; set; }
    public int? WindowWidth { get; set; }
    public int? WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }
    public int SidebarWidth { get; set; } = 220;
    public bool SidebarCollapsed { get; set; }

    public string? GetOpenAiKey()
    {
        if (string.IsNullOrWhiteSpace(OpenAiKeyProtected)) return null;
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(OpenAiKeyProtected), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return null;
        }
    }

    public void SetOpenAiKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            OpenAiKeyProtected = "";
            return;
        }
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), null, DataProtectionScope.CurrentUser);
        OpenAiKeyProtected = Convert.ToBase64String(bytes);
    }
}

internal static class AppStorage
{
    public static string Root { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MsfsLandingCoach");
    public static string DatabasePath => Path.Combine(Root, "landings.db");
    public static string SettingsPath => Path.Combine(Root, "settings.json");

    public static void Ensure()
    {
        Directory.CreateDirectory(Root);
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS landing (
                id INTEGER PRIMARY KEY,
                touchdown_utc TEXT NOT NULL,
                aircraft TEXT,
                airport TEXT,
                runway TEXT,
                score INTEGER,
                grade TEXT,
                debrief TEXT,
                ai_debrief TEXT,
                weather_json TEXT,
                score_json TEXT,
                report_json TEXT
            );
            """;
        cmd.ExecuteNonQuery();
        try
        {
            cmd.CommandText = "ALTER TABLE landing ADD COLUMN report_json TEXT";
            cmd.ExecuteNonQuery();
        }
        catch (SqliteException)
        {
            // The column is already there on a database created by this version.
        }
    }

    public static AppSettings LoadSettings()
    {
        Ensure();
        if (!File.Exists(SettingsPath)) return new AppSettings();
        var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath)) ?? new AppSettings();
        if (settings.SidebarWidth < 168 || settings.SidebarWidth > 360) settings.SidebarWidth = 220;
        settings.ScoreMinimum = Math.Clamp(settings.ScoreMinimum, 0, 100);
        settings.ScoreMaximum = 100;
        return settings;
    }

    public static void SaveSettings(AppSettings settings)
    {
        Ensure();
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static long SaveLanding(string aircraft, string airport, string runway, LandingScore score, string debrief, string? aiDebrief, WeatherSnapshot weather, LandingReport report)
    {
        Ensure();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO landing (touchdown_utc, aircraft, airport, runway, score, grade, debrief, ai_debrief, weather_json, score_json, report_json)
            VALUES ($utc, $aircraft, $airport, $runway, $score, $grade, $debrief, $ai, $weather, $scoreJson, $report);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$report", JsonSerializer.Serialize(report, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("$aircraft", aircraft);
        cmd.Parameters.AddWithValue("$airport", airport);
        cmd.Parameters.AddWithValue("$runway", runway);
        cmd.Parameters.AddWithValue("$score", score.Score);
        cmd.Parameters.AddWithValue("$grade", score.Grade);
        cmd.Parameters.AddWithValue("$debrief", debrief);
        cmd.Parameters.AddWithValue("$ai", (object?)aiDebrief ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$weather", JsonSerializer.Serialize(weather));
        cmd.Parameters.AddWithValue("$scoreJson", JsonSerializer.Serialize(score));
        return (long)(cmd.ExecuteScalar() ?? 0L);
    }

    public static List<HistoryRow> LoadHistory()
    {
        Ensure();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id, touchdown_utc, aircraft, airport, runway, score, grade, debrief, ai_debrief, report_json FROM landing ORDER BY id DESC LIMIT 200";
        using var reader = cmd.ExecuteReader();
        var rows = new List<HistoryRow>();
        while (reader.Read())
        {
            rows.Add(new HistoryRow
            {
                Id = reader.GetInt64(0),
                TouchdownUtc = reader.GetString(1),
                Aircraft = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Airport = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Runway = reader.IsDBNull(4) ? "" : reader.GetString(4),
                Score = reader.GetInt32(5),
                Grade = reader.IsDBNull(6) ? "" : reader.GetString(6),
                Debrief = reader.IsDBNull(7) ? "" : reader.GetString(7),
                AiDebrief = reader.IsDBNull(8) ? "" : reader.GetString(8),
                ReportJson = reader.FieldCount > 9 && !reader.IsDBNull(9) ? reader.GetString(9) : ""
            });
        }
        return rows;
    }

    private static SqliteConnection Open()
    {
        var db = new SqliteConnection($"Data Source={DatabasePath}");
        db.Open();
        return db;
    }
}

internal sealed class HistoryRow
{
    public long Id { get; set; }
    public string TouchdownUtc { get; set; } = "";
    public string Aircraft { get; set; } = "";
    public string Airport { get; set; } = "";
    public string Runway { get; set; } = "";
    public int Score { get; set; }
    public string Grade { get; set; } = "";
    public string Debrief { get; set; } = "";
    public string AiDebrief { get; set; } = "";
    public string ReportJson { get; set; } = "";
}
