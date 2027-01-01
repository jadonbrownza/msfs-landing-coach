using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace MsfsLandingCoach;

internal sealed class PanelServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _cancel = new();
    private readonly Func<object> _state;
    private readonly Func<string, Task> _command;
    public int Port { get; }

    public PanelServer(int port, Func<object> state, Func<string, Task> command)
    {
        Port = port;
        _state = state;
        _command = command;
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
    }

    public void Start()
    {
        _listener.Start();
        _ = Task.Run(AcceptLoop);
    }

    public void Dispose()
    {
        _cancel.Cancel();
        if (_listener.IsListening) _listener.Stop();
        _listener.Close();
    }

    private async Task AcceptLoop()
    {
        while (!_cancel.IsCancellationRequested)
        {
            HttpListenerContext context;
            try { context = await _listener.GetContextAsync(); }
            catch { break; }

            if (!context.Request.IsWebSocketRequest)
            {
                context.Response.StatusCode = 404;
                context.Response.Close();
                continue;
            }

            _ = Task.Run(() => HandleSocket(context));
        }
    }

    private async Task HandleSocket(HttpListenerContext context)
    {
        var socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
        var buffer = new byte[4096];
        try
        {
            while (socket.State == WebSocketState.Open && !_cancel.IsCancellationRequested)
            {
                var json = JsonSerializer.Serialize(_state());
                var bytes = Encoding.UTF8.GetBytes(json);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, _cancel.Token);

                var receive = socket.ReceiveAsync(buffer, _cancel.Token);
                var finished = await Task.WhenAny(receive, Task.Delay(500, _cancel.Token));
                if (finished == receive)
                {
                    var result = await receive;
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    using var doc = JsonDocument.Parse(message);
                    if (doc.RootElement.TryGetProperty("cmd", out var cmd))
                    {
                        await _command(cmd.GetString() ?? "");
                    }
                }
            }
        }
        catch
        {
            // The panel reconnects on its own.
        }
    }
}

internal static class PanelInstaller
{
    public static string CommunityFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft Flight Simulator 2024", "Packages", "Community");

    public static string Install()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "panel", "msfs-landing-coach-panel");
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("The panel files are missing from the app folder.");
        var target = Path.Combine(CommunityFolder, "msfs-landing-coach-panel");
        CopyDirectory(source, target);
        return target;
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var dest = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, true);
        }
    }
}
