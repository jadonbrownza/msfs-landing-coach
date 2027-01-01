using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace MsfsLandingCoach;

internal static class OpenAiDebrief
{
    public static async Task<IReadOnlyList<string>> ListModelsAsync(string apiKey)
    {
        using var client = Client(apiKey);
        using var response = await client.GetAsync("https://api.openai.com/v1/models");
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(body);
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("data").EnumerateArray()
            .Select(x => x.GetProperty("id").GetString() ?? "")
            .Where(id => id.Contains("gpt", StringComparison.OrdinalIgnoreCase) || id.StartsWith("o", StringComparison.OrdinalIgnoreCase))
            .OrderBy(id => id)
            .ToList();
    }

    public static async Task<string> WriteAsync(string apiKey, string model, string factsJson)
    {
        using var client = Client(apiKey);
        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = new object[]
            {
                new { role = "system", content = "You are a calm flight instructor for a beginner. Use only the supplied measurements. Do not invent numbers. When something was weak, give the real technique used in training: look at the far end of the runway, rudder to stay straight, pitch for speed, power for the path, and a go-around when the approach is unstable. Write short paragraphs." },
                new { role = "user", content = factsJson }
            }
        };
        if (!IsReasoningModel(model))
        {
            payload["temperature"] = 0.3;
        }

        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("https://api.openai.com/v1/chat/completions", content);
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(body);
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
    }

    private static bool IsReasoningModel(string model)
    {
        return model.StartsWith("o1", StringComparison.OrdinalIgnoreCase)
            || model.StartsWith("o3", StringComparison.OrdinalIgnoreCase)
            || model.StartsWith("o4", StringComparison.OrdinalIgnoreCase)
            || model.Contains("reason", StringComparison.OrdinalIgnoreCase);
    }

    private static HttpClient Client(string apiKey)
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return client;
    }
}
