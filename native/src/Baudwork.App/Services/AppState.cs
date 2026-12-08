using Baudwork.Core.Data;
using Baudwork.Core.Log;
using Baudwork.Core.Radio;

namespace Baudwork.App.Services;

public sealed class AudioSettings
{
    public string InputDevice { get; set; } = "";
    public string OutputDevice { get; set; } = "";
    public double InputLevel { get; set; } = 80;
    public double OutputLevel { get; set; } = 70;
    public double Drive { get; set; } = 50;
    public int SampleRate { get; set; } = 48000;
    public int BufferSize { get; set; } = 512;
    public string Format { get; set; } = "wave";
    public bool Waterfall { get; set; } = true;
    public double WaterfallZoom { get; set; } = 1;
    public double WaterfallSeconds { get; set; } = 15;
}

public sealed class Prefs
{
    public string Callsign { get; set; } = "";
    public string Grid { get; set; } = "";
    public VfoMode VfoMode { get; set; } = VfoMode.Dial;
    public string DefaultModeId { get; set; } = "psk31";
    public string DefaultBand { get; set; } = "20m";
    public bool UtcClock { get; set; } = true;
    public bool ConfirmTransmit { get; set; }
}

public sealed class RigConfig
{
    public string Name { get; set; } = "Simulated rig";
    public PttMethod Ptt { get; set; } = PttMethod.Cat;
    public CatProtocol Cat { get; set; } = CatProtocol.Simulated;
    public string Port { get; set; } = "COM3";
    public int Baud { get; set; } = 19200;
    public string TcpHost { get; set; } = "127.0.0.1";
    public int TcpPort { get; set; } = 4532;
    public int GpioPin { get; set; } = 17;
    public int PollMs { get; set; } = 500;
    public int PttLeadMs { get; set; } = 300;

    public RigSettings ToSettings() => new(
        Name, Ptt, Cat, Port, Baud, TcpHost, TcpPort, PollMs);
}

public sealed class DxFeedSettings
{
    public string Host { get; set; } = "dxc.k1ttt.net";
    public int Port { get; set; } = 7373;
    public string LoginCallsign { get; set; } = "";
    public bool AutoReconnect { get; set; } = true;
}

public sealed class Bookmark
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string ModeId { get; set; } = "psk31";
    public string Band { get; set; } = "20m";
    public long DialHz { get; set; }
    public VfoMode Vfo { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Macro
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Text { get; set; } = "";
}

public sealed class Spot
{
    public string Id { get; set; } = "";
    public string Call { get; set; } = "";
    public double FreqHz { get; set; }
    public string ModeId { get; set; } = "ft8";
    public string Band { get; set; } = "20m";
    public string Spotter { get; set; } = "local";
    public string Comment { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class PersistedState
{
    public int Version { get; set; } = 1;
    public Prefs Prefs { get; set; } = new();
    public AudioSettings Audio { get; set; } = new();
    public RigConfig Rig { get; set; } = new();
    public DxFeedSettings DxFeed { get; set; } = new();
    public List<Bookmark> Bookmarks { get; set; } = [];
    public List<Qso> Qsos { get; set; } = [];
    public List<Macro> Macros { get; set; } = DefaultMacros();
    public List<Spot> Spots { get; set; } = [];
    public string ModeId { get; set; } = "psk31";
    public string Band { get; set; } = "20m";
    public long DialHz { get; set; } = 14_070_000;
    public VfoMode VfoMode { get; set; } = VfoMode.Dial;
    public string LastDraft { get; set; } = "CQ CQ DE N0CALL K";

    public static List<Macro> DefaultMacros() =>
    [
        new() { Id = "m-cq", Label = "CQ", Text = "CQ CQ CQ DE {CALL} {CALL} PSE K" },
        new() { Id = "m-answer", Label = "Answer", Text = "{CALL} DE {MYCALL} KN" },
        new() { Id = "m-rst", Label = "Signal report", Text = "UR RST 599 599 = {CALL} DE {MYCALL} KN" },
        new() { Id = "m-qth", Label = "QTH", Text = "QTH {GRID} = {MYCALL} KN" },
        new() { Id = "m-73", Label = "73", Text = "73 73 SK = {CALL} DE {MYCALL}" },
    ];

    public static PersistedState Fresh()
    {
        var state = new PersistedState();
        state.DialHz = BandPlan.CallingFrequency(state.ModeId, state.Band);
        state.VfoMode = state.Prefs.VfoMode;
        return state;
    }
}

public static class MacroText
{
    public static string Expand(string text, Prefs prefs, string call = "")
        => text
            .Replace("{CALL}", call)
            .Replace("{MYCALL}", prefs.Callsign)
            .Replace("{GRID}", prefs.Grid)
            .Replace("{RST}", "599");

    public static string Uid(string prefix)
        => $"{prefix}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():x}-{Random.Shared.Next(0, 0xFFFFFF):x6}";
}
