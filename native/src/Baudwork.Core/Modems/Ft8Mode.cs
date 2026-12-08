using System.Runtime.InteropServices;

namespace Baudwork.Core.Modes;

/// <summary>
/// FT8/FT4 through the vendored kgoba/ft8_lib (MIT) decoder. The native DLL
/// does the Costas search, LDPC decode and message unpacking; this class adds
/// UTC slot alignment and the app's mode interface.
/// </summary>
public sealed class Ft8Mode : ModeBase
{
    private const int ProtocolFt4 = 0;
    private const int ProtocolFt8 = 1;
    private const int SampleRate = 12_000;

    private readonly int _protocol;
    private readonly double _slotSeconds;
    private long _lastSlot = -1;

    /// <summary>True only when the native ft8.dll can actually be loaded.</summary>
    public static bool Available { get; } = Probe();

    public static readonly IReadOnlyList<IMode> All = Available
        ?
        [
            new Ft8Mode("ft8", "FT8", ProtocolFt8, 15, 6.25, 50),
            new Ft8Mode("ft4", "FT4", ProtocolFt4, 7.5, 20.83, 83),
        ]
        : [];

    private Ft8Mode(string id, string name, int protocol, double slotSeconds, double baud, int bandwidth)
    {
        _protocol = protocol;
        _slotSeconds = slotSeconds;
        Id = id;
        Name = name;
        Family = "wsjtx";
        Summary = protocol == ProtocolFt8
            ? "15 s slots, 8-FSK, LDPC; the busiest mode on HF"
            : "7.5 s slots for contest-rate exchanges";
        Bandwidth = bandwidth;
        Baud = baud;
        CadenceMs = 500;
        WindowSeconds = (int)Math.Ceiling(slotSeconds * 2);
        Params =
        [
            new ModeParam("tone", "Audio offset", "Hz", 300, 2800, 10, 1500),
        ];
    }

    public override double? SlotSeconds => _slotSeconds;

    public override float[] Encode(string text, IReadOnlyDictionary<string, double> values)
    {
        var tone = values.Get("tone", 1500);
        var signal = new float[(int)(_slotSeconds * SampleRate) + SampleRate];
        var count = Native.ft8_encode_text(text, _protocol, (float)tone, signal, signal.Length);
        if (count < 0)
            throw new InvalidOperationException(
                $"{Name} accepts a standard exchange such as \"CQ K1ABC FN42\" or \"W9XYZ K1ABC RR73\".");

        var slot = new float[(int)Math.Round(_slotSeconds * SampleRate)];
        var lead = SampleRate / 2;
        Array.Copy(signal, 0, slot, lead, Math.Min(count, slot.Length - lead));
        return slot;
    }

    public override DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values)
        => DecodeAt(audio, values, DateTime.UtcNow);

    /// <summary>Decode relative to an explicit UTC instant; used by tests and the app.</summary>
    public DecodeResult DecodeAt(float[] audio, IReadOnlyDictionary<string, double> values, DateTime now)
    {
        // Decode the most recent complete UTC slot. The audio buffer is twice
        // the slot length, so that slot is always wholly inside it.
        var slotNumber = (long)(now.TimeOfDay.TotalSeconds / _slotSeconds);
        lock (this)
        {
            if (slotNumber == _lastSlot) return DecodeResult.Empty;
        }

        var sinceStart = now.TimeOfDay.TotalSeconds - slotNumber * _slotSeconds;
        var offset = (int)Math.Round((audio.Length / (double)SampleRate - _slotSeconds - sinceStart) * SampleRate);
        var length = (int)Math.Round(_slotSeconds * SampleRate);
        if (offset < 0 || offset + length > audio.Length) return DecodeResult.Empty;

        lock (this) _lastSlot = slotNumber;

        var slice = new float[length];
        Array.Copy(audio, offset, slice, 0, length);
        var results = new Native.Result[24];
        var count = Native.ft8_decode_audio(slice, slice.Length, SampleRate, _protocol,
            200, 3000, results, results.Length);
        if (count <= 0) return DecodeResult.Empty;

        var lines = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var result = results[i];
            lines.Add($"{result.Time,4:0.0}s  {result.Freq,4:0} Hz  {result.Snr,3:+0;-0;0} dB  {result.Text}");
        }
        return new DecodeResult(string.Join("\n", lines));
    }

    private static bool Probe()
    {
        try
        {
            // Use the same P/Invoke resolver as the real calls. This also works
            // when a single-file app has extracted the bundled native library.
            return Native.ft8_encode_text("", ProtocolFt8, 1500, new float[1], 0) < 0;
        }
        catch
        {
            return false;
        }
    }

    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Result
        {
            public float Freq;
            public float Time;
            public float Snr;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 48)]
            public string Text;
        }

        [DllImport("ft8", CallingConvention = CallingConvention.Cdecl)]
        public static extern int ft8_encode_text(
            [MarshalAs(UnmanagedType.LPStr)] string text, int protocol, float toneHz,
            [Out] float[] samples, int maxSamples);

        [DllImport("ft8", CallingConvention = CallingConvention.Cdecl)]
        public static extern int ft8_decode_audio(
            [In] float[] audio, int sampleCount, int sampleRate, int protocol,
            float fmin, float fmax, [Out] Result[] results, int maxResults);
    }
}
