using System.Numerics;
using Baudwork.Core.Dsp;

namespace Baudwork.Core.Modes;

/// <summary>
/// Olivia MFSK, after the draft specification by Pawel Jalocha SP9VRC.
///
/// MFSK layer: 2^k orthogonal tones spaced 1/baud apart. FEC layer: a block is
/// 64 symbols; each bit plane is a 64-bit Walsh function carrying one 7-bit
/// character (rate 7/64). Planes are diagonally interleaved and scrambled.
/// </summary>
public sealed class OliviaMode : ModeBase
{
    private const int Block = 64;
    private const ulong Scramble = 0xe257e6d0291574ecUL;

    public static readonly IReadOnlyList<IMode> All = new IMode[]
    {
        new OliviaMode("olivia4_125", "Olivia 4/125", 4, 125),
        new OliviaMode("olivia8_250", "Olivia 8/250", 8, 250),
        new OliviaMode("olivia8_500", "Olivia 8/500", 8, 500),
        new OliviaMode("olivia16_500", "Olivia 16/500", 16, 500),
        new OliviaMode("olivia16_1000", "Olivia 16/1000", 16, 1000),
        new OliviaMode("olivia32_1000", "Olivia 32/1000", 32, 1000),
    };

    private readonly int _tones;
    private readonly int _bandwidth;

    private OliviaMode(string id, string name, int tones, int bandwidth)
    {
        _tones = tones;
        _bandwidth = bandwidth;
        Id = id;
        Name = name;
        Family = "keyboard";
        Summary = $"{tones} tones over {bandwidth} Hz, Walsh FEC";
        Bandwidth = bandwidth;
        Baud = (double)bandwidth / tones;
        CadenceMs = 900;
        Params = [new ModeParam("tone", "Centre", "Hz", 300, 2500, 5, 1500)];
    }

    public override float[] Encode(string text, IReadOnlyDictionary<string, double> values)
        => EncodeText(text, values, _tones, _bandwidth);

    public override DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values)
        => DecodeAudio(audio, values, _tones, _bandwidth);

    private static int PopCount(int value) => BitOperations.PopCount((uint)value);

    private static ulong RotateRight(ulong value, int by)
    {
        var n = ((by % 64) + 64) % 64;
        if (n == 0) return value;
        return (value >> n) | (value << (64 - n));
    }

    private static int Gray(int value) => value ^ (value >> 1);

    private static int GrayInverse(int value)
    {
        var n = value;
        for (var shift = 1; shift < 32; shift <<= 1) n ^= n >> shift;
        return n;
    }

    /// <summary>k characters to 64 tone numbers.</summary>
    private static int[] EncodeBlock(IReadOnlyList<int> codes, int k)
    {
        var words = new ulong[k];
        for (var j = 0; j < k; j++)
        {
            var code = codes[j] & 0x7f;
            var index = code & 63;
            var invert = (code & 64) != 0;
            var bits = 0UL;
            for (var i = 0; i < Block; i++)
            {
                var b = (PopCount(index & i) & 1) ^ (invert ? 1 : 0);
                if (b != 0) bits |= 1UL << i;
            }
            words[j] = bits ^ RotateRight(Scramble, 13 * j);
        }

        // Diagonal interleave: symbol i carries bit m of character (m - i) mod k.
        var tones = new int[Block];
        for (var i = 0; i < Block; i++)
        {
            var value = 0;
            for (var m = 0; m < k; m++)
            {
                var j = ((m - i) % k + k) % k;
                if (((words[j] >> i) & 1UL) != 0) value |= 1 << m;
            }
            tones[i] = Gray(value);
        }
        return tones;
    }

    /// <summary>Correlation of a 64-bit word against the Walsh functions; returns 7 bits.</summary>
    private static (int Character, double Quality) DecodeWord(ulong word)
    {
        var v = new double[Block];
        for (var i = 0; i < Block; i++) v[i] = ((word >> i) & 1UL) != 0 ? -1 : 1;

        // Fast Walsh-Hadamard transform: v[u] becomes the correlation with function u.
        for (var len = 1; len < Block; len <<= 1)
        {
            for (var @base = 0; @base < Block; @base += len << 1)
            {
                for (var j = 0; j < len; j++)
                {
                    var a = v[@base + j];
                    var b = v[@base + j + len];
                    v[@base + j] = a + b;
                    v[@base + j + len] = a - b;
                }
            }
        }

        var best = 0.0;
        var index = 0;
        for (var i = 0; i < Block; i++)
        {
            var magnitude = Math.Abs(v[i]);
            if (magnitude > best)
            {
                best = magnitude;
                index = i;
            }
        }
        return (v[index] >= 0 ? index : index + 64, best / Block);
    }

    private static (int[] Tones, float[] Confidence) Demodulate(
        float[] audio,
        double first,
        double spacing,
        int nTones,
        int symLen,
        double shiftHz)
    {
        var nSym = audio.Length / symLen;
        var tones = new int[nSym];
        var confidence = new float[nSym];

        var cosT = new double[nTones][];
        var sinT = new double[nTones][];
        for (var t = 0; t < nTones; t++)
        {
            var f = first + t * spacing + shiftHz;
            var c = new double[symLen];
            var s = new double[symLen];
            for (var j = 0; j < symLen; j++)
            {
                var phase = 2 * Math.PI * f * j / Dsp.Dsp.Sr;
                c[j] = Math.Cos(phase);
                s[j] = Math.Sin(phase);
            }
            cosT[t] = c;
            sinT[t] = s;
        }

        for (var sym = 0; sym < nSym; sym++)
        {
            var start = sym * symLen;
            var best = -1.0;
            var bestTone = 0;
            var sum = 0.0;
            for (var t = 0; t < nTones; t++)
            {
                var c = cosT[t];
                var s = sinT[t];
                var re = 0.0;
                var im = 0.0;
                for (var j = 0; j < symLen; j++)
                {
                    var x = audio[start + j];
                    re += x * c[j];
                    im += x * s[j];
                }
                var power = re * re + im * im;
                sum += power;
                if (power > best)
                {
                    best = power;
                    bestTone = t;
                }
            }
            tones[sym] = bestTone;
            var mean = sum / nTones;
            confidence[sym] = best > 1e-18 ? (float)((best - mean) / best) : 0;
        }
        return (tones, confidence);
    }

    private static (List<int> Codes, double Quality) DecodeAt(
        int[] tones,
        float[] confidence,
        int k,
        int offset,
        int maxBlocks)
    {
        var available = (tones.Length - offset) / Block;
        var blocks = Math.Min(available, maxBlocks);
        var codes = new List<int>();
        var quality = 0.0;
        var words = 0;

        for (var b = 0; b < blocks; b++)
        {
            var @base = offset + b * Block;
            var symbolConfidence = 0.0;
            for (var i = 0; i < Block; i++) symbolConfidence += confidence[@base + i];
            if (symbolConfidence / Block < 0.45) continue;

            var values = new int[Block];
            for (var i = 0; i < Block; i++) values[i] = GrayInverse(tones[@base + i]);

            for (var j = 0; j < k; j++)
            {
                var word = 0UL;
                for (var i = 0; i < Block; i++)
                {
                    if (((values[i] >> ((i + j) % k)) & 1) != 0) word |= 1UL << i;
                }
                var result = DecodeWord(word ^ RotateRight(Scramble, 13 * j));
                quality += result.Quality;
                words++;
                if (result.Character >= 8 && result.Character < 127) codes.Add(result.Character);
            }
        }
        return (codes, words > 0 ? quality / words : 0);
    }

    public static float[] EncodeText(string text, IReadOnlyDictionary<string, double> p, int nTones, int bandwidth)
    {
        var k = (int)Math.Round(Math.Log2(nTones));
        var spacing = (double)bandwidth / nTones;
        var symLen = Dsp.Dsp.Round(Dsp.Dsp.Sr / spacing);
        var centre = p.Get("tone", 1500);

        var codes = new List<int>();
        foreach (var ch in text) codes.Add(ch > 126 ? '.' : ch);
        while (codes.Count % k != 0) codes.Add(0);
        if (codes.Count == 0) return Array.Empty<float>();

        var tones = new List<int>();
        for (var b = 0; b < codes.Count / k; b++)
        {
            tones.AddRange(EncodeBlock(codes.GetRange(b * k, k), k));
        }

        var first = centre - bandwidth / 2.0 + spacing / 2;
        var output = new float[tones.Count * symLen];
        var taper = Math.Max(4, Dsp.Dsp.Round(symLen * 0.15));
        var phase = 0.0;

        for (var s = 0; s < tones.Count; s++)
        {
            var increment = 2 * Math.PI * (first + tones[s] * spacing) / Dsp.Dsp.Sr;
            for (var j = 0; j < symLen; j++)
            {
                phase += increment;
                var gain = 1.0;
                if (j < taper) gain = 0.5 - 0.5 * Math.Cos(Math.PI * j / taper);
                else if (j > symLen - taper) gain = 0.5 - 0.5 * Math.Cos(Math.PI * (symLen - j) / taper);
                output[s * symLen + j] = (float)(0.75 * gain * Math.Sin(phase));
            }
        }
        return output;
    }

    public static DecodeResult DecodeAudio(
        float[] audio,
        IReadOnlyDictionary<string, double> p,
        int nTones,
        int bandwidth)
    {
        if (audio.Length == 0) return DecodeResult.Empty;
        var k = (int)Math.Round(Math.Log2(nTones));
        var spacing = (double)bandwidth / nTones;
        var symLen = Dsp.Dsp.Round(Dsp.Dsp.Sr / spacing);
        var nSym = audio.Length / symLen;
        if (nSym < Block) return DecodeResult.Empty;

        var first = p.Get("tone", 1500) - bandwidth / 2.0 + spacing / 2;

        int[]? pickedTones = null;
        float[]? pickedConfidence = null;
        var bestOffset = 0;
        var bestScore = 0.0;

        // Block sync and a little tuning slack: Olivia signals arrive mistuned,
        // and the block boundary is invisible until the Walsh layer agrees.
        foreach (var shiftHz in new[] { -spacing / 4, 0, spacing / 4 })
        {
            var (tones, confidence) = Demodulate(audio, first, spacing, nTones, symLen, shiftHz);
            for (var offset = 0; offset < Block; offset++)
            {
                if ((nSym - offset) / Block < 1) continue;
                var score = DecodeAt(tones, confidence, k, offset, 2).Quality;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestOffset = offset;
                    pickedTones = tones;
                    pickedConfidence = confidence;
                }
            }
        }

        if (pickedTones is null || pickedConfidence is null || bestScore < 0.45)
            return DecodeResult.Empty;

        var full = DecodeAt(pickedTones, pickedConfidence, k, bestOffset, int.MaxValue);
        var text = new System.Text.StringBuilder();
        foreach (var code in full.Codes) text.Append((char)code);
        return new DecodeResult(text.ToString().Trim());
    }
}
