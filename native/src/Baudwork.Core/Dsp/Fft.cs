namespace Baudwork.Core.Dsp;

/// <summary>Small radix-2 FFT used by the waterfall, analyser and SNR meter.</summary>
public static class Fft
{
    private static void Transform(double[] re, double[] im)
    {
        var n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (var length = 2; length <= n; length <<= 1)
        {
            var angle = -2 * Math.PI / length;
            var wRe = Math.Cos(angle);
            var wIm = Math.Sin(angle);
            for (var i = 0; i < n; i += length)
            {
                double curRe = 1, curIm = 0;
                for (var j = 0; j < length / 2; j++)
                {
                    var uRe = re[i + j];
                    var uIm = im[i + j];
                    var vRe = re[i + j + length / 2] * curRe - im[i + j + length / 2] * curIm;
                    var vIm = re[i + j + length / 2] * curIm + im[i + j + length / 2] * curRe;
                    re[i + j] = uRe + vRe;
                    im[i + j] = uIm + vIm;
                    re[i + j + length / 2] = uRe - vRe;
                    im[i + j + length / 2] = uIm - vIm;
                    var nextRe = curRe * wRe - curIm * wIm;
                    curIm = curRe * wIm + curIm * wRe;
                    curRe = nextRe;
                }
            }
        }
    }

    /// <summary>
    /// Magnitude spectrum in dBFS for bins 0..n/2-1. A full-scale sine reads
    /// near 0 dB; silence reads about -120 dB.
    /// </summary>
    public static double[] MagnitudeDb(ReadOnlySpan<float> samples, int fftSize = 2048)
    {
        if (fftSize < 2 || (fftSize & (fftSize - 1)) != 0)
            throw new ArgumentOutOfRangeException(nameof(fftSize), "FFT size must be a power of two.");

        var re = new double[fftSize];
        var im = new double[fftSize];
        var count = Math.Min(samples.Length, fftSize);
        var offset = Math.Max(0, samples.Length - count);
        var windowSum = 0.0;
        for (var i = 0; i < count; i++)
        {
            var window = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Math.Max(1, count - 1));
            windowSum += window;
            re[i] = samples[offset + i] * window;
        }

        Transform(re, im);
        var bins = new double[fftSize / 2];
        var scale = windowSum > 0 ? 2.0 / windowSum : 1.0;
        for (var i = 0; i < bins.Length; i++)
        {
            var magnitude = Math.Sqrt(re[i] * re[i] + im[i] * im[i]) * scale;
            bins[i] = Math.Max(-120, 20 * Math.Log10(magnitude + 1e-12));
        }
        return bins;
    }

    /// <summary>Peak bin and its dB value inside a frequency range.</summary>
    public static (double Hz, double Db) Peak(
        double[] bins, int sampleRate, double lowHz = 300, double highHz = 3000)
    {
        if (bins.Length == 0) return (0, -120);
        var perBin = sampleRate / 2.0 / bins.Length;
        var from = Math.Max(1, (int)Math.Floor(lowHz / perBin));
        var to = Math.Min(bins.Length, (int)Math.Ceiling(highHz / perBin));
        var best = -120.0;
        var bestIndex = from;
        for (var i = from; i < to; i++)
        {
            if (bins[i] > best)
            {
                best = bins[i];
                bestIndex = i;
            }
        }
        return (bestIndex * perBin, best);
    }

    /// <summary>Strongest bin over the median of the 300–3000 Hz passband, in dB.</summary>
    public static double SnrDb(double[] bins, int sampleRate)
    {
        var perBin = sampleRate / 2.0 / bins.Length;
        var from = Math.Max(0, (int)Math.Floor(300 / perBin));
        var to = Math.Min(bins.Length, (int)Math.Ceiling(3000 / perBin));
        if (to - from < 8) return 0;

        var values = new List<double>(to - from);
        var high = double.MinValue;
        for (var i = from; i < to; i++)
        {
            if (!double.IsFinite(bins[i])) continue;
            values.Add(bins[i]);
            if (bins[i] > high) high = bins[i];
        }
        if (values.Count < 8) return 0;
        values.Sort();
        var median = values[values.Count / 2];
        return Math.Max(0, Math.Round(high - median));
    }
}
