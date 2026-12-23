using System;
using AwAUI;
using AwAUI.Graphics;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal static class BitmapUtil
{
    /// <summary>Creates an AwAUI bitmap (8-bit BGRA premultiplied) from decoded pixels.</summary>
    public static Bitmap FromDecoded(DecodedImage image) => FromBgra(image.Pixels, image.Width, image.Height, image.Stride);

    public static Bitmap FromBgra(byte[] pixels, int width, int height, int stride)
    {
        var bmp = new Bitmap(new PixelSize(width, height), AwAUI.Graphics.PixelFormat.Bgra8888);
        int copy = Math.Min(width * 4, stride);
        for (int y = 0; y < height; y++)
        {
            var dst = bmp.GetRow(y);
            pixels.AsSpan(y * stride, copy).CopyTo(dst);
        }
        bmp.Invalidate();
        return bmp;
    }
}
