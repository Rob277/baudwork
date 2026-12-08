using Baudwork.Core.Dsp;

namespace Baudwork.Core.Modes;

public enum SstvColor
{
    Red = 0,
    Green = 1,
    Blue = 2,
}

public sealed record SstvScan(double Offset, double ScanSeconds, int Count);

public sealed record SstvChannel(double Offset, double ScanSeconds, SstvColor Color);

public abstract record SstvKind;

public sealed record RgbKind(IReadOnlyList<SstvChannel> Channels) : SstvKind;

public sealed record Robot36Kind : SstvKind;

public sealed record YuvKind(SstvScan Y, SstvScan Ry, SstvScan By) : SstvKind;

public sealed record SstvSpec(
    string Id,
    string Name,
    int Vis,
    int Width,
    int Height,
    double LineTime,
    double SyncDur,
    double FrameSeconds,
    SstvKind Kind);

/// <summary>
/// Slow-scan television. Timing and colour encoding follow JL Barber N7CXI's
/// "Proposal for SSTV Mode Specifications": 1200 Hz sync, 1500 Hz black,
/// 2300 Hz white, with Robot/PD carrying Y, R-Y, B-Y and Martin/Scottie G, B, R.
/// </summary>
public sealed class SstvMode : ModeBase
{
    private const double SyncHz = 1200;
    private const double BlackHz = 1500;
    private const double WhiteHz = 2300;
    private const double VisOneHz = 1100;
    private const double VisZeroHz = 1300;
    private const double LeaderHz = 1900;
    /// <summary>800 Hz spread over 255 levels.</summary>
    private const double HzPerLevel = (WhiteHz - BlackHz) / 255;

    private static SstvScan Scan(double offset, double scan, int count) => new(offset, scan, count);

    public static readonly IReadOnlyList<SstvSpec> Specs =
    [
        new SstvSpec("robot36", "Robot 36", 8, 320, 240, 0.15, 0.009, 36, new Robot36Kind()),
        new SstvSpec("robot72", "Robot 72", 12, 320, 240, 0.3, 0.009, 72,
            new YuvKind(Scan(0.012, 0.138, 320), Scan(0.156, 0.069, 320), Scan(0.231, 0.069, 320))),
        new SstvSpec("martin1", "Martin 1", 44, 320, 256, 0.446446, 0.004862, 114.3,
            new RgbKind(new[]
            {
                new SstvChannel(0.005434, 0.146432, SstvColor.Green),
                new SstvChannel(0.152438, 0.146432, SstvColor.Blue),
                new SstvChannel(0.299442, 0.146432, SstvColor.Red),
            })),
        new SstvSpec("martin2", "Martin 2", 40, 320, 256, 0.226798, 0.004862, 58.06,
            new RgbKind(new[]
            {
                new SstvChannel(0.005434, 0.073216, SstvColor.Green),
                new SstvChannel(0.079222, 0.073216, SstvColor.Blue),
                new SstvChannel(0.15301, 0.073216, SstvColor.Red),
            })),
        new SstvSpec("scottie1", "Scottie 1", 60, 320, 256, 0.42822, 0.009, 109.6,
            new RgbKind(new[]
            {
                new SstvChannel(0.0105, 0.13824, SstvColor.Red),
                new SstvChannel(0.15024, 0.13824, SstvColor.Green),
                new SstvChannel(0.28998, 0.13824, SstvColor.Blue),
            })),
        new SstvSpec("scottie2", "Scottie 2", 56, 320, 256, 0.277692, 0.009, 71.1,
            new RgbKind(new[]
            {
                new SstvChannel(0.0105, 0.088064, SstvColor.Red),
                new SstvChannel(0.100064, 0.088064, SstvColor.Green),
                new SstvChannel(0.189628, 0.088064, SstvColor.Blue),
            })),
        new SstvSpec("scottiedx", "Scottie DX", 76, 320, 256, 1.0503, 0.009, 268.9,
            new RgbKind(new[]
            {
                new SstvChannel(0.0105, 0.3456, SstvColor.Red),
                new SstvChannel(0.3576, 0.3456, SstvColor.Green),
                new SstvChannel(0.7047, 0.3456, SstvColor.Blue),
            })),
        new SstvSpec("pd90", "PD90", 99, 320, 256, 0.36256, 0.02, 92.8,
            new YuvKind(Scan(0.02208, 0.17024, 320), Scan(0.19232, 0.08512, 160), Scan(0.27744, 0.08512, 160))),
        new SstvSpec("pd120", "PD120", 95, 640, 480, 0.26528, 0.02, 127.3,
            new YuvKind(Scan(0.02208, 0.1216, 640), Scan(0.14368, 0.0608, 320), Scan(0.20448, 0.0608, 320))),
        new SstvSpec("pd180", "PD180", 96, 640, 480, 0.38816, 0.02, 186.3,
            new YuvKind(Scan(0.02208, 0.18304, 640), Scan(0.20512, 0.09152, 320), Scan(0.29616, 0.09152, 320))),
    ];

    public static readonly IReadOnlyList<IMode> All = Specs.Select(s => (IMode)new SstvMode(s)).ToArray();

    private readonly SstvSpec _spec;
    private readonly double? _frameSeconds;
    private readonly int _windowSeconds;
    private readonly int _cadenceMs;

    private SstvMode(SstvSpec spec)
    {
        _frameSeconds = spec.FrameSeconds;
        _windowSeconds = Dsp.Dsp.Round(spec.FrameSeconds) + 4;
        _cadenceMs = 3000;
        _spec = spec;
        Id = spec.Id;
        Name = spec.Name;
        Family = "image";
        Summary = $"{spec.Width}x{spec.Height}, VIS {spec.Vis}" +
            (spec.Id.StartsWith("robot") || spec.Id.StartsWith("pd") ? ", Y/C" : ", G-B-R");
        Bandwidth = 1200;
        Baud = 0;
    }

    public override bool Image => true;

    public override double? FrameSeconds => _frameSeconds;

    public override int WindowSeconds => _windowSeconds;

    public override int CadenceMs => _cadenceMs;

    public override float[] Encode(string text, IReadOnlyDictionary<string, double> values)
        => Array.Empty<float>();

    public override DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values)
        => DecodeAudio(audio, _spec);

    public override float[] EncodeImage(Raster image, IReadOnlyDictionary<string, double> values)
        => EncodeImageData(image, _spec);

    /* ---------------------------------------------------------- colour math -- */

    private static (double Y, double Ry, double By) RgbToYuv(double r, double g, double b)
    {
        var y = 16.0 + 0.003906 * (65.738 * r + 129.057 * g + 25.064 * b);
        var ry = 128.0 + 0.003906 * (112.439 * r - 94.154 * g - 18.285 * b);
        var by = 128.0 + 0.003906 * (-37.945 * r - 74.494 * g + 112.439 * b);
        return (y, ry, by);
    }

    private static (double R, double G, double B) YuvToRgb(double y, double ry, double by)
    {
        var yy = y - 16;
        var rr = ry - 128;
        var bb = by - 128;
        return (
            Dsp.Dsp.Clamp(0.003906 * (298.082 * yy + 408.583 * rr), 0, 255),
            Dsp.Dsp.Clamp(0.003906 * (298.082 * yy - 100.291 * bb - 208.12 * rr), 0, 255),
            Dsp.Dsp.Clamp(0.003906 * (298.082 * yy + 516.411 * bb), 0, 255));
    }

    /* --------------------------------------------------------------- writer -- */

    private sealed class Writer
    {
        private readonly float[] _buffer;
        private int _at;
        private double _phase;

        public Writer(double totalSeconds)
        {
            _buffer = new float[(int)Math.Ceiling(totalSeconds * Dsp.Dsp.Sr) + Dsp.Dsp.Sr];
        }

        public void Tone(double frequency, double seconds)
        {
            var n = Dsp.Dsp.Round(seconds * Dsp.Dsp.Sr);
            var increment = 2 * Math.PI * frequency / Dsp.Dsp.Sr;
            for (var i = 0; i < n && _at < _buffer.Length; i++)
            {
                _phase += increment;
                _buffer[_at++] = (float)(0.7 * Math.Sin(_phase));
            }
        }

        public void Scan(float[] values, int offset, int count, double seconds)
        {
            var n = Dsp.Dsp.Round(seconds * Dsp.Dsp.Sr);
            if (count == 0 || n == 0) return;
            for (var i = 0; i < n && _at < _buffer.Length; i++)
            {
                var j = Math.Min(count - 1, (int)Math.Floor(i * (double)count / n));
                _phase += 2 * Math.PI * (BlackHz + values[offset + j] * HzPerLevel) / Dsp.Dsp.Sr;
                _buffer[_at++] = (float)(0.7 * Math.Sin(_phase));
            }
        }

        public float[] Done() => _buffer[.._at];
    }

    private static void WriteVis(Writer writer, int code)
    {
        writer.Tone(LeaderHz, 0.3);
        writer.Tone(SyncHz, 0.01);
        writer.Tone(LeaderHz, 0.3);
        writer.Tone(SyncHz, 0.03);
        var ones = 0;
        for (var i = 0; i < 7; i++)
        {
            var bit = (code >> i) & 1;
            ones += bit;
            writer.Tone(bit != 0 ? VisOneHz : VisZeroHz, 0.03);
        }
        writer.Tone(ones % 2 != 0 ? VisOneHz : VisZeroHz, 0.03); // even parity
        writer.Tone(SyncHz, 0.03);
    }

    /* --------------------------------------------------------- source image -- */

    private static (float[] R, float[] G, float[] B) ToPlanes(Raster image, int width, int height)
    {
        var r = new float[width * height];
        var g = new float[width * height];
        var b = new float[width * height];
        var channels = image.Channels;
        for (var y = 0; y < height; y++)
        {
            var sy = Math.Min(image.Height - 1, (int)Math.Floor(y * (double)image.Height / height));
            for (var x = 0; x < width; x++)
            {
                var sx = Math.Min(image.Width - 1, (int)Math.Floor(x * (double)image.Width / width));
                var at = y * width + x;
                if (channels == 3)
                {
                    var s = (sy * image.Width + sx) * 3;
                    r[at] = image.Data[s];
                    g[at] = image.Data[s + 1];
                    b[at] = image.Data[s + 2];
                }
                else
                {
                    var value = image.Data[sy * image.Width + sx];
                    r[at] = value;
                    g[at] = value;
                    b[at] = value;
                }
            }
        }
        return (r, g, b);
    }

    private static (float[] Y, float[] Ry, float[] By) ToYuvPlanes(Raster image, int width, int height)
    {
        var (r, g, b) = ToPlanes(image, width, height);
        var y = new float[width * height];
        var ry = new float[width * height];
        var by = new float[width * height];
        for (var i = 0; i < width * height; i++)
        {
            var (yy, rr, bb) = RgbToYuv(r[i], g[i], b[i]);
            y[i] = (float)yy;
            ry[i] = (float)rr;
            by[i] = (float)bb;
        }
        return (y, ry, by);
    }

    /* --------------------------------------------------------------- encode -- */

    public static float[] EncodeImageData(Raster image, SstvSpec spec)
    {
        var total = 0.94 + spec.Height * spec.LineTime + 0.05;
        var writer = new Writer(total);
        WriteVis(writer, spec.Vis);

        var width = spec.Width;
        var height = spec.Height;
        var (r, g, b) = ToPlanes(image, width, height);

        if (spec.Kind is RgbKind rgb)
        {
            var channels = rgb.Channels.OrderBy(c => c.Offset).ToArray();
            for (var y = 0; y < height; y++)
            {
                writer.Tone(SyncHz, spec.SyncDur);
                var cursor = spec.SyncDur;
                foreach (var channel in channels)
                {
                    if (channel.Offset > cursor) writer.Tone(BlackHz, channel.Offset - cursor);
                    var plane = channel.Color switch
                    {
                        SstvColor.Red => r,
                        SstvColor.Green => g,
                        _ => b,
                    };
                    writer.Scan(plane, y * width, width, channel.ScanSeconds);
                    cursor = channel.Offset + channel.ScanSeconds;
                }
                if (cursor < spec.LineTime) writer.Tone(BlackHz, spec.LineTime - cursor);
            }
            return writer.Done();
        }

        if (spec.Kind is Robot36Kind)
        {
            var (yp, ry, by) = ToYuvPlanes(image, width, height);
            for (var y = 0; y < height; y++)
            {
                var even = y % 2 == 0;
                writer.Tone(SyncHz, spec.SyncDur);
                writer.Tone(BlackHz, 0.003);
                writer.Scan(yp, y * width, width, 0.088);
                writer.Tone(even ? BlackHz : WhiteHz, 0.0045);
                writer.Tone(LeaderHz, 0.0015);
                var chroma = even ? ry : by;
                writer.Scan(chroma, y * width, width, 0.044);
            }
            return writer.Done();
        }

        // Robot 72 and the PD family: Y, R-Y, B-Y within one line.
        var yuv = (YuvKind)spec.Kind;
        var luma = ToYuvPlanes(image, width, height);
        var chromaPlanes = ToYuvPlanes(image, yuv.Ry.Count, height);

        for (var y = 0; y < height; y++)
        {
            writer.Tone(SyncHz, spec.SyncDur);
            writer.Tone(BlackHz, yuv.Y.Offset - spec.SyncDur);
            writer.Scan(luma.Y, y * width, width, yuv.Y.ScanSeconds);

            if (spec.Id == "robot72")
            {
                writer.Tone(BlackHz, 0.0045);
                writer.Tone(LeaderHz, 0.0015);
            }
            var chromaWidth = yuv.Ry.Count;
            writer.Scan(chromaPlanes.Ry, y * chromaWidth, chromaWidth, yuv.Ry.ScanSeconds);
            if (spec.Id == "robot72")
            {
                writer.Tone(WhiteHz, 0.0045);
                writer.Tone(LeaderHz, 0.0015);
            }
            writer.Scan(chromaPlanes.By, y * chromaWidth, chromaWidth, yuv.By.ScanSeconds);
        }
        return writer.Done();
    }

    /* --------------------------------------------------------------- decode -- */

    /// <summary>Analytic signal via a short Hilbert FIR, then differentiate the phase.</summary>
    private static float[] Discriminate(float[] audio)
    {
        const int n = 21;
        const int m = (n - 1) / 2;
        var h = new double[n];
        for (var k = 0; k < n; k++)
        {
            var d = k - m;
            var hilbert = d != 0 && Math.Abs(d) % 2 == 1 ? 2 / (Math.PI * d) : 0;
            var window = 0.54 - 0.46 * Math.Cos(2 * Math.PI * k / (n - 1));
            h[k] = hilbert * window;
        }

        var output = new float[audio.Length];
        var previous = 0.0;
        for (var t = m; t < audio.Length - m; t++)
        {
            var q = 0.0;
            for (var k = 0; k < n; k++) q += h[k] * audio[t + m - k];
            var phase = Math.Atan2(q, audio[t]);
            output[t] = (float)(Dsp.Dsp.WrapPhase(phase - previous) * Dsp.Dsp.Sr / (2 * Math.PI));
            previous = phase;
        }
        return output;
    }

    /// <summary>Leading edges of sync-frequency runs, in samples.</summary>
    private static List<int> FindSyncs(float[] frequency)
    {
        var syncs = new List<int>();
        const double threshold = 1380;
        var minSamples = Dsp.Dsp.Round(0.003 * Dsp.Dsp.Sr);
        var inSync = false;
        var start = 0;
        for (var i = 22; i < frequency.Length; i++)
        {
            var low = frequency[i] > 0 && frequency[i] < threshold;
            if (low && !inSync)
            {
                inSync = true;
                start = i;
            }
            else if (!low && inSync)
            {
                if (i - start >= minSamples) syncs.Add(start);
                inSync = false;
            }
        }
        return syncs;
    }

    /// <summary>
    /// The origin is the earliest sync pulse that sits on the line grid the most
    /// pulses agree with. The VIS header also emits 1200 Hz pulses, but they never
    /// line up with the picture's sync grid, so they cannot win this count.
    /// </summary>
    private static int PickOrigin(List<int> candidates, double lineSamples)
    {
        if (candidates.Count < 3) return -1;
        var bestOrigin = -1;
        var bestScore = 0;
        foreach (var candidate in candidates)
        {
            var score = 0;
            foreach (var other in candidates)
            {
                var k = (other - candidate) / lineSamples;
                if (Math.Abs(k - Dsp.Dsp.Round(k)) < 0.35) score++;
            }
            if (score > bestScore)
            {
                bestScore = score;
                bestOrigin = candidate;
            }
        }
        return bestScore >= 3 ? bestOrigin : -1;
    }

    private static float[] SampleScan(float[] frequency, double startSample, double scanSeconds, int count)
    {
        var output = new float[count];
        var step = scanSeconds * Dsp.Dsp.Sr / count;
        var half = Math.Max(1, Math.Min(3, (int)Math.Floor(step / 2)));
        for (var j = 0; j < count; j++)
        {
            var centre = Dsp.Dsp.Round(startSample + (j + 0.5) * step);
            var sum = 0.0;
            var n = 0;
            for (var d = -half; d <= half; d++)
            {
                var index = centre + d;
                if (index >= 0 && index < frequency.Length)
                {
                    sum += frequency[index];
                    n++;
                }
            }
            output[j] = n != 0 ? (float)(sum / n) : 0;
        }
        return output;
    }

    private static double ToByte(double hz) => Dsp.Dsp.Clamp((hz - BlackHz) / HzPerLevel, 0, 255);

    /// <summary>Sample a scan window and convert its tones straight to 0-255 levels.</summary>
    private static float[] ScanBytes(float[] frequency, double startSample, double scanSeconds, int count)
    {
        var values = SampleScan(frequency, startSample, scanSeconds, count);
        for (var i = 0; i < values.Length; i++) values[i] = (float)ToByte(values[i]);
        return values;
    }

    public static DecodeResult DecodeAudio(float[] audio, SstvSpec spec)
    {
        if (audio.Length < Dsp.Dsp.Sr * 2) return DecodeResult.Empty;
        var frequency = Discriminate(audio);
        var lineSamples = spec.LineTime * Dsp.Dsp.Sr;
        var candidates = FindSyncs(frequency);
        var origin = PickOrigin(candidates, lineSamples);
        if (origin < 0) return DecodeResult.Empty;

        var starts = new Dictionary<int, int>();
        foreach (var candidate in candidates)
        {
            var index = Dsp.Dsp.Round((candidate - origin) / lineSamples);
            if (index >= 0 && index < spec.Height && !starts.ContainsKey(index))
                starts[index] = candidate;
        }

        var width = spec.Width;
        var height = spec.Height;
        var data = new byte[width * height * 3];

        double LineStart(int y) => starts.TryGetValue(y, out var start) ? start : origin + y * lineSamples;

        if (spec.Kind is RgbKind rgb)
        {
            for (var y = 0; y < height; y++)
            {
                var t = LineStart(y);
                foreach (var channel in rgb.Channels)
                {
                    var values = SampleScan(frequency, t + channel.Offset * Dsp.Dsp.Sr,
                        channel.ScanSeconds, width);
                    for (var x = 0; x < width; x++)
                    {
                        data[(y * width + x) * 3 + (int)channel.Color] = (byte)ToByte(values[x]);
                    }
                }
            }
            return new DecodeResult(string.Empty, new Raster(width, height, data, 3));
        }

        // YUV families: luma every line, chroma per line or alternating (Robot 36).
        var yPlane = new float[width * height];
        var ryPlane = new float[width * height];
        var byPlane = new float[width * height];

        if (spec.Kind is Robot36Kind)
        {
            for (var y = 0; y < height; y++)
            {
                var t = LineStart(y);
                ScanBytes(frequency, t + 0.012 * Dsp.Dsp.Sr, 0.088, width)
                    .CopyTo(yPlane, y * width);
                var chroma = ScanBytes(frequency, t + 0.106 * Dsp.Dsp.Sr, 0.044, width);
                if (y % 2 == 0) chroma.CopyTo(ryPlane, y * width);
                else chroma.CopyTo(byPlane, y * width);
            }
            // Each half of the line pair carries one chroma axis; share it with
            // its partner line, which is what makes Robot 36 4:2:0.
            for (var y = 0; y < height; y++)
            {
                if (y % 2 == 0)
                {
                    if (y + 1 < height) Array.Copy(ryPlane, y * width, ryPlane, (y + 1) * width, width);
                }
                else
                {
                    Array.Copy(byPlane, y * width, byPlane, (y - 1) * width, width);
                }
            }
        }
        else
        {
            var yuv = (YuvKind)spec.Kind;
            for (var y = 0; y < height; y++)
            {
                var t = LineStart(y);
                ScanBytes(frequency, t + yuv.Y.Offset * Dsp.Dsp.Sr, yuv.Y.ScanSeconds, width)
                    .CopyTo(yPlane, y * width);

                var chromaWidth = yuv.Ry.Count;
                var ry = ScanBytes(frequency, t + yuv.Ry.Offset * Dsp.Dsp.Sr, yuv.Ry.ScanSeconds, chromaWidth);
                var by = ScanBytes(frequency, t + yuv.By.Offset * Dsp.Dsp.Sr, yuv.By.ScanSeconds, chromaWidth);
                for (var x = 0; x < width; x++)
                {
                    var cx = Math.Min(chromaWidth - 1, (int)Math.Floor(x * (double)chromaWidth / width));
                    ryPlane[y * width + x] = ry[cx];
                    byPlane[y * width + x] = by[cx];
                }
            }
        }

        for (var i = 0; i < width * height; i++)
        {
            var (r, g, b) = YuvToRgb(yPlane[i], ryPlane[i], byPlane[i]);
            data[i * 3] = (byte)r;
            data[i * 3 + 1] = (byte)g;
            data[i * 3 + 2] = (byte)b;
        }
        return new DecodeResult(string.Empty, new Raster(width, height, data, 3));
    }
}
