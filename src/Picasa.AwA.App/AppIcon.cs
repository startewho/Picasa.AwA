using System;
using System.IO;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;

namespace Picasa.AwA.App;

/// <summary>
/// Procedurally renders the Picasa.AwA brand icon (blue-violet rounded tile with a white photo glyph)
/// so the window icon, Windows exe icon and Android launcher icon share one AOT-safe source.
/// </summary>
public static class AppIcon
{
    /// <summary>
    /// Window startup icon: decodes the pre-rendered icon embedded from assets instead of running the procedural
    /// renderer on the UI thread (saves ~20ms per cold start). Falls back to the procedural renderer if unavailable.
    /// </summary>
    public static Bitmap CreateWindowBitmap(int size)
    {
        string? resource = size switch
        {
            256 => "Picasa.AwA.App.Assets.app-icon.png",
            64 => "Picasa.AwA.App.Assets.app-icon-64.png",
            _ => null,
        };
        if (resource is not null)
        {
            try
            {
                using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream(resource);
                if (stream is not null)
                {
                    var bytes = new byte[checked((int)stream.Length)];
                    stream.ReadExactly(bytes);
                    var bitmap = PngCodec.Decode(bytes);
                    if (bitmap.Width == size && bitmap.Height == size) return bitmap;
                    bitmap.Dispose();
                }
            }
            catch { /* fall back to the procedural icon */ }
        }
        return CreateBitmap(size);
    }

    public static Bitmap CreateBitmap(int size)
    {
        size = Math.Clamp(size, 16, 1024);
        var bmp = new Bitmap(new PixelSize(size, size), AwAUI.Graphics.PixelFormat.Bgra8888);
        const int SS = 3; // 3x3 supersampling for smooth edges at small sizes
        double inv = 256.0 / size;
        double samples = SS * SS;
        for (int y = 0; y < size; y++)
        {
            var row = bmp.GetRow(y);
            for (int x = 0; x < size; x++)
            {
                double br = 0, bg = 0, bb = 0, ba = 0;
                for (int sy = 0; sy < SS; sy++)
                {
                    for (int sx = 0; sx < SS; sx++)
                    {
                        double cx = (x + (sx + 0.5) / SS) * inv;
                        double cy = (y + (sy + 0.5) / SS) * inv;
                        var (r, g, b, a) = Sample(cx, cy);
                        if (a <= 0) continue;
                        br += b * a; bg += g * a; bb += r * a; ba += a;
                    }
                }
                int o = x * 4;
                row[o] = (byte)Math.Clamp((int)(br / samples + 0.5), 0, 255);
                row[o + 1] = (byte)Math.Clamp((int)(bg / samples + 0.5), 0, 255);
                row[o + 2] = (byte)Math.Clamp((int)(bb / samples + 0.5), 0, 255);
                row[o + 3] = (byte)Math.Clamp((int)(ba / samples * 255.0 + 0.5), 0, 255);
            }
        }
        bmp.Invalidate();
        return bmp;
    }

    private static (double R, double G, double B, double A) Sample(double x, double y)
    {
        // Rounded tile with a small transparent margin so the OS icon mask/shadow looks natural.
        if (SdfRoundRect(x, y, 8, 8, 248, 248, 56) > 0) return (0, 0, 0, 0);

        double t = Math.Clamp((x + y - 16) / 480.0, 0, 1);
        double r = 79 + (123 - 79) * t;
        double g = 141 + (92 - 141) * t;
        double b = 247 + (245 - 247) * t;
        // Soft top-left highlight.
        double hx = x - 82, hy = y - 66;
        double hl = Math.Clamp(1.0 - Math.Sqrt(hx * hx + hy * hy) / 190.0, 0, 1) * 20;
        r = Math.Min(255, r + hl); g = Math.Min(255, g + hl); b = Math.Min(255, b + hl);

        bool white = false;
        double outer = SdfRoundRect(x, y, 54, 62, 202, 186, 24);
        double inner = SdfRoundRect(x, y, 69, 77, 187, 171, 12);
        if (outer <= 0 && inner >= 0) white = true;

        double sx = x - 96, sy = y - 101;
        if (sx * sx + sy * sy <= 12.5 * 12.5) white = true;

        if (inner < 0)
        {
            if (InTriangle(x, y, 76, 168, 122, 108, 160, 154)) white = true;
            else if (InTriangle(x, y, 130, 168, 166, 124, 192, 168)) white = true;
        }

        return white ? (255, 255, 255, 1) : (r, g, b, 1);
    }

    private static double SdfRoundRect(double px, double py, double x0, double y0, double x1, double y1, double radius)
    {
        double cx = (x0 + x1) * 0.5, cy = (y0 + y1) * 0.5;
        double qx = Math.Abs(px - cx) - ((x1 - x0) * 0.5 - radius);
        double qy = Math.Abs(py - cy) - ((y1 - y0) * 0.5 - radius);
        double ax = Math.Max(qx, 0), ay = Math.Max(qy, 0);
        return Math.Sqrt(ax * ax + ay * ay) + Math.Min(Math.Max(qx, qy), 0) - radius;
    }

    private static bool InTriangle(double px, double py, double ax, double ay, double bx, double by, double cx, double cy)
    {
        double d1 = Cross(px, py, ax, ay, bx, by);
        double d2 = Cross(px, py, bx, by, cx, cy);
        double d3 = Cross(px, py, cx, cy, ax, ay);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0;
        bool pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    private static double Cross(double px, double py, double ax, double ay, double bx, double by) =>
        (px - bx) * (ay - by) - (ax - bx) * (py - by);
}
