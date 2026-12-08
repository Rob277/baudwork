using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Baudwork.Core.Modes;

namespace Baudwork.App.Views;

/// <summary>Draws an engine raster (RGB or 1-bit Hell) into an Avalonia control.</summary>
public sealed class RasterImage : Control
{
    private Raster? _raster;
    private WriteableBitmap? _bitmap;

    public Raster? Raster
    {
        get => _raster;
        set
        {
            if (ReferenceEquals(_raster, value)) return;
            _raster = value;
            _bitmap?.Dispose();
            _bitmap = null;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var raster = _raster;
        if (raster is null) return new Size(1, 1);
        if (double.IsInfinity(availableSize.Width) || double.IsInfinity(availableSize.Height))
            return new Size(raster.Width, raster.Height);
        var scale = Math.Min(availableSize.Width / raster.Width, availableSize.Height / raster.Height);
        return new Size(Math.Max(1, raster.Width * scale), Math.Max(1, raster.Height * scale));
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Ui.Brush("#070A0E"), new Rect(Bounds.Size));
        var raster = _raster;
        if (raster is null) return;
        _bitmap ??= Build(raster);
        if (_bitmap is null) return;

        var scale = Math.Min(Bounds.Width / raster.Width, Bounds.Height / raster.Height);
        var width = raster.Width * scale;
        var height = raster.Height * scale;
        var destination = new Rect((Bounds.Width - width) / 2, (Bounds.Height - height) / 2, width, height);
        context.DrawImage(_bitmap, destination);
    }

    private static WriteableBitmap? Build(Raster raster)
    {
        try
        {
            var bitmap = new WriteableBitmap(
                new PixelSize(raster.Width, raster.Height),
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Opaque);
            var row = new byte[raster.Width * 4];
            using var frame = bitmap.Lock();
            for (var y = 0; y < raster.Height; y++)
            {
                for (var x = 0; x < raster.Width; x++)
                {
                    var at = y * raster.Width + x;
                    byte r, g, b;
                    if (raster.Channels == 3)
                    {
                        r = raster.Data[at * 3];
                        g = raster.Data[at * 3 + 1];
                        b = raster.Data[at * 3 + 2];
                    }
                    else
                    {
                        var ink = raster.Data[at] > 100;
                        r = ink ? (byte)190 : (byte)10;
                        g = ink ? (byte)242 : (byte)14;
                        b = ink ? (byte)222 : (byte)20;
                    }
                    row[x * 4] = b;
                    row[x * 4 + 1] = g;
                    row[x * 4 + 2] = r;
                    row[x * 4 + 3] = 255;
                }
                Marshal.Copy(row, 0, IntPtr.Add(frame.Address, y * frame.RowBytes), row.Length);
            }
            return bitmap;
        }
        catch
        {
            return null;
        }
    }
}
