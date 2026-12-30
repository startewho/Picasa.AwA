using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Picasa.AwA.Core;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdCodecs.Color.Icc;
using Sdcb.SimdCodecs.Exif;

namespace Picasa.AwA.Imaging;

/// <summary>SimdCodecs-backed inspection, thumbnail, frame and animation decoding.</summary>
public sealed partial class ImageCodecService
{
    private sealed class SessionLease(ImageDecoder decoder) : IDisposable
    {
        public ImageDecoder Decoder { get; } = decoder;
        public void Dispose() => Decoder.Dispose();
    }

    private readonly Func<string, object?[], string>? _text;

    public ImageCodecService(Func<string, object?[], string>? text = null) => _text = text;

    private string Text(string key, params object?[] args) =>
        _text is not null ? _text(key, args) : DefaultText(key, args);

    private static string DefaultText(string key, object?[] args) => key switch
    {
        "format.unknown" => "Unknown format",
        "codec.error.fileNotFound" => "Image file not found.",
        "codec.error.heifVariant" => "This HEIC variant is not supported yet (only static HEVC images are supported)",
        "codec.error.heifDisabled" => "HEIC decoding component is not enabled",
        "codec.error.unsupportedFormat" => "This image format is not supported by this version",
        "codec.error.corrupt" => "The image data is corrupted or the format is not supported",
        "codec.error.corruptWithDetail" => string.Format(CultureInfo.InvariantCulture, "The image data is corrupted or the format is not supported: {0}", args),
        "codec.error.decodeFailed" => string.Format(CultureInfo.InvariantCulture, "Unable to decode image data: {0}", args),
        "codec.error.fileMissing" => "File not found",
        "codec.error.noPermission" => "No read permission",
        "codec.error.readFailed" => string.Format(CultureInfo.InvariantCulture, "Read failed: {0}", args),
        "codec.error.outOfMemory" => "Image is too large (out of memory)",
        "codec.error.openFailed" => string.Format(CultureInfo.InvariantCulture, "Unable to open: {0}", args),
        "codec.note.toneMapped" => "HDR/float tone-mapped to SDR",
        "codec.note.sceneReferred" => "Scene-referred float",
        "codec.transfer.unspecified" => "Unspecified (displayed as sRGB)",
        _ => key,
    };

    private async Task<SessionLease> OpenLeaseAsync(MediaItem item, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath))
        {
            return new SessionLease(ImageDecoder.Open(item.FilePath));
        }
        if (item.OpenReadAsync is null)
            throw new FileNotFoundException(Text("codec.error.fileNotFound"), item.Location);
        var stream = await item.OpenReadAsync(ct).ConfigureAwait(false);
        try
        {
            return new SessionLease(ImageDecoder.Open(stream, leaveOpen: false));
        }
        catch
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    // ----------------------------------------------------------------- inspect

    public async Task<MediaScanResult> InspectAsync(MediaItem item, bool readMetadata, CancellationToken ct = default)
    {
        try
        {
            return await Task.Run(async () =>
            {
                using var lease = await OpenLeaseAsync(item, ct).ConfigureAwait(false);
                var decoder = lease.Decoder;
                var frame = decoder.GetFrame(0);
                var info = frame.Info;
                var header = BuildHeader(item, decoder, frame, info, readMetadata, out var exif);
                return new MediaScanResult(item, header, exif, null);
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new MediaScanResult(item, null, ExifInfo.Empty, FriendlyError(item, ex));
        }
    }

    private ImageHeader BuildHeader(MediaItem item, ImageDecoder decoder, ImageFrame frame, ImageInfo info, bool readMetadata, out ExifInfo exif)
    {
        exif = ExifInfo.Empty;
        var formatId = FormatIdOf(decoder.Format);
        var frameCount = Math.Max(1, decoder.FrameCount);
        var loopCount = decoder.LoopCount;
        var kind = frameCount <= 1
            ? FrameKind.Still
            : loopCount is not null ? FrameKind.Animation
            : formatId is "ico" or "cur" ? FrameKind.IconSizes
            : FrameKind.Pages;

        var swap = info.SwapsDimensions;
        var width = swap ? info.Height : info.Width;
        var height = swap ? info.Width : info.Height;
        var isHdr = info.ColorEncoding.Transfer is TransferFunction.Pq or TransferFunction.Hlg
                    || info.SampleFormat == SampleFormat.Float32;

        string? iccDescription = null;
        if (readMetadata)
        {
            try
            {
                var metadata = frame.Metadata;
                if (!metadata.Icc.IsEmpty)
                {
                    iccDescription = SafeIccDescription(metadata.Icc.Span);
                }
                if (!metadata.Xmp.IsEmpty && ContainsAscii(metadata.Xmp.Span, "hdrgm"u8))
                    isHdr = true;
                if (!metadata.Exif.IsEmpty)
                {
                    exif = ParseExif(metadata.Exif.Span);
                }
            }
            catch
            {
                // Metadata is best-effort; pixels remain viewable.
            }
        }

        var dpiX = info.Resolution?.DpiX;
        var dpiY = info.Resolution?.DpiY;
        var header = new ImageHeader
        {
            FormatId = formatId,
            FormatName = formatId == "unknown" ? Text("format.unknown") : FormatCatalog.NameOf(formatId),
            StoredWidth = info.Width,
            StoredHeight = info.Height,
            Width = width,
            Height = height,
            BitDepth = info.BitDepth,
            SampleFormat = info.SampleFormat.ToString(),
            Channels = info.Channels,
            HasAlpha = info.Channels is 2 or 4,
            FrameCount = frameCount,
            FrameKind = kind,
            Orientation = (int)info.Orientation,
            ColorPrimaries = PrimariesText(info.ColorEncoding.Primaries),
            TransferFunction = TransferText(info.ColorEncoding.Transfer),
            IsHdr = isHdr,
            IccDescription = iccDescription,
            HasIccProfile = iccDescription is not null,
            HasEmbeddedThumbnail = info.HasThumbnail,
            LoopCount = loopCount,
            DpiX = dpiX is > 0 and < 100000 ? dpiX : null,
            DpiY = dpiY is > 0 and < 100000 ? dpiY : null,
            Note = info.ColorEncoding.Float == FloatSemantics.SceneReferred ? Text("codec.note.sceneReferred") : null,
        };
        return header;
    }

    private static bool ContainsAscii(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle) => haystack.IndexOf(needle) >= 0;

    private static string? SafeIccDescription(ReadOnlySpan<byte> profile)
    {
        try
        {
            var text = IccProfiles.Describe(profile);
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static ExifInfo ParseExif(ReadOnlySpan<byte> exifBlock)
    {
        try
        {
            var exif = ExifReader.FromTiff(exifBlock);
            if (exif is null) return ExifInfo.Empty;
            string? exposure = null;
            if (exif.ExposureTime is { } et)
            {
                var v = et.ToDouble();
                exposure = v <= 0 ? null : v < 0.5 ? "1/" + Math.Round(1.0 / v).ToString("0", CultureInfo.InvariantCulture) + " s" : v.ToString("0.#", CultureInfo.InvariantCulture) + " s";
            }
            string? fNumber = exif.FNumber is { } fn && fn.ToDouble() > 0 ? "f/" + fn.ToDouble().ToString("0.#", CultureInfo.InvariantCulture) : null;
            string? focal = exif.FocalLength is { } fl && fl.ToDouble() > 0 ? fl.ToDouble().ToString("0.#", CultureInfo.InvariantCulture) + " mm" : null;
            string? gps = null;
            if (exif.Gps is { } g)
            {
                gps = g.Latitude.ToString("0.#####", CultureInfo.InvariantCulture) + ", " + g.Longitude.ToString("0.#####", CultureInfo.InvariantCulture);
            }
            return new ExifInfo
            {
                Make = Clean(exif.Make),
                Model = Clean(exif.Model),
                Lens = FindLensModel(exif),
                CapturedAt = exif.CaptureTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                ExposureTime = exposure,
                FNumber = fNumber,
                Iso = exif.Iso,
                FocalLength = focal,
                FocalLength35 = exif.FocalLengthIn35mm,
                Software = Clean(exif.Software),
                Artist = Clean(exif.Artist),
                Copyright = Clean(exif.Copyright),
                HasGps = gps is not null,
                GpsText = gps,
            };
        }
        catch
        {
            return ExifInfo.Empty;
        }
    }

    private static string? FindLensModel(ExifMetadata exif)
    {
        // LensModel = 0xA434 (42036), stored as ASCII bytes in the raw tag.
        if (!exif.RawTags.TryGetValue(0xA434, out var tag) || tag.Bytes is null || tag.Bytes.Length == 0) return null;
        try
        {
            var text = System.Text.Encoding.ASCII.GetString(tag.Bytes).TrimEnd('\0', ' ');
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch { return null; }
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().TrimEnd('\0');

    public static string FormatIdOf(ImageFormat format) => format switch
    {
        ImageFormat.Jpeg => "jpeg",
        ImageFormat.Png => "png",
        ImageFormat.Webp => "webp",
        ImageFormat.Gif => "gif",
        ImageFormat.Tiff => "tiff",
        ImageFormat.Bmp => "bmp",
        ImageFormat.Ico => "ico",
        ImageFormat.Cur => "cur",
        ImageFormat.Qoi => "qoi",
        ImageFormat.Pnm or ImageFormat.Pfm => "pnm",
        ImageFormat.Jpeg2000 => "jp2",
        ImageFormat.Jbig2 => "jbig2",
        ImageFormat.Heif => "heif",
        ImageFormat.Avif => "avif",
        _ => "unknown",
    };

    private static string PrimariesText(ColorPrimaries p) => p switch
    {
        ColorPrimaries.BT709 => "sRGB / BT.709",
        ColorPrimaries.DisplayP3 => "Display P3",
        ColorPrimaries.DciP3 => "DCI-P3",
        ColorPrimaries.BT2020 => "BT.2020",
        ColorPrimaries.BT470BG or ColorPrimaries.SMPTE170M => "BT.601",
        _ => p.ToString(),
    };

    private string TransferText(TransferFunction t) => t switch
    {
        TransferFunction.Srgb => "sRGB",
        TransferFunction.Pq => "PQ (HDR)",
        TransferFunction.Hlg => "HLG (HDR)",
        TransferFunction.Linear => "Linear",
        TransferFunction.Unspecified => Text("codec.transfer.unspecified"),
        _ => t.ToString(),
    };

    private string FriendlyError(MediaItem item, Exception ex)
    {
        if (ex is NotSupportedException or PlatformNotSupportedException)
        {
            if (FormatCatalog.IdFromExtension(item.Extension) == "heif" || item.Extension is "heic" or "heif")
                return CodecBootstrapper.HeifAvailable ? Text("codec.error.heifVariant") : Text("codec.error.heifDisabled");
            return Text("codec.error.unsupportedFormat");
        }
        if (ex is InvalidDataException ide)
        {
            var msg = ide.Message;
            return string.IsNullOrWhiteSpace(msg) ? Text("codec.error.corrupt") : Text("codec.error.decodeFailed", Shorten(msg, 120));
        }
        if (ex is FileNotFoundException or DirectoryNotFoundException) return Text("codec.error.fileMissing");
        if (ex is UnauthorizedAccessException) return Text("codec.error.noPermission");
        if (ex is IOException io) return Text("codec.error.readFailed", Shorten(io.Message, 100));
        if (ex is OutOfMemoryException) return Text("codec.error.outOfMemory");
        return Text("codec.error.openFailed", Shorten(ex.Message, 120));
    }

    private static string Shorten(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    // ----------------------------------------------------------------- thumbnails

    public async Task<ThumbnailData> DecodeThumbnailAsync(MediaItem item, int maxEdge, CancellationToken ct = default)
    {
        maxEdge = Math.Clamp(maxEdge, 48, 1024);
        return await Task.Run(async () =>
        {
            using var lease = await OpenLeaseAsync(item, ct).ConfigureAwait(false);
            var decoder = lease.Decoder;
            var frame = decoder.GetFrame(0);
            IDecodedImage? chosen = null;
            bool fromEmbedded = false;
            try
            {
                if (frame.TryGetThumbnail(out var thumb))
                {
                    var t = (IDecodedImage)thumb;
                    if (Math.Max(t.Width, t.Height) >= maxEdge * 0.72 || Math.Max(frame.Info.Width, frame.Info.Height) <= maxEdge)
                    {
                        chosen = t;
                        fromEmbedded = true;
                    }
                    else
                    {
                        t.Dispose();
                    }
                }
            }
            catch
            {
                chosen = null;
            }

            bool downscaled = false;
            if (chosen is null)
            {
                var info = frame.Info;
                int sd = ChooseScale(info, maxPixels: 0, targetEdge: maxEdge);
                IDecodedImage decoded;
                try
                {
                    decoded = frame.Decode(new DecodeOptions { ApplyOrientation = true, ScaleDenominator = sd }, ct);
                }
                catch (Exception ex) when (sd > 1 && ex is NotSupportedException or InvalidDataException)
                {
                    decoded = frame.Decode(new DecodeOptions { ApplyOrientation = true }, ct);
                    sd = 1;
                }
                chosen = decoded;
                downscaled = sd > 1;
            }

            using (chosen)
            {
                var converted = ConvertToBgra(chosen, out var toneMapped);
                var (tw, th) = PixelOps.FitWithin(chosen.Width, chosen.Height, maxEdge);
                byte[] final = tw == chosen.Width && th == chosen.Height
                    ? converted
                    : PixelOps.ResizeBgra(converted, chosen.Width, chosen.Height, chosen.Width * 4, tw, th);
                return new ThumbnailData(final, tw, th, tw * 4, fromEmbedded);
            }
        }, ct).ConfigureAwait(false);
    }

    // ----------------------------------------------------------------- full frame

    public async Task<DecodedImage> DecodeFrameAsync(MediaItem item, int frameIndex, long maxPixels, CancellationToken ct = default)
    {
        maxPixels = Math.Max(65_536, maxPixels);
        return await Task.Run(async () =>
        {
            using var lease = await OpenLeaseAsync(item, ct).ConfigureAwait(false);
            var decoder = lease.Decoder;
            if (frameIndex < 0) frameIndex = 0;
            if (frameIndex >= decoder.FrameCount) frameIndex = decoder.FrameCount - 1;
            var frame = decoder.GetFrame(frameIndex);
            var info = frame.Info;
            var sd = ChooseScale(info, maxPixels, targetEdge: 0);
            IDecodedImage decoded;
            try
            {
                decoded = frame.Decode(new DecodeOptions { ApplyOrientation = true, ScaleDenominator = sd }, ct);
            }
            catch (Exception ex) when (sd > 1 && ex is NotSupportedException or InvalidDataException)
            {
                // Some rare variants cannot scale; decode full and downscale in our code.
                decoded = frame.Decode(new DecodeOptions { ApplyOrientation = true }, ct);
                sd = 1;
            }
            using (decoded)
            {
                var swap = info.SwapsDimensions;
                var expectedW = swap ? info.Height : info.Width;
                var expectedH = swap ? info.Width : info.Height;
                var pixels = ConvertToBgra(decoded, out var toneMapped);
                int w = decoded.Width, h = decoded.Height;
                if ((double)w * h > maxPixels)
                {
                    int edge = (int)Math.Sqrt(maxPixels);
                    var (tw, th) = PixelOps.FitWithin(w, h, edge);
                    pixels = PixelOps.ResizeBgra(pixels, w, h, w * 4, tw, th);
                    w = tw; h = th;
                }
                return new DecodedImage
                {
                    Width = w,
                    Height = h,
                    Stride = w * 4,
                    Pixels = pixels,
                    WasDownscaled = sd > 1 || w != expectedW || h != expectedH,
                    ScaleDenominator = sd,
                    ToneMapped = toneMapped,
                    Note = toneMapped ? Text("codec.note.toneMapped") : null,
                };
            }
        }, ct).ConfigureAwait(false);
    }

    private static int ChooseScale(ImageInfo info, long maxPixels, int targetEdge, double budgetOvershoot = 1.0)
    {
        var swap = info.SwapsDimensions;
        int ow = swap ? info.Height : info.Width;
        int oh = swap ? info.Width : info.Height;
        int maxDim = Math.Max(ow, oh);
        int sd = 1;
        if (maxPixels > 0)
        {
            double limit = maxPixels * Math.Max(1.0, budgetOvershoot);
            while (sd < 64)
            {
                double w = (double)ow / sd, h = (double)oh / sd;
                if (w * h <= limit && Math.Max(w, h) <= 16384) break;
                sd *= 2;
            }
        }
        if (targetEdge > 0)
        {
            while (sd < 64 && (double)maxDim / sd > targetEdge * 2.0) sd *= 2;
        }
        return sd;
    }

    /// <summary>Decode an IDecodedImage into 8-bit BGRA premultiplied, with HDR/float fallback.</summary>
    private static byte[] ConvertToBgra(IDecodedImage image, out bool toneMapped)
    {
        toneMapped = false;
        int w = image.Width, h = image.Height;
        long len = (long)w * h * 4;
        if (len > int.MaxValue) throw new InvalidDataException("Image is too large to allocate the output buffer.");
        var pixels = new byte[(int)len];
        bool ok = false;
        try
        {
            ok = image.TryCopyTo(pixels, w * 4, Sdcb.SimdCodecs.Abstractions.PixelFormat.Bgra32Premultiplied);
        }
        catch
        {
            ok = false;
        }
        if (ok) return pixels;

        toneMapped = true;
        try
        {
            var floats = image.ToFloats();
            return PixelOps.FloatsToBgraPremultiplied(floats, w * h);
        }
        catch
        {
            var rgba = image.ToRgba8();
            return PixelOps.RgbaToBgraPremultiplied(rgba, w * h);
        }
    }
}
