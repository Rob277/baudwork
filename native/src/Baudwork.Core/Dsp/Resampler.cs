namespace Baudwork.Core.Dsp;

/// <summary>
/// Linear mono resampler with a carried fractional position, so consecutive
/// capture blocks join without a click. Used to feed the 12 kHz modem pipeline
/// from whatever rate the sound card runs at.
/// </summary>
public static class Resampler
{
    public static float[] Downsample(
        ReadOnlySpan<float> input, int inputRate, int outputRate, ref double position)
    {
        if (input.Length == 0) return [];
        if (inputRate == outputRate)
        {
            position = 0;
            return input.ToArray();
        }

        var step = inputRate / (double)outputRate;
        if (position < 0) position = 0;
        var output = new List<float>((int)(input.Length / step) + 2);
        while (position < input.Length)
        {
            var index = (int)position;
            var fraction = position - index;
            var a = input[Math.Min(index, input.Length - 1)];
            var b = input[Math.Min(index + 1, input.Length - 1)];
            output.Add((float)(a + (b - a) * fraction));
            position += step;
        }
        position -= input.Length;
        return output.ToArray();
    }

    public static float[] Resample(ReadOnlySpan<float> input, int inputRate, int outputRate)
    {
        var position = 0.0;
        return Downsample(input, inputRate, outputRate, ref position);
    }
}
