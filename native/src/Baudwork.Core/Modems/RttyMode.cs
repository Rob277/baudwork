using Baudwork.Core.Codecs;
using Baudwork.Core.Dsp;

namespace Baudwork.Core.Modes;

/// <summary>ITA2 Baudot RTTY with mark/space FSK.</summary>
public sealed class RttyMode : ModeBase
{
    /// <summary>Standard RTTY sends 1.5 stop bits; the reference loop emits two whole bits.</summary>
    private const int StopBits = 2;

    public static readonly IReadOnlyList<IMode> All = new IMode[]
    {
        new RttyMode("rtty45", "RTTY 45", 45.45, 170),
        new RttyMode("rtty75", "RTTY 75", 75, 170),
        new RttyMode("rtty45w", "RTTY 45 wide", 45.45, 425),
    };

    private readonly double _baud;
    private readonly double _shift;

    private RttyMode(string id, string name, double baud, double shift)
    {
        _baud = baud;
        _shift = shift;
        Id = id;
        Name = name;
        Family = "keyboard";
        Summary = $"ITA2 Baudot with {shift} Hz shift";
        Bandwidth = (int)(shift * 2);
        Baud = baud;
        Params =
        [
            new ModeParam("tone", "Centre", "Hz", 300, 2500, 10, 1500),
            new ModeParam("baud", "Speed", "Bd", baud, baud, 1, baud),
            new ModeParam("shift", "Shift", "Hz", shift, shift, 1, shift),
        ];
    }

    public override float[] Encode(string text, IReadOnlyDictionary<string, double> values)
        => EncodeText(text, values, _baud, _shift);

    public override DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values)
        => DecodeAudio(audio, values, _baud, _shift);

    private static int[] CharBits(int code)
    {
        var bits = new List<int> { 0 }; // start bit
        for (var i = 0; i < 5; i++) bits.Add((code >> i) & 1); // data, LSB first
        for (var i = 0; i < StopBits; i++) bits.Add(1);
        return bits.ToArray();
    }

    public static float[] EncodeText(string text, IReadOnlyDictionary<string, double> p, double baud, double shift)
    {
        var tone = p.Get("tone", 1500);

        var bits = new List<int>();
        var figures = false;

        foreach (var ch in text.ToUpperInvariant())
        {
            var figuresOnly = Baudot.CodeFigures.ContainsKey(ch) && !Baudot.CodeLetters.ContainsKey(ch);
            if (figuresOnly)
            {
                if (!figures)
                {
                    bits.AddRange(CharBits(Baudot.Figs));
                    figures = true;
                }
                bits.AddRange(CharBits(Baudot.CodeFigures[ch]));
            }
            else if (Baudot.CodeLetters.TryGetValue(ch, out var code))
            {
                if (figures)
                {
                    bits.AddRange(CharBits(Baudot.Ltrs));
                    figures = false;
                }
                bits.AddRange(CharBits(code));
            }
        }

        var spb = Dsp.Dsp.Sr / baud;
        var output = new float[(int)Math.Ceiling(bits.Count * spb)];
        var mark = tone + shift / 2;
        var space = tone - shift / 2;
        var phase = 0.0;
        for (var i = 0; i < output.Length; i++)
        {
            var bit = bits[Math.Min(bits.Count - 1, (int)Math.Floor(i / spb))];
            phase += 2 * Math.PI * (bit != 0 ? mark : space) / Dsp.Dsp.Sr;
            output[i] = (float)(0.8 * Math.Sin(phase));
        }
        return output;
    }

    /// <summary>
    /// Mark-minus-space energy, one value per bit, sampled at the bit centres for
    /// a given clock offset. Quadrature mixers at the mark and space tones
    /// followed by a one-pole low pass is the classic RTTY discriminator.
    /// </summary>
    private static float[] BitLevels(float[] audio, double tone, double shift, double baud, double offset)
    {
        var mark = tone + shift / 2;
        var space = tone - shift / 2;
        var fc = Math.Min(baud * 1.1, shift * 0.4);
        var alpha = 1 - Math.Exp(-2 * Math.PI * fc / Dsp.Dsp.Sr);
        var spb = Dsp.Dsp.Sr / baud;
        var nbits = Math.Max(0, (int)Math.Floor((audio.Length - offset) / spb));
        var output = new float[nbits];
        if (nbits == 0) return output;

        var dm = 2 * Math.PI * mark / Dsp.Dsp.Sr;
        var ds = 2 * Math.PI * space / Dsp.Dsp.Sr;
        var pmPhase = 0.0;
        var psPhase = 0.0;
        var mi = 0.0;
        var mq = 0.0;
        var si = 0.0;
        var sq = 0.0;

        for (var i = 0; i < audio.Length; i++)
        {
            pmPhase += dm;
            psPhase += ds;
            var x = audio[i];
            mi += alpha * (x * Math.Cos(pmPhase) - mi);
            mq += alpha * (x * Math.Sin(pmPhase) - mq);
            si += alpha * (x * Math.Cos(psPhase) - si);
            sq += alpha * (x * Math.Sin(psPhase) - sq);

            var slot = (int)Math.Floor((i - offset) / spb);
            if (slot >= 0 && slot < nbits)
            {
                output[slot] = (float)(mi * mi + mq * mq - (si * si + sq * sq));
            }
        }
        return output;
    }

    private static List<int> DecodeBitStream(float[] levels)
    {
        var codes = new List<int>();
        var i = 0;
        while (i + 7 < levels.Length)
        {
            if (levels[i] < 0)
            {
                var code = 0;
                for (var b = 0; b < 5; b++)
                {
                    if (levels[i + 1 + b] > 0) code |= 1 << b;
                }
                if (levels[i + 6] > 0)
                {
                    codes.Add(code);
                    i += 8;
                    continue;
                }
            }
            i++;
        }
        return codes;
    }

    public static DecodeResult DecodeAudio(float[] audio, IReadOnlyDictionary<string, double> p, double baud, double shift)
    {
        if (audio.Length == 0) return DecodeResult.Empty;
        var tone = p.Get("tone", 1500);
        var spb = Dsp.Dsp.Sr / baud;

        // Bit clock recovery: the phase that frames the most valid characters wins.
        List<int> best = [];
        for (var step = 0; step < 16; step++)
        {
            var codes = DecodeBitStream(BitLevels(audio, tone, shift, baud, step / 16.0 * spb));
            if (codes.Count > best.Count) best = codes;
        }
        if (best.Count == 0) return DecodeResult.Empty;

        var figures = false;
        var text = new System.Text.StringBuilder();
        foreach (var code in best)
        {
            if (code == Baudot.Ltrs)
            {
                figures = false;
            }
            else if (code == Baudot.Figs)
            {
                figures = true;
            }
            else
            {
                var character = figures ? Baudot.Figure(code) : Baudot.Letter(code);
                if (character.Length > 0 && character != "\0" && character != "\u0007")
                    text.Append(character);
            }
        }
        return new DecodeResult(text.ToString());
    }
}
