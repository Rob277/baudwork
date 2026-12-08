using Baudwork.Core.Codecs;
using Baudwork.Core.Dsp;

namespace Baudwork.Core.Modes;

/// <summary>Differential BPSK with Varicode, the PSK31 family.</summary>
public sealed class PskMode : ModeBase
{
    public static readonly IReadOnlyList<IMode> All = new IMode[]
    {
        new PskMode("psk31", "PSK31", 31.25),
        new PskMode("psk63", "PSK63", 62.5),
        new PskMode("psk125", "PSK125", 125),
        new PskMode("psk250", "PSK250", 250),
        new PskMode("psk500", "PSK500", 500),
        // 1000 Bd needs a carrier of an integer number of cycles per symbol;
        // at 1500 Hz (1.5 cycles) a differential detector cannot resolve phase.
        new PskMode("psk1000", "PSK1000", 1000, 2000),
    };

    private readonly double _baud;

    private PskMode(string id, string name, double baud, double defaultTone = 1500)
    {
        _baud = baud;
        Id = id;
        Name = name;
        Family = "keyboard";
        Summary = "Differential BPSK with Varicode";
        Bandwidth = (int)Math.Round(baud * 2.6);
        Baud = baud;
        Params =
        [
            new ModeParam("tone", "Carrier", "Hz", 300, 2800, 10, defaultTone),
            new ModeParam("baud", "Speed", "Bd", baud, baud, 1, baud),
        ];
    }

    public override float[] Encode(string text, IReadOnlyDictionary<string, double> values)
        => EncodeText(text, values, _baud);

    public override DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values)
        => DecodeAudio(audio, values, _baud);

    public static float[] EncodeText(string text, IReadOnlyDictionary<string, double> p, double baud)
    {
        var tone = p.Get("tone", 1500);
        // A short idle carrier ahead of the data. A differential detector needs a
        // reference symbol to compare the first bit against, and real PSK31
        // transmitters key up into a run of zeros for exactly this reason.
        var bits = new List<int>(new int[8]);
        bits.AddRange(Varicode.Encode(text));

        var sps = Dsp.Dsp.Sr / baud;
        var output = new float[(int)Math.Ceiling(bits.Count * sps + sps)];
        var phase = 0.0;

        for (var k = 0; k < bits.Count; k++)
        {
            if (bits[k] != 0) phase += Math.PI; // differential BPSK: 180 deg on a 1
            var start = Dsp.Dsp.Round(k * sps);
            var length = Dsp.Dsp.Round((k + 1) * sps) - start;
            for (var j = 0; j < length && start + j < output.Length; j++)
            {
                // Cosine-shaped amplitude: the envelope passes through zero between
                // symbols, which keeps PSK31 narrow despite the phase jumps.
                var shape = Math.Sin(Math.PI * (j + 0.5) / length);
                var carrier = Math.Cos(2 * Math.PI * tone * (start + j) / Dsp.Dsp.Sr + phase);
                output[start + j] = (float)(0.85 * shape * carrier);
            }
        }
        return output;
    }

    private static double[] SymbolPhases(float[] audio, double tone, double sps, double offset, int count)
    {
        var phases = new double[count];
        var inset = Math.Max(0, (int)Math.Floor(sps * 0.15));
        var length = Math.Max(2, Dsp.Dsp.Round(sps) - inset * 2);
        var cosT = new double[length];
        var sinT = new double[length];
        for (var j = 0; j < length; j++)
        {
            cosT[j] = Math.Cos(2 * Math.PI * tone * j / Dsp.Dsp.Sr);
            sinT[j] = Math.Sin(2 * Math.PI * tone * j / Dsp.Dsp.Sr);
        }

        for (var k = 0; k < count; k++)
        {
            var start = Dsp.Dsp.Round(offset + k * sps) + inset;
            var i = 0.0;
            var q = 0.0;
            for (var j = 0; j < length; j++)
            {
                var index = start + j;
                if (index < 0 || index >= audio.Length) break;
                i += audio[index] * cosT[j];
                q += audio[index] * sinT[j];
            }
            phases[k] = Math.Atan2(q, i);
        }
        return phases;
    }

    public static DecodeResult DecodeAudio(float[] audio, IReadOnlyDictionary<string, double> p, double baud)
    {
        if (audio.Length == 0) return DecodeResult.Empty;
        var tone = p.Get("tone", 1500);
        var sps = Dsp.Dsp.Sr / baud;

        var envelope = Dsp.Dsp.OnePoleLowpass(Dsp.Dsp.AbsSignal(audio), 120, Dsp.Dsp.Sr);
        var top = Dsp.Dsp.Peak(envelope);
        if (top < 0.01) return DecodeResult.Empty;

        var start = 0;
        while (start < envelope.Length && envelope[start] < top * 0.05) start++;
        var end = envelope.Length - 1;
        while (end > start && envelope[end] < top * 0.05) end--;
        var span = end - start;
        if (span < sps * 4) return DecodeResult.Empty;
        var count = (int)Math.Floor(span / sps);

        var bestText = string.Empty;
        var bestScore = double.NegativeInfinity;

        for (var step = 0; step < 16; step++)
        {
            var offset = start + step / 16.0 * sps;
            var phases = SymbolPhases(audio, tone, sps, offset, count);
            var bits = new List<int>();
            for (var k = 1; k < phases.Length; k++)
            {
                var delta = Math.Abs(Dsp.Dsp.WrapPhase(phases[k] - phases[k - 1]));
                bits.Add(delta > Math.PI / 2 ? 1 : 0);
            }
            var text = Varicode.Decode(bits);
            // Reward readable copy, punish runs of unparseable code words.
            var score = text.Length * 3 - Math.Max(0, bits.Count / 8.0 - text.Length);
            if (score > bestScore)
            {
                bestScore = score;
                bestText = text;
            }
        }
        return new DecodeResult(bestText.Trim());
    }
}
