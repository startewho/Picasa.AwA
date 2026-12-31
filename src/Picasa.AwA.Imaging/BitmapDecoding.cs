using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Graphics;
using Picasa.AwA.Core;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;

namespace Picasa.AwA.Imaging;

/// <summary>One decoded animation frame. The Bitmap is owned by the callback receiver (dispose it when replaced/discarded).</summary>
public sealed record AnimationFrame(int Index, int FrameCount, int Loop, Bitmap Image, TimeSpan Duration);

/// <summary>Result of a direct-to-bitmap decode; the Bitmap and optional display levels are owned by the caller.</summary>
public sealed record BitmapDecodeResult(
    Bitmap Bitmap,
    int SourceWidth,
    int SourceHeight,
    int Width,
    int Height,
    bool WasDownscaled,
    int ScaleDenominator,
    bool ToneMapped,
    string? Note)
{
    /// <summary>Prebuilt downscaled display levels (owned); empty unless requested at decode time.</summary>
    public IReadOnlyList<Bitmap> Levels { get; init; } = Array.Empty<Bitmap>();

    /// <summary>Disposes the base Bitmap and every display level.</summary>
    public void DisposeAll()
    {
        foreach (var level in Levels)
        {
            try { level.Dispose(); } catch { }
        }
        Bitmap.Dispose();
    }
}

/// <summary>One-stop first-frame result: header/exif and the decoded bitmap come from a single decoder open.</summary>
public sealed record DecodedFirstFrame(ImageHeader Header, ExifInfo Exif, BitmapDecodeResult Decode);

public sealed partial class ImageCodecService
{
    /// <summary>
    /// Decodes one frame straight into an AwAUI.Graphics.Bitmap (BGRA8888 premultiplied, unmanaged pixels).
    /// No intermediate decoded-image or byte[] copy exists on the normal 8-bit path, which roughly cuts
    /// peak memory to the destination bitmap + codec working buffers.
    /// </summary>
    public async Task<BitmapDecodeResult> DecodeFrameToBitmapAsync(MediaItem item, int frameIndex, long maxPixels, CancellationToken ct = default, bool buildDisplayLevels = false)
    {
        maxPixels = Math.Max(65_536, maxPixels);
        return await Task.Run(async () =>
        {
            using var lease = await OpenLeaseAsync(item, ct).ConfigureAwait(false);
            var decoder = lease.Decoder;
            if (frameIndex < 0) frameIndex = 0;
            if (frameIndex >= decoder.FrameCount) frameIndex = decoder.FrameCount - 1;
            var frame = decoder.GetFrame(frameIndex);
            return DecodeFrameToBitmapCore(frame, maxPixels, buildDisplayLevels, ct);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the image once, builds its header (optionally reading EXIF/ICC metadata) and decodes frame 0.
    /// Display pyramid levels are built for still/multi-page images but skipped for animations.
    /// </summary>
    public async Task<DecodedFirstFrame> DecodeFirstFrameWithInfoAsync(MediaItem item, long maxPixels, bool readMetadata, bool buildDisplayLevels = true, CancellationToken ct = default)
    {
        maxPixels = Math.Max(65_536, maxPixels);
        return await Task.Run(async () =>
        {
            using var lease = await OpenLeaseAsync(item, ct).ConfigureAwait(false);
            var decoder = lease.Decoder;
            var frame = decoder.GetFrame(0);
            var info = frame.Info;
            var header = BuildHeader(item, decoder, frame, info, readMetadata, out var exif);
            var decoded = DecodeFrameToBitmapCore(frame, maxPixels, buildDisplayLevels && header.FrameKind != FrameKind.Animation, ct);
            return new DecodedFirstFrame(header, exif, decoded);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>Creates a detached snapshot of a displayed bitmap so pyramid levels can be built off the UI thread safely.</summary>
    public static Bitmap CloneBitmapForDisplayLevels(Bitmap source)
    {
        var copy = new Bitmap(new PixelSize(source.Width, source.Height), AwAUI.Graphics.PixelFormat.Bgra8888);
        try
        {
            source.CopyTo(copy);
            copy.Invalidate();
            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    /// <summary>Builds downscaled display levels from a detached snapshot (call off the UI thread).</summary>
    public static IReadOnlyList<Bitmap> BuildDisplayLevels(Bitmap source, CancellationToken ct = default) => BitmapPyramid.BuildLevels(source, ct: ct);

    private BitmapDecodeResult DecodeFrameToBitmapCore(ImageFrame frame, long maxPixels, bool buildDisplayLevels, CancellationToken ct)
    {
        var info = frame.Info;
        var swap = info.SwapsDimensions;
        int sourceW = swap ? info.Height : info.Width;
        int sourceH = swap ? info.Width : info.Height;
        // Allow up to 2x the pixel budget for the decoder's power-of-two scale step, then area-resample down
        // to the exact budget. This avoids dropping from e.g. 3 MP to 0.75 MP when the viewport budget is 2.5 MP.
        int sd = ChooseScale(info, maxPixels, targetEdge: 0, budgetOvershoot: 2.0);
        var options = new DecodeOptions { ApplyOrientation = true, ScaleDenominator = sd };
        var bmp = DecodeFrameToNewBitmap(frame, options, ct, out bool toneMapped);
        try
        {
            long currentPixels = (long)bmp.Width * bmp.Height;
            if (currentPixels > maxPixels * 1.02)
            {
                double factor = Math.Sqrt((double)maxPixels / currentPixels);
                int tw = Math.Max(1, (int)Math.Floor(bmp.Width * factor));
                int th = Math.Max(1, (int)Math.Floor(bmp.Height * factor));
                if (tw < bmp.Width || th < bmp.Height)
                {
                    var shrunk = PixelOps.ResizeBitmap(bmp, tw, th, ct);
                    bmp.Dispose();
                    bmp = shrunk;
                }
            }
            bool downscaled = bmp.Width != sourceW || bmp.Height != sourceH;
            var levels = buildDisplayLevels ? BitmapPyramid.BuildLevels(bmp) : Array.Empty<Bitmap>();
            return new BitmapDecodeResult(bmp, sourceW, sourceH, bmp.Width, bmp.Height, downscaled, sd, toneMapped, toneMapped ? Text("codec.note.toneMapped") : null)
            {
                Levels = levels,
            };
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
    }

    /// <summary>Decodes a thumbnail straight into a Bitmap, preferring embedded previews and direct scaled decode.</summary>
    public async Task<(Bitmap Bitmap, bool FromEmbedded)> DecodeThumbnailToBitmapAsync(MediaItem item, int maxEdge, CancellationToken ct = default)
    {
        maxEdge = Math.Clamp(maxEdge, 48, 1024);
        return await Task.Run(async () =>
        {
            using var lease = await OpenLeaseAsync(item, ct).ConfigureAwait(false);
            var decoder = lease.Decoder;
            var frame = decoder.GetFrame(0);
            var info = frame.Info;
            int mainEdge = Math.Max(info.Width, info.Height);

            try
            {
                if (frame.TryGetThumbnail(out var thumb))
                {
                    using (thumb)
                    {
                        if (Math.Max(thumb.Width, thumb.Height) >= maxEdge * 0.72 || mainEdge <= maxEdge)
                        {
                            var pixels = ConvertToBgra(thumb, out _);
                            var (tw, th) = PixelOps.FitWithin(thumb.Width, thumb.Height, maxEdge);
                            return (BitmapFromBgraRows(pixels, thumb.Width, thumb.Height, tw, th), true);
                        }
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { /* fall back to the main frame */ }

            int sd = ChooseScale(info, maxPixels: 0, targetEdge: maxEdge);
            var options = new DecodeOptions { ApplyOrientation = true, ScaleDenominator = sd };
            var bmp = DecodeFrameToNewBitmap(frame, options, ct, out _);
            var (dw, dh) = PixelOps.FitWithin(bmp.Width, bmp.Height, maxEdge);
            if (dw == bmp.Width && dh == bmp.Height) return (bmp, false);
            var small = PixelOps.ResizeBitmap(bmp, dw, dh, ct);
            bmp.Dispose();
            return (small, false);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Plays an animation sequentially through one decoder session. Each callback receives a freshly decoded
    /// Bitmap whose ownership passes to the receiver. The callback runs on the decoding worker thread.
    /// </summary>
    public async Task PlayAnimationAsync(MediaItem item, long maxPixels, Action<AnimationFrame> onFrame, CancellationToken ct)
    {
        maxPixels = Math.Max(65_536, maxPixels);
        using var lease = await OpenLeaseAsync(item, ct).ConfigureAwait(false);
        var decoder = lease.Decoder;
        int count = decoder.FrameCount;
        var firstInfo = decoder.GetFrame(0).Info;
        int sd = ChooseScale(firstInfo, maxPixels, targetEdge: 0);
        var options = new DecodeOptions { ApplyOrientation = true, ScaleDenominator = sd };

        if (count <= 1)
        {
            var frame0 = decoder.GetFrame(0);
            var single = DecodeFrameToNewBitmap(frame0, options, ct, out _);
            onFrame(new AnimationFrame(0, 1, 0, single, TimeSpan.FromSeconds(3)));
            return;
        }

        int loopCount = decoder.LoopCount ?? 0; // 0 = infinite per animation conventions
        int loop = 0;
        while (!ct.IsCancellationRequested)
        {
            for (int i = 0; i < count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var frame = decoder.GetFrame(i);
                var bmp = DecodeFrameToNewBitmap(frame, options, ct, out _);
                if ((double)bmp.Width * bmp.Height > maxPixels * 1.05)
                {
                    int edge = (int)Math.Sqrt(maxPixels);
                    var (tw, th) = PixelOps.FitWithin(bmp.Width, bmp.Height, edge);
                    var small = PixelOps.ResizeBitmap(bmp, tw, th);
                    bmp.Dispose();
                    bmp = small;
                }
                var duration = frame.Duration ?? TimeSpan.FromMilliseconds(100);
                if (duration < TimeSpan.FromMilliseconds(20)) duration = TimeSpan.FromMilliseconds(20);
                if (duration > TimeSpan.FromSeconds(30)) duration = TimeSpan.FromSeconds(30);
                bool handedOff = false;
                try
                {
                    onFrame(new AnimationFrame(i, count, loop, bmp, duration));
                    handedOff = true;
                }
                finally
                {
                    if (!handedOff) bmp.Dispose();
                }
                await Task.Delay(duration, ct).ConfigureAwait(false);
            }
            loop++;
            if (loopCount > 0 && loop >= loopCount) break;
        }
    }

    /// <summary>
    /// Fast path: decode directly into an unmanaged AwAUI Bitmap. On dimension mismatch (e.g. trailing EXIF orientation
    /// on a forward stream), float/HDR sources or scale variants the codec rejects, fall back to IDecodedImage + convert.
    /// </summary>
    private static Bitmap DecodeFrameToNewBitmap(ImageFrame frame, DecodeOptions options, CancellationToken ct, out bool toneMapped)
    {
        toneMapped = false;
        var (ow, oh) = options.GetOutputSize(frame.Info);
        if (ow <= 0 || oh <= 0) throw new InvalidDataException("Invalid image output size.");
        long bytes = (long)ow * oh * 4;
        if (bytes > int.MaxValue) throw new InvalidDataException("Image output buffer exceeds the limit; reduce the decode budget.");

        var bmp = new Bitmap(new PixelSize(ow, oh), AwAUI.Graphics.PixelFormat.Bgra8888);
        try
        {
            unsafe
            {
                var span = new Span<byte>((void*)bmp.Address, (int)bytes);
                frame.CopyPixels(null, Sdcb.SimdCodecs.Abstractions.PixelFormat.Bgra32Premultiplied, span, ow * 4, options, ct);
            }
            bmp.Invalidate();
            return bmp;
        }
        catch (OperationCanceledException)
        {
            bmp.Dispose();
            throw;
        }
        catch (Exception ex) when (IsFallbackException(ex))
        {
            bmp.Dispose();
            using var decoded = frame.Decode(options, ct);
            int w = decoded.Width, h = decoded.Height;
            var pixels = ConvertToBgra(decoded, out toneMapped);
            var fb = new Bitmap(new PixelSize(w, h), AwAUI.Graphics.PixelFormat.Bgra8888);
            try
            {
                for (int y = 0; y < h; y++) pixels.AsSpan(y * w * 4, w * 4).CopyTo(fb.GetRow(y));
                fb.Invalidate();
                return fb;
            }
            catch
            {
                fb.Dispose();
                throw;
            }
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
    }

    private static bool IsFallbackException(Exception ex) =>
        ex is NotSupportedException or ArgumentException or InvalidDataException or InvalidOperationException;

    private static Bitmap BitmapFromBgraRows(byte[] pixels, int w, int h, int targetW, int targetH)
    {
        byte[] final = targetW == w && targetH == h ? pixels : PixelOps.ResizeBgra(pixels, w, h, w * 4, targetW, targetH);
        var bmp = new Bitmap(new PixelSize(targetW, targetH), AwAUI.Graphics.PixelFormat.Bgra8888);
        try
        {
            for (int y = 0; y < targetH; y++) final.AsSpan(y * targetW * 4, targetW * 4).CopyTo(bmp.GetRow(y));
            bmp.Invalidate();
            return bmp;
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
    }
}
