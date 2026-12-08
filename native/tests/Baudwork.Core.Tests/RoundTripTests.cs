using Baudwork.Core.Dsp;
using Baudwork.Core.Modes;
using Xunit;

namespace Baudwork.Core.Tests;

/// <summary>
/// The TypeScript `scripts/roundtrip.ts` cases, ported case for case. This is
/// the parity oracle: same inputs, same expected copy, same noise seeds and the
/// same picture error threshold.
/// </summary>
public class RoundTripTests
{
    public static IEnumerable<object[]> TextCases()
    {
        yield return new object[] { "cw", "CQ CQ DE N0CALL K", 0.0 };
        yield return new object[] { "cw", "TEST 599 73", 0.0 };
        yield return new object[] { "rtty45", "CQ CQ DE N0CALL K", 0.0 };
        yield return new object[] { "rtty45", "599 73 TU QRZ?", 0.0 };
        yield return new object[] { "rtty75", "RTTY 75 BAUD TEST", 0.0 };
        yield return new object[] { "rtty45w", "WIDE SHIFT 425", 0.0 };
        yield return new object[] { "psk31", "CQ CQ DE N0CALL K", 0.0 };
        yield return new object[] { "psk31", "The quick brown fox jumps over 13 lazy dogs! (varicode: ok)", 0.0 };
        yield return new object[] { "psk63", "PSK63 test: 0123456789", 0.0 };
        yield return new object[] { "psk125", "PSK125 test: 0123456789", 0.0 };
        yield return new object[] { "psk250", "PSK250 test: 0123456789", 0.0 };
        yield return new object[] { "psk500", "PSK500 599 73", 0.0 };
        yield return new object[] { "psk1000", "PSK1000 K", 0.0 };
        yield return new object[] { "hell", "HELLO", 0.0 };
        yield return new object[] { "hell", "FELD HELL 122", 0.0 };
        yield return new object[] { "hell80", "SLOW", 0.0 };
        yield return new object[] { "hell245", "FAST", 0.0 };
        yield return new object[] { "olivia4_125", "CQ DE N0CALL", 0.0 };
        yield return new object[] { "olivia8_250", "CQ DE N0CALL", 0.0 };
        yield return new object[] { "olivia8_500", "CQ DE N0CALL", 0.0 };
        yield return new object[] { "olivia16_500", "CQ DE N0CALL", 0.0 };
        yield return new object[] { "olivia16_1000", "CQ DE N0CALL", 0.0 };
        yield return new object[] { "olivia32_1000", "CQ DE N0CALL", 0.0 };
        yield return new object[] { "olivia32_1000", "CQ DE N0CALL 599", 0.35 };
        yield return new object[] { "olivia16_500", "THE QUICK BROWN FOX", 0.30 };
    }

    [Theory]
    [MemberData(nameof(TextCases))]
    public void Text_modes_round_trip(string id, string text, double noise)
    {
        var mode = ModeRegistry.ById(id);
        var values = ModeParamValues.Defaults(mode);

        var clean = mode.Encode(text, values);
        var audio = noise > 0 ? AddNoise(clean, noise) : clean;
        var decoded = mode.Decode(audio, values);

        Assert.Equal(
            text.ToUpperInvariant().Trim(),
            decoded.Text.ToUpperInvariant().Trim());
    }

    public static IEnumerable<object[]> PictureCases()
    {
        yield return new object[] { "robot36", 320, 240 };
        yield return new object[] { "robot72", 320, 240 };
        yield return new object[] { "martin1", 320, 256 };
        yield return new object[] { "martin2", 320, 256 };
        yield return new object[] { "scottie1", 320, 256 };
        yield return new object[] { "scottie2", 320, 256 };
        yield return new object[] { "scottiedx", 320, 256 };
        yield return new object[] { "pd90", 320, 256 };
        yield return new object[] { "pd120", 640, 480 };
        yield return new object[] { "pd180", 640, 480 };
    }

    [Theory]
    [MemberData(nameof(PictureCases))]
    public void Picture_modes_round_trip(string id, int width, int height)
    {
        var mode = ModeRegistry.ById(id);
        Assert.True(mode.Image);

        var defaults = ModeParamValues.Defaults(mode);
        var source = Picture();
        var audio = mode.EncodeImage(source, defaults);
        Assert.NotNull(audio);
        Assert.True(
            audio!.Length > mode.FrameSeconds!.Value * Dsp.Dsp.Sr * 0.9,
            $"{id} produced {audio.Length / (double)Dsp.Dsp.Sr:F1}s of audio for a {mode.FrameSeconds}s frame");

        var decoded = mode.Decode(audio, defaults);

        Assert.NotNull(decoded.Raster);
        Assert.Equal(width, decoded.Raster!.Width);
        Assert.Equal(height, decoded.Raster.Height);
        var error = PictureError(source, decoded.Raster);
        Assert.True(error < 20, $"{id} picture error {error:F1} (threshold 20)");
    }

    /// <summary>Deterministic pseudo-noise, matching the JS double-precision LCG.</summary>
    private static float[] AddNoise(float[] audio, double level)
    {
        var output = new float[audio.Length];
        double seed = 20261130;
        for (var i = 0; i < audio.Length; i++)
        {
            var product = seed * 1103515245.0 + 12345.0;
            var wrapped = product % 4294967296.0;
            seed = (long)wrapped & 0x7fffffff;
            output[i] = (float)(audio[i] + level * (seed / 0x7fffffff - 0.5));
        }
        return output;
    }

    /// <summary>Colour bars, a grey ramp and a cross: edges, mid tones and hue together.</summary>
    private static Raster Picture()
    {
        const int w = 320;
        const int h = 240;
        var data = new byte[w * h * 3];
        int[][] bars =
        [
            [235, 235, 235], [235, 225, 40], [40, 225, 225], [40, 210, 60],
            [220, 50, 220], [220, 50, 50], [50, 60, 220], [15, 15, 15],
        ];

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var at = (y * w + x) * 3;
                if (y < 140)
                {
                    var bar = bars[Math.Min(7, (int)Math.Floor(x / (double)w * 8))];
                    data[at] = (byte)bar[0];
                    data[at + 1] = (byte)bar[1];
                    data[at + 2] = (byte)bar[2];
                }
                else
                {
                    var ramp = Dsp.Dsp.Round(x / (double)(w - 1) * 255);
                    var value = y > 200 ? ramp : 255 - ramp;
                    data[at] = (byte)value;
                    data[at + 1] = (byte)value;
                    data[at + 2] = (byte)value;
                }
            }
        }
        return new Raster(w, h, data, 3);
    }

    /// <summary>Block average, so a few pixels of scaling or ringing do not dominate.</summary>
    private static double[] BoxAverage(Raster raster, int width = 24, int height = 18)
    {
        var channels = raster.Channels;
        var output = new List<double>();
        for (var y = 0; y < height; y++)
        {
            var y0 = (int)Math.Floor(y * (double)raster.Height / height);
            var y1 = Math.Max(y0 + 1, (int)Math.Floor((y + 1) * (double)raster.Height / height));
            for (var x = 0; x < width; x++)
            {
                var x0 = (int)Math.Floor(x * (double)raster.Width / width);
                var x1 = Math.Max(x0 + 1, (int)Math.Floor((x + 1) * (double)raster.Width / width));
                for (var c = 0; c < channels; c++)
                {
                    var sum = 0.0;
                    var n = 0;
                    for (var yy = y0; yy < y1; yy++)
                    {
                        for (var xx = x0; xx < x1; xx++)
                        {
                            sum += raster.Data[(yy * raster.Width + xx) * channels + c];
                            n++;
                        }
                    }
                    output.Add(sum / Math.Max(1, n));
                }
            }
        }
        return output.ToArray();
    }

    private static double PictureError(Raster a, Raster b)
    {
        var left = BoxAverage(a);
        var right = BoxAverage(b);
        var sum = 0.0;
        var count = Math.Min(left.Length, right.Length);
        for (var i = 0; i < count; i++) sum += Math.Abs(left[i] - right[i]);
        return count == 0 ? double.MaxValue : sum / count;
    }
}
