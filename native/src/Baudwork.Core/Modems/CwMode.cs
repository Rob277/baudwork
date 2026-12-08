using Baudwork.Core.Codecs;
using Baudwork.Core.Dsp;

namespace Baudwork.Core.Modes;

/// <summary>Morse keying with adaptive speed detection.</summary>
public sealed class CwMode : ModeBase
{
    private const double RampSeconds = 0.005;

    public static readonly CwMode Instance = new();

    public CwMode()
    {
        Id = "cw";
        Name = "CW";
        Family = "keyboard";
        Summary = "Morse keying with adaptive speed detection";
        Bandwidth = 150;
        Baud = 22;
        Params =
        [
            new ModeParam("tone", "Side tone", "Hz", 300, 1200, 10, 700),
            new ModeParam("wpm", "Speed", "wpm", 5, 60, 1, 22),
        ];
    }

    public override float[] Encode(string text, IReadOnlyDictionary<string, double> values)
        => EncodeText(text, values);

    public override DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values)
        => DecodeAudio(audio, values);

    public static float[] EncodeText(string text, IReadOnlyDictionary<string, double> p)
    {
        var wpm = Dsp.Dsp.Clamp(p.Get("wpm", 22), 5, 60);
        var tone = p.Get("tone", 700);
        var unit = 1.2 / wpm; // seconds per dot

        var segments = new List<(bool On, double Dur)>();
        foreach (var ch in text.ToUpperInvariant())
        {
            if (ch == ' ')
            {
                // The character gap (3u) was already emitted; 4u more makes 7u.
                segments.Add((false, 4 * unit));
                continue;
            }
            if (!Morse.Codes.TryGetValue(ch, out var code)) continue;
            for (var i = 0; i < code.Length; i++)
            {
                segments.Add((true, code[i] == '.' ? unit : 3 * unit));
                segments.Add((false, i == code.Length - 1 ? 3 * unit : unit));
            }
        }

        var total = segments.Sum(s => s.Dur);
        var output = new float[(int)Math.Ceiling(total * Dsp.Dsp.Sr)];
        var ramp = Dsp.Dsp.Round(RampSeconds * Dsp.Dsp.Sr);
        var at = 0;

        foreach (var (on, dur) in segments)
        {
            var length = Dsp.Dsp.Round(dur * Dsp.Dsp.Sr);
            if (on)
            {
                for (var i = 0; i < length && at + i < output.Length; i++)
                {
                    var gain = Dsp.Dsp.RampGain(i, length, ramp);
                    output[at + i] = (float)(0.8 * gain * Math.Sin(2 * Math.PI * tone * i / Dsp.Dsp.Sr));
                }
            }
            at += length;
        }
        return output;
    }

    public static DecodeResult DecodeAudio(float[] audio, IReadOnlyDictionary<string, double> p)
    {
        if (audio.Length == 0) return DecodeResult.Empty;
        var envelope = Dsp.Dsp.OnePoleLowpass(Dsp.Dsp.AbsSignal(audio), 240, Dsp.Dsp.Sr, 2);
        var top = Dsp.Dsp.Peak(envelope);
        if (top < 0.01) return DecodeResult.Empty;

        var high = top * 0.45;
        var low = top * 0.24;

        var runs = new List<(bool On, int Length)>();
        var on = false;
        var start = 0;
        for (var i = 0; i < envelope.Length; i++)
        {
            var value = envelope[i];
            if (!on && value > high)
            {
                if (i > start) runs.Add((false, i - start));
                on = true;
                start = i;
            }
            else if (on && value < low)
            {
                runs.Add((true, i - start));
                on = false;
                start = i;
            }
        }
        if (on) runs.Add((true, envelope.Length - start));

        // Drop the leading gap: it is silence, not a character gap.
        var firstOn = runs.FindIndex(r => r.On);
        if (firstOn < 0) return DecodeResult.Empty;
        runs.RemoveRange(0, firstOn);

        // The dot length is the shortest element on the air. Every character
        // with more than one element also produces 1u gaps, so take the
        // shortest of both kinds.
        var durations = new List<double>();
        for (var i = 0; i < runs.Count; i++)
        {
            if (runs[i].On) durations.Add(runs[i].Length / (double)Dsp.Dsp.Sr);
            else if (i < runs.Count - 1) durations.Add(runs[i].Length / (double)Dsp.Dsp.Sr);
        }
        var unit = Math.Max(0.01, Dsp.Dsp.Median(durations.OrderBy(d => d).Take(3)));

        var morse = new System.Text.StringBuilder();
        var text = new System.Text.StringBuilder();

        void Flush(bool wordGap)
        {
            if (morse.Length > 0)
            {
                text.Append(Morse.Reverse.TryGetValue(morse.ToString(), out var character) ? character : '?');
                morse.Clear();
            }
            if (wordGap) text.Append(' ');
        }

        foreach (var (isOn, length) in runs)
        {
            var duration = length / (double)Dsp.Dsp.Sr;
            if (isOn)
            {
                morse.Append(duration > 1.8 * unit ? '-' : '.');
            }
            else if (duration > 5 * unit)
            {
                Flush(true);
            }
            else if (duration > 1.8 * unit)
            {
                Flush(false);
            }
        }
        Flush(false);
        return new DecodeResult(text.ToString().Trim());
    }
}
