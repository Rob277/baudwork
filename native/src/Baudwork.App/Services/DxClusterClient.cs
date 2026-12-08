using System.Net.Sockets;
using Baudwork.Core.Dx;

namespace Baudwork.App.Services;

/// <summary>
/// A small DX Spider / AR-Cluster telnet client. It stays out of the UI thread:
/// status and spot events are raised from the read loop and the view model
/// marshals them to Avalonia.
/// </summary>
public sealed class DxClusterClient : IDisposable
{
    private readonly object _gate = new();
    private TcpClient? _client;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private bool _disposed;

    public event Action<string>? StatusChanged;
    public event Action<DxSpot>? SpotReceived;

    public bool IsConnected { get; private set; }
    public string Status { get; private set; } = "Not connected";

    public Task ConnectAsync(DxFeedSettings settings)
    {
        lock (_gate)
        {
            if (_loop is { IsCompleted: false }) return Task.CompletedTask;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _loop = Task.Run(() => RunAsync(settings, token), token);
        }
        return Task.CompletedTask;
    }

    public async Task DisconnectAsync()
    {
        CancellationTokenSource? cts;
        TcpClient? client;
        Task? loop;
        lock (_gate)
        {
            cts = _cts;
            client = _client;
            loop = _loop;
            _cts = null;
            _client = null;
            _loop = null;
        }

        try { cts?.Cancel(); } catch { }
        try { client?.Close(); } catch { }
        if (loop is not null)
        {
            try { await loop; } catch { }
        }
        cts?.Dispose();
        IsConnected = false;
        Publish("Disconnected.");
    }

    private async Task RunAsync(DxFeedSettings settings, CancellationToken token)
    {
        var host = settings.Host.Trim();
        if (host.Length == 0 || settings.Port is < 1 or > 65535)
        {
            Publish("Enter a cluster host and port, then connect.");
            return;
        }

        while (!token.IsCancellationRequested)
        {
            TcpClient? client = null;
            try
            {
                Publish($"Connecting to {host}:{settings.Port}…");
                client = new TcpClient();
                lock (_gate) _client = client;

                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(token, timeout.Token))
                    await client.ConnectAsync(host, settings.Port, linked.Token);

                IsConnected = true;
                Publish($"Connected to {host}:{settings.Port}.");

                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream);
                using var writer = new StreamWriter(stream) { AutoFlush = true, NewLine = "\r\n" };

                var login = string.IsNullOrWhiteSpace(settings.LoginCallsign) ? "N0CALL" : settings.LoginCallsign.Trim();
                // Some clusters ignore input sent before the prompt; the prompt
                // handler below sends it again, which is harmless.
                await writer.WriteLineAsync(login.AsMemory(), token);

                while (!token.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(token);
                    if (line is null) break;
                    await HandleLineAsync(line, writer, login, token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Publish("Cluster: " + ex.Message);
            }
            finally
            {
                IsConnected = false;
                try { client?.Close(); } catch { }
                client?.Dispose();
                lock (_gate)
                {
                    if (ReferenceEquals(_client, client)) _client = null;
                }
            }

            if (token.IsCancellationRequested) break;
            if (!settings.AutoReconnect)
            {
                Publish("Disconnected.");
                break;
            }

            Publish("Reconnecting in 10 s…");
            try { await Task.Delay(TimeSpan.FromSeconds(10), token); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task HandleLineAsync(string line, StreamWriter writer, string login, CancellationToken token)
    {
        var text = line.Trim();
        if (text.Length == 0) return;

        if (text.Contains("login:", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("enter your call", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("enter your callsign", StringComparison.OrdinalIgnoreCase))
        {
            await writer.WriteLineAsync(login.AsMemory(), token);
            Publish("Login sent; waiting for the cluster banner.");
            return;
        }

        if (DxSpotParser.TryParse(text, out var spot))
        {
            SpotReceived?.Invoke(spot);
            return;
        }

        if (text.StartsWith("Hello", StringComparison.OrdinalIgnoreCase))
            Publish(text);
        else if (text.Contains("invalid", StringComparison.OrdinalIgnoreCase) ||
                 text.Contains("busy", StringComparison.OrdinalIgnoreCase) ||
                 text.Contains("error", StringComparison.OrdinalIgnoreCase))
            Publish(text);
    }

    private void Publish(string status)
    {
        Status = status;
        StatusChanged?.Invoke(status);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _cts?.Cancel(); } catch { }
        try { _client?.Close(); } catch { }
        _cts?.Dispose();
        _client?.Dispose();
    }
}
