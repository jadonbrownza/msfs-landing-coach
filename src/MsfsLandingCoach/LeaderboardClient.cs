using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MsfsLandingCoach.Core;

namespace MsfsLandingCoach;

internal sealed class LeaderboardClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public string BaseUrl { get; } = ReleaseConfig.ApiBaseUrl;

    public async Task<JsonElement> GetBoardAsync(string airport, string? family, int limit = 50)
    {
        var url = $"{BaseUrl}/v1/boards/{Uri.EscapeDataString(airport.ToUpperInvariant())}?limit={Math.Clamp(limit, 1, 50)}";
        if (!string.IsNullOrWhiteSpace(family) && !string.Equals(family, "any", StringComparison.OrdinalIgnoreCase))
        {
            url += "&family=" + Uri.EscapeDataString(family) + "&aircraftFamily=" + Uri.EscapeDataString(family);
        }
        return await GetJsonAsync(url, null);
    }

    public async Task<JsonElement> GetFamiliesAsync(string airport)
    {
        return await GetJsonAsync($"{BaseUrl}/v1/boards/{Uri.EscapeDataString(airport.ToUpperInvariant())}/families", null);
    }

    public async Task<JsonElement> GetEntryAsync(string airport, string id)
    {
        return await GetJsonAsync($"{BaseUrl}/v1/boards/{Uri.EscapeDataString(airport.ToUpperInvariant())}/entries/{Uri.EscapeDataString(id)}", null);
    }

    public async Task<AuthTokens> SignInAsync(string provider, Action<string> openBrowser)
    {
        using var loopback = new LoopbackListener();
        var turnstile = await CollectTurnstileAsync(loopback, openBrowser);
        var ticket = await PostJsonAsync("/v1/turnstile/ticket", new { token = turnstile }, null);
        var ticketValue = ticket.GetProperty("ticket").GetString() ?? "";
        var verifier = CreateVerifier();
        var challenge = CreateChallenge(verifier);
        var start = $"{BaseUrl}/v1/auth/{provider}/start?ticket={Uri.EscapeDataString(ticketValue)}&redirect={Uri.EscapeDataString(loopback.CallbackUrl)}&challenge={Uri.EscapeDataString(challenge)}";
        openBrowser(start);
        var query = await loopback.WaitAsync(TimeSpan.FromMinutes(5));
        if (query.TryGetValue("error", out var error) && !string.IsNullOrWhiteSpace(error))
        {
            throw new InvalidOperationException(query.GetValueOrDefault("message") ?? error);
        }
        if (!query.TryGetValue("code", out var code) || string.IsNullOrWhiteSpace(code))
        {
            throw new InvalidOperationException("Sign-in did not return a code.");
        }

        var exchanged = await PostJsonAsync("/v1/auth/exchange", new { code, verifier }, null);
        return ReadTokens(exchanged);
    }

    public async Task<AuthTokens> RefreshAsync(AuthTokens tokens)
    {
        var json = await PostJsonAsync("/v1/auth/refresh", new { refreshToken = tokens.RefreshToken }, null);
        var next = ReadTokens(json);
        if (string.IsNullOrWhiteSpace(next.RefreshToken)) next.RefreshToken = tokens.RefreshToken;
        if (string.IsNullOrWhiteSpace(next.Provider)) next.Provider = tokens.Provider;
        return next;
    }

    public async Task LogoutAsync(AuthTokens tokens)
    {
        try { await PostJsonAsync("/v1/auth/logout", new { }, tokens.AccessToken); }
        catch { }
    }

    public async Task<JsonElement> MeAsync(string accessToken) => await GetJsonAsync(BaseUrl + "/v1/me", accessToken);

    public async Task<JsonElement> SaveCallsignAsync(string accessToken, string callsign)
    {
        try
        {
            return await SendJsonAsync(HttpMethod.Patch, "/v1/me", new { callsign }, accessToken);
        }
        catch
        {
            return await SendJsonAsync(HttpMethod.Put, "/v1/me/callsign", new { callsign }, accessToken);
        }
    }

    public async Task DeleteAccountAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, BaseUrl + "/v1/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await Http.SendAsync(request);
        await EnsureSuccess(response);
    }

    public async Task<string> SubmitAsync(AuthTokens tokens, LandingRecord record, Action<string> openBrowser)
    {
        using var loopback = new LoopbackListener();
        var turnstile = await CollectTurnstileAsync(loopback, openBrowser);
        var gzip = record.ToGzip();
        if (gzip.Length > 8 * 1024 * 1024) throw new InvalidOperationException("This landing record is larger than 8 MB.");
        var start = await PostJsonAsync("/v1/submissions", new
        {
            airport = record.AirportIdent,
            runway = record.RunwayIdent,
            aircraftTitle = record.AircraftTitle,
            aircraftFamily = record.AircraftFamily,
            score = record.ClaimedScore,
            grade = record.ClaimedGrade,
            windKt = record.Weather.WindKt,
            wind = record.Weather.WindKt,
            appVersion = record.AppVersion,
            coachVersion = record.AppVersion,
            scorerVersion = record.ScorerVersion,
            coachStarted = record.CoachStarted,
            freeFlight = record.FreeFlight,
            crash = record.Crash,
            touchdownUtc = record.TouchdownUtc,
            recordBytes = gzip.Length,
            recordSha256 = LandingRecord.Sha256Hex(gzip),
            turnstileToken = turnstile,
            weather = record.Weather,
            profile = record.Profile,
            runwayGeometry = record.Runway,
            setup = record.Setup,
            crashSummary = record.CrashSummary
        }, tokens.AccessToken);

        var submissionId = start.GetProperty("submissionId").GetString() ?? start.GetProperty("id").GetString() ?? "";
        if (string.IsNullOrWhiteSpace(submissionId)) throw new InvalidOperationException("The server did not return a submission id.");

        if (start.TryGetProperty("uploadUrl", out var uploadUrl) && uploadUrl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(uploadUrl.GetString()))
        {
            using var put = new HttpRequestMessage(HttpMethod.Put, uploadUrl.GetString());
            put.Content = new ByteArrayContent(gzip);
            put.Content.Headers.ContentType = new MediaTypeHeaderValue("application/gzip");
            using var uploaded = await Http.SendAsync(put);
            await EnsureSuccess(uploaded);
        }
        else
        {
            using var put = new HttpRequestMessage(HttpMethod.Put, $"{BaseUrl}/v1/submissions/{submissionId}/record");
            put.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
            put.Content = new ByteArrayContent(gzip);
            put.Content.Headers.ContentType = new MediaTypeHeaderValue("application/gzip");
            using var uploaded = await Http.SendAsync(put);
            await EnsureSuccess(uploaded);
        }

        await PostJsonAsync($"/v1/submissions/{submissionId}/complete", new { }, tokens.AccessToken);
        return submissionId;
    }

    public async Task<byte[]> DownloadRecordingAsync(string accessToken, string submissionId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/v1/records/{Uri.EscapeDataString(submissionId)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await Http.SendAsync(request);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            using var fallback = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/v1/submissions/{Uri.EscapeDataString(submissionId)}/recording");
            fallback.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var second = await Http.SendAsync(fallback);
            await EnsureSuccess(second);
            return await second.Content.ReadAsByteArrayAsync();
        }
        await EnsureSuccess(response);
        return await response.Content.ReadAsByteArrayAsync();
    }

    private async Task<string> CollectTurnstileAsync(LoopbackListener loopback, Action<string> openBrowser)
    {
        var url = $"{BaseUrl}/turnstile?redirect={Uri.EscapeDataString(loopback.CallbackUrl)}";
        openBrowser(url);
        var query = await loopback.WaitAsync(TimeSpan.FromMinutes(3));
        if (query.TryGetValue("error", out var error) && !string.IsNullOrWhiteSpace(error))
        {
            throw new InvalidOperationException(query.GetValueOrDefault("message") ?? error);
        }
        if (!query.TryGetValue("token", out var token) || string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Turnstile did not return a token.");
        }
        return token;
    }

    private async Task<JsonElement> GetJsonAsync(string url, string? accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(accessToken)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await Http.SendAsync(request);
        return await ReadJson(response);
    }

    private Task<JsonElement> PostJsonAsync(string path, object body, string? accessToken) =>
        SendJsonAsync(HttpMethod.Post, path, body, accessToken);

    private async Task<JsonElement> SendJsonAsync(HttpMethod method, string path, object body, string? accessToken)
    {
        using var request = new HttpRequestMessage(method, path.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? path : BaseUrl + path);
        if (!string.IsNullOrWhiteSpace(accessToken)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new StringContent(JsonSerializer.Serialize(body, _json), Encoding.UTF8, "application/json");
        using var response = await Http.SendAsync(request);
        return await ReadJson(response);
    }

    private async Task<JsonElement> ReadJson(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(ReadError(text, response.ReasonPhrase));
        }
        if (string.IsNullOrWhiteSpace(text)) return JsonDocument.Parse("{}").RootElement.Clone();
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var text = await response.Content.ReadAsStringAsync();
        throw new InvalidOperationException(ReadError(text, response.ReasonPhrase));
    }

    private static string ReadError(string text, string? fallback)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.TryGetProperty("message", out var message)) return message.GetString() ?? fallback ?? "Request failed.";
            if (doc.RootElement.TryGetProperty("error", out var error)) return error.GetString() ?? fallback ?? "Request failed.";
        }
        catch
        {
        }
        return string.IsNullOrWhiteSpace(text) ? (fallback ?? "Request failed.") : text;
    }

    private static AuthTokens ReadTokens(JsonElement json) => new()
    {
        AccessToken = json.GetProperty("accessToken").GetString() ?? "",
        RefreshToken = json.TryGetProperty("refreshToken", out var refresh) ? refresh.GetString() ?? "" : "",
        ExpiresUtc = json.TryGetProperty("expiresUtc", out var exp) ? exp.GetString() ?? "" : "",
        Provider = json.TryGetProperty("provider", out var provider) ? provider.GetString() ?? "" : "",
        Callsign = json.TryGetProperty("callsign", out var callsign) && callsign.ValueKind == JsonValueKind.String ? callsign.GetString() ?? "" : ""
    };

    private static string CreateVerifier()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Base64Url(bytes);
    }

    private static string CreateChallenge(string verifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        return Base64Url(hash);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
