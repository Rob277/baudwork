namespace Baudwork.Core.Dsp;

/// <summary>Small DSP helpers shared by the modems. Mono, 12 kHz.</summary>
public static class Dsp
{
    public const int Sr = 12000;

    public static float[] Silence(double seconds)
        => new float[Math.Max(0, Round(seconds * Sr))];

    public static float[] AbsSignal(ReadOnlySpan<float> input)
    {
        var output = new float[input.Length];
        for (var i = 0; i < input.Length; i++) output[i] = Math.Abs(input[i]);
        return output;
    }

    /// <summary>
    /// One-pole low pass. <paramref name="passes"/> cascades identical sections
    /// for a steeper skirt, enough shaping for envelope and FSK detection work.
    /// </summary>
    public static float[] OnePoleLowpass(ReadOnlySpan<float> input, double fc, int sampleRate = Sr, int passes = 1)
    {
        var alpha = 1 - Math.Exp(-2 * Math.PI * fc / sampleRate);
        var current = input.ToArray();
        for (var pass = 0; pass < passes; pass++)
        {
            var output = new float[current.Length];
            var y = 0.0;
            for (var i = 0; i < current.Length; i++)
            {
                y += alpha * (current[i] - y);
                output[i] = (float)y;
            }
            current = output;
        }
        return current;
    }

    public static double Peak(ReadOnlySpan<float> input)
    {
        var max = 0.0;
        for (var i = 0; i < input.Length; i++)
        {
            var value = Math.Abs(input[i]);
            if (value > max) max = value;
        }
        return max;
    }

    public static double Rms(ReadOnlySpan<float> input)
    {
        if (input.Length == 0) return 0;
        var sum = 0.0;
        for (var i = 0; i < input.Length; i++) sum += input[i] * input[i];
        return Math.Sqrt(sum / input.Length);
    }

    public static float[] NormalizePeak(ReadOnlySpan<float> input, double target = 0.9)
    {
        var peak = Peak(input);
        if (peak <= 0) return input.ToArray();
        var gain = target / peak;
        var output = new float[input.Length];
        for (var i = 0; i < input.Length; i++) output[i] = (float)(input[i] * gain);
        return output;
    }

    /// <summary>Lower median for even counts, matching the TypeScript helper.</summary>
    public static double Median(IEnumerable<double> values)
    {
        var sorted = values.ToArray();
        if (sorted.Length == 0) return 0;
        Array.Sort(sorted);
        return sorted[sorted.Length / 2];
    }

    public static float[] Concat(params float[][] parts)
    {
        var total = 0;
        foreach (var part in parts) total += part.Length;
        var output = new float[total];
        var at = 0;
        foreach (var part in parts)
        {
            part.CopyTo(output, at);
            at += part.Length;
        }
        return output;
    }

    /// <summary>Raised-cosine envelope so keyed segments do not click.</summary>
    public static double RampGain(int index, int length, int ramp)
    {
        if (ramp <= 0) return 1;
        if (index < ramp) return 0.5 - 0.5 * Math.Cos(Math.PI * index / ramp);
        if (index > length - ramp) return 0.5 - 0.5 * Math.Cos(Math.PI * (length - index) / ramp);
        return 1;
    }

    /// <summary>Wrap a phase difference into (-PI, PI].</summary>
    public static double WrapPhase(double angle)
    {
        var value = angle;
        while (value <= -Math.PI) value += 2 * Math.PI;
        while (value > Math.PI) value -= 2 * Math.PI;
        return value;
    }

    /// <summary>JS-compatible rounding: halves go up, not to even.</summary>
    public static int Round(double value) => (int)Math.Floor(value + 0.5);

    public static double Clamp(double value, double low, double high)
        => value < low ? low : value > high ? high : value;

    public static int Clamp(int value, int low, int high)
        => value < low ? low : value > high ? high : value;
}
