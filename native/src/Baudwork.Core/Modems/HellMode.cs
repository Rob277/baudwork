using Baudwork.Core.Codecs;
using Baudwork.Core.Dsp;

namespace Baudwork.Core.Modes;

/// <summary>Feld Hell: 5x7 glyphs, one column at a time, 14 pixels per column.</summary>
public sealed class HellMode : ModeBase
{
    private const int Cols = 7; // 5 glyph columns + 2 blank between characters
    private const int Rows = 14; // each of the 7 rows is sent twice
    private const int GlyphRows = 7;

    public static readonly IReadOnlyList<IMode> All = new IMode[]
    {
        new HellMode("hell", "Feld Hell", 122.5),
        new HellMode("hell80", "Slow Hell", 80),
        new HellMode("hell245", "Hell 245", 245),
    };

    private readonly double _baud;

    private HellMode(string id, string name, double baud)
    {
        _baud = baud;
        Id = id;
        Name = name;
        Family = "image";
        Summary = "On/off keyed 5x7 text, read by eye or by template match";
        Bandwidth = (int)Math.Round(baud * 2.4);
        Baud = baud;
        Params =
        [
            new ModeParam("tone", "Centre", "Hz", 300, 2500, 10, 1500),
            new ModeParam("baud", "Pixel rate", "Bd", baud, baud, 1, baud),
        ];
    }

    public override float[] Encode(string text, IReadOnlyDictionary<string, double> values)
        => EncodeText(text, values, _baud);

    public override DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values)
        => DecodeAudio(audio, values, _baud);

    public static float[] EncodeText(string text, IReadOnlyDictionary<string, double> p, double baud)
    {
        var tone = p.Get("tone", 1500);
        var pixel = 1 / baud;
        var totalPixels = text.Length * Cols * Rows;
        var perPixel = pixel * Dsp.Dsp.Sr;
        // A few blank pixels of tail: a receiver that lands late on the pixel
        // clock would otherwise lose the final column and its last character.
        var output = new float[(int)Math.Ceiling(totalPixels * perPixel) + Dsp.Dsp.Round(perPixel * 3)];
        var ramp = Math.Max(2, Dsp.Dsp.Round(0.0015 * Dsp.Dsp.Sr));

        var at = 0;
        foreach (var raw in text.ToUpperInvariant())
        {
            var glyph = HellFont.Glyphs.TryGetValue(raw, out var found) ? found : HellFont.Glyphs['?'];
            for (var col = 0; col < Cols; col++)
            {
                for (var row = 0; row < Rows; row++)
                {
                    var bit = col < 5 ? (glyph[row >> 1] >> (4 - col)) & 1 : 0;
                    var length = Dsp.Dsp.Round(perPixel);
                    if (bit != 0)
                    {
                        for (var i = 0; i < length && at + i < output.Length; i++)
                        {
                            var gain = Dsp.Dsp.RampGain(i, length, ramp);
                            output[at + i] = (float)(0.75 * gain *
                                Math.Sin(2 * Math.PI * tone * i / Dsp.Dsp.Sr));
                        }
                    }
                    at += length;
                }
            }
        }
        return output;
    }

    /// <summary>Match each 7-column cell against the font; returns the best-scoring offset.</summary>
    private static string Ocr(Raster raster)
    {
        var cells = raster.Width / Cols;
        if (cells == 0) return string.Empty;

        var bestText = string.Empty;
        var bestScore = double.PositiveInfinity;

        for (var shift = 0; shift < Cols; shift++)
        {
            // Only offsets that still hold every cell may compete, otherwise a
            // truncated read scores better simply by having fewer cells to average.
            if ((raster.Width - shift) / Cols < cells) continue;

            var text = new System.Text.StringBuilder();
            var total = 0;
            var used = 0;

            for (var c = 0; c < cells; c++)
            {
                var x0 = shift + c * Cols;
                var bestCh = '?';
                var bestD = int.MaxValue;

                foreach (var (character, glyph) in HellFont.Glyphs)
                {
                    var distance = 0;
                    for (var r = 0; r < GlyphRows; r++)
                    {
                        for (var col = 0; col < 5; col++)
                        {
                            var index = r * 2 * raster.Width + x0 + col;
                            var px = index < raster.Data.Length && raster.Data[index] > 100 ? 1 : 0;
                            var bit = (glyph[r] >> (4 - col)) & 1;
                            if (px != bit) distance++;
                        }
                    }
                    if (distance < bestD)
                    {
                        bestD = distance;
                        bestCh = character;
                    }
                }

                total += bestD;
                used++;
                text.Append(bestD <= 9 ? bestCh : '?');
            }

            if (used == 0) continue;
            var score = total / (double)used;
            if (score < bestScore)
            {
                bestScore = score;
                bestText = text.ToString();
            }
        }
        return bestText;
    }

    public static DecodeResult DecodeAudio(float[] audio, IReadOnlyDictionary<string, double> p, double baud)
    {
        if (audio.Length == 0) return DecodeResult.Empty;
        var period = Dsp.Dsp.Sr / baud;
        var envelope = Dsp.Dsp.OnePoleLowpass(Dsp.Dsp.AbsSignal(audio), 900, Dsp.Dsp.Sr, 2);
        var top = Dsp.Dsp.Peak(envelope);
        if (top < 0.01) return DecodeResult.Empty;

        // Pick the sampling phase with the most contrast between ink and paper.
        var bestOffset = 0;
        var bestVar = -1.0;
        for (var off = 0; off < (int)Math.Ceiling(period); off++)
        {
            var sum = 0.0;
            var sum2 = 0.0;
            var n = 0;
            for (var k = 0; off + k * period + period / 2 < envelope.Length; k++)
            {
                // The TypeScript indexing can land one sample past the array on
                // the last pixel; clamp here instead of throwing.
                var index = Math.Min(envelope.Length - 1,
                    Dsp.Dsp.Round(off + k * period + period / 2));
                var value = envelope[index];
                sum += value;
                sum2 += value * value;
                n++;
            }
            if (n < 40) continue;
            var mean = sum / n;
            var variance = sum2 / n - mean * mean;
            if (variance > bestVar)
            {
                bestVar = variance;
                bestOffset = off;
            }
        }

        var values = new List<float>();
        for (var k = 0; bestOffset + k * period + period / 2 < envelope.Length; k++)
        {
            // A read past the end is `undefined` in the reference (a blank pixel).
            var index = Dsp.Dsp.Round(bestOffset + k * period + period / 2);
            values.Add(index < envelope.Length ? envelope[index] : 0f);
        }
        var width = values.Count / Rows;
        if (width == 0) return DecodeResult.Empty;

        var data = new byte[width * Rows];
        var threshold = top * 0.35;
        for (var c = 0; c < width; c++)
        {
            for (var r = 0; r < Rows; r++)
            {
                data[r * width + c] = values[c * Rows + r] > threshold ? (byte)255 : (byte)0;
            }
        }
        var raster = new Raster(width, Rows, data);
        return new DecodeResult(Ocr(raster), raster);
    }
}
