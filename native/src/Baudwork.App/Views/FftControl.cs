using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class FftControl : Control
{
    private readonly DispatcherTimer _timer;
    private readonly double[] _smoothed = new double[256];

    public FftControl()
    {
        ClipToBounds = true;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        _timer.Tick += (_, _) => InvalidateVisual();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    public AudioEngine? Engine { get; set; }
    public bool Live { get; set; }

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width < 10 || height < 10) return;
        context.FillRectangle(Ui.Brush("#070A0E"), new Rect(Bounds.Size));
        var left = 34.0;
        var grid = new Pen(Ui.Brush("#12FFFFFF"), 1);
        var textBrush = Ui.Brush("#66BECCDE");
        var typeface = new Typeface("Consolas");

        for (var db = 0; db >= -100; db -= 20)
        {
            var y = (0 - db) / 100.0 * height;
            context.DrawLine(grid, new Point(left, y), new Point(width, y));
            context.DrawText(new FormattedText($"{db}", CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, typeface, 9, textBrush), new Point(4, Math.Max(0, y - 6)));
        }
        for (var hz = 0; hz <= 3000; hz += 500)
        {
            var x = left + hz / 3000.0 * (width - left);
            context.DrawLine(grid, new Point(x, 0), new Point(x, height));
            if (hz > 0)
                context.DrawText(new FormattedText($"{hz}", CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, typeface, 9, textBrush), new Point(x - 8, height - 16));
        }

        if (Engine is null || !Live)
        {
            context.DrawText(new FormattedText("Press Listen to feed the analyser",
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 11, textBrush),
                new Point(left + 14, 16));
            return;
        }

        var bins = Engine.SpectrumDb();
        var perBin = AudioEngine.ModemRate / 2.0 / bins.Length;
        var maxBin = Math.Max(1, (int)(3000 / perBin));
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(left, height), true);
            for (var i = 1; i < maxBin && i < bins.Length; i++)
            {
                var x = left + i / (double)maxBin * (width - left);
                var db = Math.Clamp(bins[i], -100, 0);
                var y = -db / 100.0 * height;
                if (i == 1) g.LineTo(new Point(x, y));
                else g.LineTo(new Point(x, y));
            }
            g.LineTo(new Point(width, height));
            g.EndFigure(true);
        }
        context.DrawGeometry(Ui.Brush("#265EEAD4"), new Pen(Ui.AccentBrush, 1.3), geometry);
    }
}
