using System;
using System.Collections.Generic;
using System.Threading;
using AwAUI;
using AwAUI.Graphics;

namespace Picasa.AwA.Imaging;

/// <summary>
/// Builds a dense geometric display pyramid (~1.4x steps) for a decoded Bitmap. The stage picks a level just
/// above the on-screen device width so drawing always downsamples (never upsamples a half-size level up to
/// the viewport) and keeps the source ratio below AwAUI's sqrt(2) mip threshold for sharp, hitch-free zooming.
/// </summary>
internal static class BitmapPyramid
{
    public const int MinimumEdge = 64;
    private const double LevelDivisor = 1.4;

    public static IReadOnlyList<Bitmap> BuildLevels(Bitmap source, int minimumEdge = MinimumEdge, CancellationToken ct = default)
    {
        var levels = new List<Bitmap>();
        try
        {
            var current = source;
            for (int i = 0; i < 24; i++)
            {
                ct.ThrowIfCancellationRequested();
                int maxEdge = Math.Max(current.Width, current.Height);
                if (maxEdge <= minimumEdge) break;
                int dw = Math.Max(1, (int)Math.Round(current.Width / LevelDivisor));
                int dh = Math.Max(1, (int)Math.Round(current.Height / LevelDivisor));
                if (dw >= current.Width && dh >= current.Height) break;
                var next = PixelOps.ResizeBitmap(current, dw, dh, ct);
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
}
