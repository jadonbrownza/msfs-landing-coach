using System.Net;
using System.Text;

namespace MsfsLandingCoach;

internal sealed class LoopbackListener : IDisposable
{
    private readonly HttpListener _listener = new();
    public int Port { get; }
    public string CallbackUrl => $"http://127.0.0.1:{Port}/callback";

    public LoopbackListener()
    {
        Port = FreePort();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Start();
    }

    public async Task<Dictionary<string, string>> WaitAsync(TimeSpan timeout, CancellationToken cancel = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        linked.CancelAfter(timeout);
        var contextTask = _listener.GetContextAsync();
        var completed = await Task.WhenAny(contextTask, Task.Delay(Timeout.Infinite, linked.Token)).ConfigureAwait(false);
        if (completed != contextTask)
        {
            throw new TimeoutException("The browser sign-in did not return in time.");
        }

        var context = await contextTask.ConfigureAwait(false);
        var query = ParseQuery(context.Request.Url?.Query ?? "");
        var html = "<html><body style='font-family:Segoe UI,sans-serif;background:#10141a;color:#e7edf2;padding:32px'><h1>MSFS Landing Coach</h1><p>You can close this tab and return to the coach.</p></body></html>";
        var bytes = Encoding.UTF8.GetBytes(html);
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
        context.Response.Close();
        return query;
    }

    public void Dispose()
    {
        try { _listener.Stop(); } catch { }
        try { _listener.Close(); } catch { }
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var trimmed = query.StartsWith('?') ? query[1..] : query;
        foreach (var part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            var key = Uri.UnescapeDataString(pair[0]);
            var value = pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : "";
            result[key] = value;
        }
        return result;
    }
}
