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
    public string SessionProtected { get; set; } = "";
    public bool HasSession => !string.IsNullOrWhiteSpace(SessionProtected);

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

    public AuthTokens? GetSession()
    {
        if (string.IsNullOrWhiteSpace(SessionProtected)) return null;
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(SessionProtected), null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<AuthTokens>(Encoding.UTF8.GetString(bytes));
        }
        catch
        {
            return null;
        }
    }

    public void SetSession(AuthTokens? tokens)
    {
        if (tokens == null || string.IsNullOrWhiteSpace(tokens.RefreshToken))
        {
            SessionProtected = "";
            return;
        }
        var json = JsonSerializer.Serialize(tokens);
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
        SessionProtected = Convert.ToBase64String(bytes);
    }
}

internal sealed class AuthTokens
{
    public string AccessToken { get; set; } = "";
    public string RefreshToken { get; set; } = "";
    public string ExpiresUtc { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Callsign { get; set; } = "";
}

internal static class AppStorage
{
    public static string Root { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MsfsLandingCoach");
    public static string DatabasePath => Path.Combine(Root, "landings.db");
    public static string SettingsPath => Path.Combine(Root, "settings.json");
    public static string RecordingsPath => Path.Combine(Root, "recordings");

    public static void Ensure()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(RecordingsPath);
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
        AddColumn(cmd, "report_json TEXT");
        AddColumn(cmd, "record_schema INTEGER");
        AddColumn(cmd, "samples_json TEXT");
        AddColumn(cmd, "record_json TEXT");
        AddColumn(cmd, "aircraft_family TEXT");
        AddColumn(cmd, "app_version TEXT");
        AddColumn(cmd, "scorer_version TEXT");
        AddColumn(cmd, "coach_started INTEGER");
        AddColumn(cmd, "free_flight INTEGER");
        AddColumn(cmd, "crash INTEGER");
        AddColumn(cmd, "submitted_id TEXT");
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

    public static long SaveLanding(string aircraft, string airport, string runway, LandingScore score, string debrief, string? aiDebrief, WeatherSnapshot weather, LandingReport report, LandingRecord? record = null)
    {
        Ensure();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO landing (
                touchdown_utc, aircraft, airport, runway, score, grade, debrief, ai_debrief, weather_json, score_json, report_json,
                record_schema, samples_json, record_json, aircraft_family, app_version, scorer_version, coach_started, free_flight, crash)
            VALUES (
                $utc, $aircraft, $airport, $runway, $score, $grade, $debrief, $ai, $weather, $scoreJson, $report,
                $schema, $samples, $record, $family, $app, $scorer, $coach, $free, $crash);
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
        cmd.Parameters.AddWithValue("$schema", record?.RecordSchema ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$samples", record == null ? DBNull.Value : JsonSerializer.Serialize(record.Samples, LandingRecord.JsonOptions));
        cmd.Parameters.AddWithValue("$record", record == null ? DBNull.Value : record.ToJson());
        cmd.Parameters.AddWithValue("$family", record?.AircraftFamily ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$app", record?.AppVersion ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$scorer", record?.ScorerVersion ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$coach", record == null ? DBNull.Value : record.CoachStarted ? 1 : 0);
        cmd.Parameters.AddWithValue("$free", record == null ? DBNull.Value : record.FreeFlight ? 1 : 0);
        cmd.Parameters.AddWithValue("$crash", record == null ? DBNull.Value : record.Crash ? 1 : 0);
        var id = (long)(cmd.ExecuteScalar() ?? 0L);
        if (record != null)
        {
            File.WriteAllBytes(RecordingFile(id), record.ToGzip());
        }
        return id;
    }

    public static List<HistoryRow> LoadHistory()
    {
        Ensure();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id, touchdown_utc, aircraft, airport, runway, score, grade, debrief, ai_debrief, report_json,
                   record_json, submitted_id
            FROM landing ORDER BY id DESC LIMIT 200
            """;
        using var reader = cmd.ExecuteReader();
        var rows = new List<HistoryRow>();
        while (reader.Read())
        {
            var recordJson = reader.FieldCount > 10 && !reader.IsDBNull(10) ? reader.GetString(10) : "";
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
                ReportJson = reader.FieldCount > 9 && !reader.IsDBNull(9) ? reader.GetString(9) : "",
                CanSubmit = !string.IsNullOrWhiteSpace(recordJson),
                SubmittedId = reader.FieldCount > 11 && !reader.IsDBNull(11) ? reader.GetString(11) : ""
            });
        }
        return rows;
    }

    public static HistoryRow? LoadHistoryRow(long id)
    {
        return LoadHistory().FirstOrDefault(row => row.Id == id);
    }

    public static LandingRecord? LoadRecord(long id)
    {
        Ensure();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT record_json FROM landing WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        var json = cmd.ExecuteScalar() as string;
        if (string.IsNullOrWhiteSpace(json))
        {
            var file = RecordingFile(id);
            if (!File.Exists(file)) return null;
            return LandingRecord.FromGzip(File.ReadAllBytes(file));
        }
        return LandingRecord.FromJson(json);
    }

    public static void MarkSubmitted(long id, string submissionId)
    {
        Ensure();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE landing SET submitted_id = $sid WHERE id = $id";
        cmd.Parameters.AddWithValue("$sid", submissionId);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public static string RecordingFile(long id) => Path.Combine(RecordingsPath, id + ".json.gz");

    private static void AddColumn(SqliteCommand cmd, string definition)
    {
        try
        {
            cmd.CommandText = "ALTER TABLE landing ADD COLUMN " + definition;
            cmd.ExecuteNonQuery();
        }
        catch (SqliteException)
        {
            // The column is already there on a database created by this version.
        }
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
    public bool CanSubmit { get; set; }
    public string SubmittedId { get; set; } = "";
}
