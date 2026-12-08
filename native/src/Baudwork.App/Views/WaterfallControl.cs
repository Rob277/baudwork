using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

/// <summary>
/// A conventional waterfall: frequency runs left to right and time runs down.
/// The newest spectrum row is at the top, so signals scroll vertically. Click
/// anywhere in the plot to move the modem tone to that frequency.
/// </summary>
public sealed class WaterfallControl : Control
{
    private const int Columns = 256;
    private const int Rows = 160;
    private const double MaxFrequency = 3000;
    private const double LabelStrip = 18;
    private readonly float[,] _history = new float[Rows, Columns];
    private readonly DispatcherTimer _timer;
    private WriteableBitmap? _bitmap;
    private AudioEngine? _engine;
    private bool _live;
    private double _tone = 1500;
    private double _bandwidth = 500;
    private double _span = MaxFrequency;
    private double _historyLow = double.NaN;
    private double _timeSpanSeconds = 15;
    private double? _panLow;
    private bool _paused;

    private static readonly byte[,] Palette = BuildPalette();

    public WaterfallControl()
    {
        ClipToBounds = true;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000 * _timeSpanSeconds / Rows) };
        _timer.Tick += (_, _) => Tick();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    public AudioEngine? Engine
    {
        get => _engine;
        set => _engine = value;
    }

    public bool Live
    {
        get => _live;
        set
        {
            if (_live == value) return;
            _live = value;
            InvalidateVisual();
        }
    }

    public double Tone
    {
        get => _tone;
        set
        {
            if (Math.Abs(_tone - value) < 0.01) return;
            var oldLow = VisibleLow;
            _tone = value;
            if (!double.IsNaN(_historyLow) && Math.Abs(VisibleLow - oldLow) > 0.5)
                ResetHistory();
            InvalidateVisual();
        }
    }

    public double Bandwidth
    {
        get => _bandwidth;
        set
        {
            var next = Math.Max(1, value);
            if (Math.Abs(_bandwidth - next) < 0.01) return;
            _bandwidth = next;
            InvalidateVisual();
        }
    }

    public double Span
    {
        get => _span;
        set
        {
            var next = Math.Clamp(value, 200, MaxFrequency);
            if (Math.Abs(_span - next) < 0.01) return;
            _span = next;
            if (_panLow is { } pan)
                _panLow = Math.Clamp(pan, 0, Math.Max(0, MaxFrequency - _span));
            ResetHistory();
            InvalidateVisual();
        }
    }

    public bool Paused
    {
        get => _paused;
        set
        {
            if (_paused == value) return;
            _paused = value;
            InvalidateVisual();
        }
    }

    /// <summary>How much history the 160 rows cover.</summary>
    public double TimeSpanSeconds
    {
        get => _timeSpanSeconds;
        set
        {
            var next = Math.Clamp(value, 5, 120);
            if (Math.Abs(_timeSpanSeconds - next) < 0.01) return;
            _timeSpanSeconds = next;
            _timer.Interval = TimeSpan.FromMilliseconds(1000 * _timeSpanSeconds / Rows);
            ResetHistory();
            InvalidateVisual();
        }
    }

    public Action<double>? Tune { get; set; }

    private double VisibleLow =>
        _panLow ?? Math.Clamp(_tone - _span / 2, 0, Math.Max(0, MaxFrequency - _span));

    /// <summary>Freeze the display without stopping audio or the decode loop.</summary>
    public void PanBy(double deltaHz)
    {
        var low = Math.Clamp(VisibleLow + deltaHz, 0, Math.Max(0, MaxFrequency - _span));
        _panLow = low;
        ResetHistory();
        InvalidateVisual();
    }

    public void Center()
    {
        _panLow = null;
        ResetHistory();
        InvalidateVisual();
    }

    private void ResetHistory()
    {
        Array.Clear(_history, 0, _history.Length);
        _historyLow = double.NaN;
    }

    private void Tick()
    {
        if (_engine is null || !_live || _paused) return;

        var low = VisibleLow;
        if (double.IsNaN(_historyLow) || Math.Abs(low - _historyLow) > 0.5)
        {
            ResetHistory();
            _historyLow = low;
        }

        var bins = _engine.SpectrumDb();
        if (bins.Length == 0) return;

        // Old rows move down; row zero is the newest spectrum and is painted at
        // the top. Frequency is sampled across the columns.
        for (var row = Rows - 1; row > 0; row--)
            for (var col = 0; col < Columns; col++)
                _history[row, col] = _history[row - 1, col];

        for (var col = 0; col < Columns; col++)
        {
            var hz = low + col / (double)(Columns - 1) * _span;
            if (hz < 0 || hz > AudioEngine.ModemRate / 2.0)
            {
                _history[0, col] = 0;
                continue;
            }
            var bin = (int)Math.Round(hz / (AudioEngine.ModemRate / 2.0) * bins.Length);
            bin = Math.Clamp(bin, 0, bins.Length - 1);
            var db = bins[bin];
            _history[0, col] = (float)Math.Clamp((db + 100) / 80, 0, 1);
        }
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width < 4 || height < 4) return;
        context.FillRectangle(Ui.Brush("#070A0E"), new Rect(Bounds.Size));

        _bitmap ??= new WriteableBitmap(new PixelSize(Columns, Rows), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using (var frame = _bitmap.Lock())
        {
            var row = new byte[Columns * 4];
            for (var y = 0; y < Rows; y++)
            {
                for (var x = 0; x < Columns; x++)
                {
                    var level = _history[y, x];
                    var index = Math.Clamp((int)(level * 255), 0, 255);
                    row[x * 4] = Palette[index, 2];
                    row[x * 4 + 1] = Palette[index, 1];
                    row[x * 4 + 2] = Palette[index, 0];
                    row[x * 4 + 3] = 255;
                }
                Marshal.Copy(row, 0, frame.Address + y * frame.RowBytes, row.Length);
            }
        }
        context.DrawImage(_bitmap, new Rect(Bounds.Size));

        var low = VisibleLow;
        var plotBottom = Math.Max(1, height - LabelStrip);
        var step = _span > 2200 ? 500 : _span > 1200 ? 250 : _span > 500 ? 100 : 50;
        var gridPen = new Pen(Ui.Brush("#16FFFFFF"), 1);
        var textBrush = Ui.Brush("#8CC6D4DE");
        var typeface = new Typeface("Consolas");

        // The label strip sits behind the frequency text, not over it.
        context.FillRectangle(Ui.Brush("#D9070A0E"), new Rect(0, height - LabelStrip, width, LabelStrip));

        // Vertical frequency grid and labels along the bottom edge.
        var first = Math.Ceiling(low / step) * step;
        for (var hz = first; hz <= low + _span + 0.001; hz += step)
        {
            var x = (hz - low) / _span * width;
            context.DrawLine(gridPen, new Point(x, 0), new Point(x, plotBottom));
            if (hz <= 0) continue;
            var label = new FormattedText($"{hz:0}", CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, typeface, 9, textBrush);
            var labelX = Math.Clamp(x - label.Width / 2, 2, Math.Max(2, width - label.Width - 2));
            context.DrawText(label, new Point(labelX, height - 14));
        }

        // The passband is a vertical band because frequency is horizontal.
        var passLeft = (_tone - _bandwidth / 2 - low) / _span * width;
        var passRight = (_tone + _bandwidth / 2 - low) / _span * width;
        var fillLeft = Math.Clamp(passLeft, 0, width);
        var fillRight = Math.Clamp(passRight, 0, width);
        if (fillRight > fillLeft)
            context.FillRectangle(Ui.Brush("#205EEAD4"), new Rect(fillLeft, 0, fillRight - fillLeft, plotBottom));

        var edge = new Pen(Ui.Brush("#805EEAD4"), 1);
        if (passLeft >= 0 && passLeft <= width)
            context.DrawLine(edge, new Point(passLeft, 0), new Point(passLeft, plotBottom));
        if (passRight >= 0 && passRight <= width)
            context.DrawLine(edge, new Point(passRight, 0), new Point(passRight, plotBottom));

        var centerX = (_tone - low) / _span * width;
        if (centerX >= 0 && centerX <= width)
        {
            var dashed = new Pen(Ui.Brush("#555EEAD4"), 1, new DashStyle([3, 5], 0));
            context.DrawLine(dashed, new Point(centerX, 0), new Point(centerX, plotBottom));
        }

        var time = new FormattedText("TIME ↓", CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, typeface, 9, Ui.Brush("#7A8494A8"));
        context.DrawText(time, new Point(Math.Max(4, width - time.Width - 8), 7));

        if (!_live || _paused)
        {
            context.FillRectangle(Ui.Brush("#C4070A0E"), new Rect(8, 8, 220, 22));
            var hint = new FormattedText(_paused ? "Waterfall paused — audio still running" : "Audio off — press Listen to receive",
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 11,
                Ui.Brush("#B8BECCDE"));
            context.DrawText(hint, new Point(13, 28));
        }

        var spanLabel = new FormattedText($"{_timeSpanSeconds:0.#} s · {_span:0} Hz",
            CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 9,
            Ui.Brush("#7A8494A8"));
        context.DrawText(spanLabel, new Point(8, 8));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Tune is null) return;
        var point = e.GetPosition(this);
        var fraction = Math.Clamp(point.X / Math.Max(1, Bounds.Width), 0, 1);
        Tune(Math.Clamp(VisibleLow + fraction * _span, 300, 2800));
        Center();
        e.Handled = true;
    }

    private static byte[,] BuildPalette()
    {
        var stops = new (byte R, byte G, byte B)[]
        {
            (8, 11, 16), (22, 34, 58), (34, 92, 122), (86, 226, 200), (238, 255, 248),
        };
        var table = new byte[256, 3];
        for (var i = 0; i < 256; i++)
        {
            var t = i / 255.0 * (stops.Length - 1);
            var a = (int)Math.Floor(t);
            var b = Math.Min(stops.Length - 1, a + 1);
            var f = t - a;
            table[i, 0] = (byte)Math.Round(stops[a].R + (stops[b].R - stops[a].R) * f);
            table[i, 1] = (byte)Math.Round(stops[a].G + (stops[b].G - stops[a].G) * f);
            table[i, 2] = (byte)Math.Round(stops[a].B + (stops[b].B - stops[a].B) * f);
        }
        return table;
    }
}
