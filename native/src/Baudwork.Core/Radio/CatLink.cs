using System.Globalization;
using System.IO.Ports;
using System.Net.Sockets;

namespace Baudwork.Core.Radio;

public enum CatProtocol
{
    Simulated,
    Kenwood,
    Yaesu,
    Icom,
    Rigctld,
}

public enum PttMethod
{
    Cat,
    Rts,
    Dtr,
    Gpio,
    Vox,
    None,
}

public sealed record RigSettings(
    string Name,
    PttMethod Ptt,
    CatProtocol Cat,
    string Port,
    int Baud,
    string TcpHost,
    int TcpPort,
    int PollMs)
{
    public static readonly RigSettings Default = new(
        "Simulated rig", PttMethod.Cat, CatProtocol.Simulated, "COM3", 19200,
        "127.0.0.1", 4532, 500);
}

/// <summary>
/// CAT link: Kenwood/Yaesu serial FA/TX/RX, rigctld over TCP, or a simulated
/// link. Icom CI-V is not implemented, so selecting it is refused rather than
/// sending binary frames the app does not understand.
/// </summary>
public sealed class CatLink : IDisposable
{
    private readonly object _gate = new();
    private SerialPort? _serial;
    private TcpClient? _tcp;
    private StreamWriter? _tcpWriter;
    private StreamReader? _tcpReader;
    private bool _simulated;

    public bool IsConnected
    {
        get
        {
            lock (_gate) return _simulated || (_serial?.IsOpen ?? false) || (_tcp?.Connected ?? false);
        }
    }

    public string LastMessage { get; private set; } = "";

    /// <summary>How long a rigctld readback may wait for a reply before the link is closed.</summary>
    /// <remarks>The effective wait is capped at <see cref="MaximumReadTimeout"/>.</remarks>
    public TimeSpan ReadTimeout { get; set; } = TimeSpan.FromSeconds(2);

    public static readonly TimeSpan MaximumReadTimeout = TimeSpan.FromSeconds(10);

    public async Task ConnectAsync(RigSettings settings, CancellationToken cancellationToken = default)
    {
        await DisconnectAsync();
        LastMessage = "";

        if (settings.Cat == CatProtocol.Simulated && settings.Ptt is not (PttMethod.Rts or PttMethod.Dtr))
        {
            _simulated = true;
            LastMessage = "Simulated link open. Frequency and PTT commands are accepted locally.";
            return;
        }

        if (settings.Cat == CatProtocol.Icom)
            throw new NotSupportedException(
                "Icom CI-V is not implemented. Use rigctld/Hamlib with CAT PTT, or Simulated CAT with RTS/DTR for PTT-only keying.");

        if (settings.Cat == CatProtocol.Rigctld)
        {
            var client = new TcpClient();
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(3));
                await client.ConnectAsync(settings.TcpHost, settings.TcpPort, timeout.Token);
                _tcp = client;
                _tcpWriter = new StreamWriter(client.GetStream()) { AutoFlush = true, NewLine = "\n" };
                _tcpReader = new StreamReader(client.GetStream());
                LastMessage = $"rigctld connected at {settings.TcpHost}:{settings.TcpPort}.";
                return;
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        var port = new SerialPort(settings.Port, settings.Baud, Parity.None, 8, StopBits.One)
        {
            ReadTimeout = 800,
            WriteTimeout = 800,
            DtrEnable = false,
            RtsEnable = false,
        };
        port.Open();
        _serial = port;
        _simulated = settings.Cat == CatProtocol.Simulated;
        LastMessage = settings.Cat == CatProtocol.Simulated
            ? $"Serial port {settings.Port} open for {settings.Ptt} PTT."
            : $"Serial port {settings.Port} open at {settings.Baud} baud.";
    }

    public Task SetFrequencyAsync(long hz, CancellationToken cancellationToken = default)
    {
        var rounded = Math.Clamp(hz, 0, 999_999_999);
        return SendAsync(ProtocolCommand(rounded), cancellationToken);
    }

    public Task SetPttAsync(bool transmit, RigSettings settings, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (settings.Ptt is PttMethod.None or PttMethod.Vox) return Task.CompletedTask;
            if (settings.Ptt == PttMethod.Gpio)
                throw new NotSupportedException("GPIO PTT is not available on this Windows build.");
            if (settings.Ptt is PttMethod.Rts or PttMethod.Dtr)
            {
                if (_serial is { IsOpen: true })
                {
                    if (settings.Ptt == PttMethod.Rts) _serial.RtsEnable = transmit;
                    else _serial.DtrEnable = transmit;
                }
                else if (_simulated)
                {
                    LastMessage = $"Simulated {settings.Ptt.ToString().ToUpperInvariant()} PTT {(transmit ? "on" : "off")}.";
                }
                else
                {
                    throw new InvalidOperationException(
                        $"{settings.Ptt.ToString().ToUpperInvariant()} PTT needs an open serial port; connect the rig first.");
                }
                return Task.CompletedTask;
            }
        }

        var command = settings.Cat == CatProtocol.Rigctld
            ? transmit ? "T 1" : "T 0"
            : transmit ? "TX;" : "RX;";
        return SendAsync(command, cancellationToken);
    }

    public async Task<long?> ReadFrequencyAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConnected) return null;
        if (_simulated) return null;

        var writer = _tcpWriter;
        var reader = _tcpReader;
        if (writer is not null && reader is not null)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var wait = ReadTimeout > TimeSpan.Zero
                ? (ReadTimeout < MaximumReadTimeout ? ReadTimeout : MaximumReadTimeout)
                : TimeSpan.FromSeconds(2);
            timeout.CancelAfter(wait);
            try
            {
                await writer.WriteLineAsync("f".AsMemory(), timeout.Token);
                var line = await reader.ReadLineAsync(timeout.Token);
                if (line is null)
                {
                    await DisconnectAsync();
                    LastMessage = "rigctld closed the connection during a frequency read.";
                    return null;
                }
                return long.TryParse(line.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var hz)
                    ? hz
                    : null;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A dead rigctld process must not leave the UI waiting forever;
                // close the stream so a late reply cannot confuse the next read.
                await DisconnectAsync();
                LastMessage = "rigctld frequency read timed out; the link was closed.";
                return null;
            }
        }

        var serial = _serial;
        if (serial is null) return null;
        try
        {
            serial.DiscardInBuffer();
            serial.Write("FA;");
            var reply = serial.ReadTo(";");
            return ParseFrequencyReply(reply);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    private string ProtocolCommand(long hz)
    {
        if (_simulated) return $"FA{hz:D9};";
        if (_tcpWriter is not null) return $"F {hz}";
        return $"FA{hz.ToString("D9", CultureInfo.InvariantCulture)};";
    }

    private Task SendAsync(string command, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_simulated)
            {
                LastMessage = $"Simulated command: {command}";
                return Task.CompletedTask;
            }
            if (_tcpWriter is not null)
            {
                _tcpWriter.WriteLine(command);
                LastMessage = $"Sent {command}";
                return Task.CompletedTask;
            }
            if (_serial is { IsOpen: true })
            {
                _serial.Write(command);
                LastMessage = $"Sent {command}";
                return Task.CompletedTask;
            }
            throw new InvalidOperationException("The CAT link is closed.");
        }
    }

    public static string FrequencyCommand(long hz)
        => $"FA{Math.Clamp(hz, 0, 999_999_999).ToString("D9", CultureInfo.InvariantCulture)};";

    public static long? ParseFrequencyReply(string reply)
    {
        var text = reply.Trim().TrimEnd(';');
        if (!text.StartsWith("FA", StringComparison.OrdinalIgnoreCase)) return null;
        var digits = text[2..];
        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var hz)
            ? hz
            : null;
    }

    public static IReadOnlyList<string> Sentences(string buffer)
        => buffer.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public async Task DisconnectAsync()
    {
        _simulated = false;
        _tcpReader?.Dispose();
        _tcpReader = null;
        _tcpWriter?.Dispose();
        _tcpWriter = null;
        _tcp?.Dispose();
        _tcp = null;
        if (_serial is not null)
        {
            try
            {
                if (_serial.IsOpen) _serial.Close();
            }
            catch
            {
                // Port already gone.
            }
            _serial.Dispose();
            _serial = null;
        }
        LastMessage = "Link closed.";
        await Task.CompletedTask;
    }

    public void Dispose()
    {
        _tcpReader?.Dispose();
        _tcpWriter?.Dispose();
        _tcp?.Dispose();
        _serial?.Dispose();
    }
}
