using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Baudwork.Core.Modes;

namespace Baudwork.App.Services;

/// <summary>Read and box-scale a picture into an RGB raster for the SSTV encoder.</summary>
public static class ImageLoader
{
    public static Raster? Load(string path, int maxWidth = 640)
    {
        try
        {
            using var source = new Bitmap(path);
            var width = source.PixelSize.Width;
            var height = source.PixelSize.Height;
            if (width <= 0 || height <= 0) return null;

            var scale = Math.Min(1.0, maxWidth / (double)width);
            var targetWidth = Math.Max(1, (int)Math.Round(width * scale));
            var targetHeight = Math.Max(1, (int)Math.Round(height * scale));

            if (scale >= 1)
                return Copy(source, targetWidth, targetHeight);

            var render = new RenderTargetBitmap(new PixelSize(targetWidth, targetHeight), new Vector(96, 96));
            using (var context = render.CreateDrawingContext())
                context.DrawImage(source, new Rect(0, 0, targetWidth, targetHeight));
            return Copy(render, targetWidth, targetHeight);
        }
        catch
        {
            return null;
        }
    }

    private static Raster? Copy(Bitmap bitmap, int width, int height)
    {
        var stride = width * 4;
        var size = stride * height;
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, width, height), buffer, size, stride);
            var pixels = new byte[size];
            Marshal.Copy(buffer, pixels, 0, size);
            var rgb = new byte[width * height * 3];
            for (var i = 0; i < width * height; i++)
            {
                rgb[i * 3] = pixels[i * 4 + 2];
                rgb[i * 3 + 1] = pixels[i * 4 + 1];
                rgb[i * 3 + 2] = pixels[i * 4];
            }
            return new Raster(width, height, rgb, 3);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}

