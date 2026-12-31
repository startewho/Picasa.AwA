using System;
using System.Threading;
using AwAUI;
using AwAUI.Graphics;

namespace Picasa.AwA.Imaging;

internal static class PixelOps
{
    /// <summary>Area-average downscale from one premultiplied BGRA Bitmap straight into a smaller Bitmap.</summary>
    public static unsafe Bitmap ResizeBitmap(Bitmap src, int dw, int dh, CancellationToken ct = default)
    {
        if (dw <= 0 || dh <= 0) throw new ArgumentOutOfRangeException(nameof(dw));
        dw = Math.Min(dw, src.Width);
        dh = Math.Min(dh, src.Height);
        var dst = new Bitmap(new PixelSize(dw, dh), AwAUI.Graphics.PixelFormat.Bgra8888);
        try
        {
            byte* sp = (byte*)src.Address;
            byte* dp = (byte*)dst.Address;
            int ss = src.RowBytes, ds = dw * 4;
            int sw = src.Width, sh = src.Height;
            for (int y = 0; y < dh; y++)
            {
                ct.ThrowIfCancellationRequested();
                int y0 = (int)((long)y * sh / dh);
                int y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * sh / dh));
                if (y1 > sh) y1 = sh;
                byte* drow = dp + (long)y * ds;
                for (int x = 0; x < dw; x++)
                {
                    int x0 = (int)((long)x * sw / dw);
                    int x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * sw / dw));
                    if (x1 > sw) x1 = sw;
                    long b = 0, g = 0, r = 0, a = 0, n = 0;
                    for (int sy = y0; sy < y1; sy++)
                    {
                        byte* srow = sp + (long)sy * ss;
                        for (int sx = x0; sx < x1; sx++)
                        {
                            byte* p = srow + (long)sx * 4;
                            b += p[0]; g += p[1]; r += p[2]; a += p[3]; n++;
                        }
                    }
                    byte* o = drow + (long)x * 4;
                    o[0] = (byte)(b / n); o[1] = (byte)(g / n); o[2] = (byte)(r / n); o[3] = (byte)(a / n);
                }
            }
            dst.Invalidate();
            return dst;
        }
        catch
        {
            dst.Dispose();
            throw;
        }
    }

    /// <summary>Converts RGBA straight-alpha 8-bit to BGRA premultiplied 8-bit.</summary>
    public static byte[] RgbaToBgraPremultiplied(byte[] rgba, int pixelCount)
    {
        var dst = new byte[pixelCount * 4];
        for (int i = 0, o = 0; i < pixelCount * 4; i += 4, o += 4)
        {
            int r = rgba[i], g = rgba[i + 1], b = rgba[i + 2], a = rgba[i + 3];
            if (a != 255)
            {
                r = (r * a + 127) / 255;
                g = (g * a + 127) / 255;
                b = (b * a + 127) / 255;
            }
            dst[o] = (byte)b;
            dst[o + 1] = (byte)g;
            dst[o + 2] = (byte)r;
            dst[o + 3] = (byte)a;
        }
        return dst;
    }

    /// <summary>Tonemaps RGBA float32 (0..1 for SDR, may exceed 1 for HDR) into BGRA premultiplied 8-bit.</summary>
    public static byte[] FloatsToBgraPremultiplied(float[] rgba, int pixelCount)
    {
        var dst = new byte[pixelCount * 4];
        float peak = 0f;
        for (int i = 0; i < pixelCount * 4; i++)
        {
            if (float.IsFinite(rgba[i]) && rgba[i] > peak) peak = rgba[i];
        }
        float gain = peak > 1.25f ? 1f / (1f + (peak - 1f) * 0.6f) : 1f;
        for (int i = 0, o = 0; i < pixelCount * 4; i += 4, o += 4)
        {
            float r = Tone(rgba[i] * gain), g = Tone(rgba[i + 1] * gain), b = Tone(rgba[i + 2] * gain), a = Math.Clamp(rgba[i + 3], 0f, 1f);
            dst[o] = (byte)Math.Clamp((int)(b * a * 255f + 0.5f), 0, 255);
            dst[o + 1] = (byte)Math.Clamp((int)(g * a * 255f + 0.5f), 0, 255);
            dst[o + 2] = (byte)Math.Clamp((int)(r * a * 255f + 0.5f), 0, 255);
            dst[o + 3] = (byte)Math.Clamp((int)(a * 255f + 0.5f), 0, 255);
        }
        return dst;
    }

    private static float Tone(float v)
    {
        if (!float.IsFinite(v) || v <= 0f) return 0f;
        if (v <= 1f) return v;
        // Soft shoulder so HDR highlights stay visible after SDR tone mapping.
        return 1f - MathF.Exp(-(v - 1f) * 1.2f) * 0.65f;
    }

    /// <summary>Area-average box resample of premultiplied BGRA bytes. Only used for downscaling.</summary>
    public static byte[] ResizeBgra(byte[] src, int sw, int sh, int srcStride, int dw, int dh)
    {
        if (sw <= 0 || sh <= 0 || dw <= 0 || dh <= 0) return [];
        dw = Math.Min(dw, sw);
        dh = Math.Min(dh, sh);
        if (dw == sw && dh == sh && srcStride == sw * 4)
        {
            return src.AsSpan(0, sw * sh * 4).ToArray();
        }
        var dst = new byte[dw * dh * 4];
        for (int y = 0; y < dh; y++)
        {
            int y0 = (int)((long)y * sh / dh);
            int y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * sh / dh));
            if (y1 > sh) y1 = sh;
            for (int x = 0; x < dw; x++)
            {
                int x0 = (int)((long)x * sw / dw);
                int x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * sw / dw));
                if (x1 > sw) x1 = sw;
                long b = 0, g = 0, r = 0, a = 0, n = 0;
                for (int sy = y0; sy < y1; sy++)
                {
                    int row = sy * srcStride;
                    for (int sx = x0; sx < x1; sx++)
                    {
                        int i = row + sx * 4;
                        b += src[i]; g += src[i + 1]; r += src[i + 2]; a += src[i + 3]; n++;
                    }
                }
                int o = (y * dw + x) * 4;
                dst[o] = (byte)(b / n); dst[o + 1] = (byte)(g / n); dst[o + 2] = (byte)(r / n); dst[o + 3] = (byte)(a / n);
            }
        }
        return dst;
    }

    public static (int W, int H) FitWithin(int width, int height, int maxEdge)
    {
        if (width <= 0 || height <= 0) return (0, 0);
        if (maxEdge <= 0) maxEdge = 256;
        double scale = Math.Min(1.0, (double)maxEdge / Math.Max(width, height));
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
}
