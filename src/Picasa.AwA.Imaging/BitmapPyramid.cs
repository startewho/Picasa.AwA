using System;
using System.Collections.Generic;
using AwAUI;
using AwAUI.Graphics;

namespace Picasa.AwA.Imaging;

/// <summary>
/// Builds a small power-of-two display pyramid for a decoded Bitmap. The stage picks the bitmap whose size is
/// closest to the on-screen device size and always draws it with level-0 bilinear sampling, avoiding AwAUI's
/// synchronous per-level mip generation (which scans the full source bitmap and causes visible zoom hitches).
/// </summary>
internal static class BitmapPyramid
{
    public const int MinimumEdge = 64;

    public static IReadOnlyList<Bitmap> BuildLevels(Bitmap source, int minimumEdge = MinimumEdge)
    {
        var levels = new List<Bitmap>();
        try
        {
            var current = source;
            for (int i = 0; i < 16; i++)
            {
                int maxEdge = Math.Max(current.Width, current.Height);
                if (maxEdge <= minimumEdge) break;
                if (current.Width <= 1 && current.Height <= 1) break;
                var next = DownscaleHalf(current);
                levels.Add(next);
                current = next;
            }
            return levels;
        }
        catch
        {
            foreach (var level in levels) { try { level.Dispose(); } catch { } }
            throw;
        }
    }

    /// <summary>Fast 2x2 box filter from one premultiplied BGRA level to the next (odd edges average 1-2 pixels).</summary>
    private static unsafe Bitmap DownscaleHalf(Bitmap src)
    {
        int sw = src.Width, sh = src.Height;
        int dw = Math.Max(1, sw / 2), dh = Math.Max(1, sh / 2);
        var dst = new Bitmap(new PixelSize(dw, dh), PixelFormat.Bgra8888);
        try
        {
            byte* sp = (byte*)src.Address;
            byte* dp = (byte*)dst.Address;
            int ss = src.RowBytes, ds = dw * 4;
            for (int y = 0; y < dh; y++)
            {
                int y0 = y * 2, y1 = Math.Min(sh, y0 + 2);
                int rows = y1 - y0;
                byte* drow = dp + (long)y * ds;
                for (int x = 0; x < dw; x++)
                {
                    int x0 = x * 2, x1 = Math.Min(sw, x0 + 2);
                    int n = rows * (x1 - x0);
                    int b = 0, g = 0, r = 0, a = 0;
                    for (int sy = y0; sy < y1; sy++)
                    {
                        byte* srow = sp + (long)sy * ss;
                        for (int sx = x0; sx < x1; sx++)
                        {
                            byte* p = srow + (long)sx * 4;
                            b += p[0]; g += p[1]; r += p[2]; a += p[3];
                        }
                    }
                    byte* o = drow + (long)x * 4;
                    int half = n >> 1;
                    o[0] = (byte)((b + half) / n);
                    o[1] = (byte)((g + half) / n);
                    o[2] = (byte)((r + half) / n);
                    o[3] = (byte)((a + half) / n);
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
}
