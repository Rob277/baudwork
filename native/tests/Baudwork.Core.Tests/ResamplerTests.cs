using Baudwork.Core.Dsp;
using Xunit;

namespace Baudwork.Core.Tests;

public class ResamplerTests
{
    [Fact]
    public void Halves_the_sample_count_and_keeps_the_tone()
    {
        const int inputRate = 48_000;
        const int outputRate = 12_000;
        var input = new float[4800];
        for (var i = 0; i < input.Length; i++)
            input[i] = (float)Math.Sin(2 * Math.PI * 1000 * i / inputRate);

        var output = Resampler.Resample(input, inputRate, outputRate);
        Assert.InRange(output.Length, 1195, 1205);

        var bins = Fft.MagnitudeDb(output, 1024);
        var (hz, db) = Fft.Peak(bins, outputRate, 200, 3000);
        Assert.InRange(hz, 985, 1015);
        Assert.True(db > -12, $"peak {db:F1} dB");
    }

    [Fact]
    public void Carries_the_fraction_between_blocks()
    {
        var position = 0.0;
        var a = Resampler.Downsample(new float[7], 48_000, 12_000, ref position);
        var b = Resampler.Downsample(new float[7], 48_000, 12_000, ref position);
        Assert.InRange(a.Length, 1, 2);
        Assert.InRange(b.Length, 1, 2);
        Assert.InRange(position, 0, 4);
    }

    [Fact]
    public void Equal_rates_copy()
    {
        var input = new[] { 0.1f, 0.2f, 0.3f };
        Assert.Equal(input, Resampler.Resample(input, 12_000, 12_000));
    }
}
