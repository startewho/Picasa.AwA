using System;
using System.Collections.Generic;
using ZXing;
using ZXing.Common;
using ZXing.Multi.QrCode;
using ZXing.QrCode;

namespace Picasa.AwA.Imaging;

/// <summary>
/// Managed QR code extraction backed by ZXing.Net. Operates on decoded BGRA pixels so no platform-specific
/// imaging bindings are needed (desktop, Android, and browser WASM all share the same implementation).
/// </summary>
public static class QrCodeScanner
{
    /// <summary>
    /// Scans BGRA8888 (premultiplied) pixels for QR codes. Transparent pixels are composited over white so
    /// QR codes saved on transparent backgrounds remain readable. Returns unique payloads in detection order.
    /// </summary>
    public static IReadOnlyList<string> ScanBgra(byte[] bgra, int width, int height, int stride)
    {
        if (bgra is null) throw new ArgumentNullException(nameof(bgra));
        if (width <= 0 || height <= 0) return Array.Empty<string>();
        if (stride < width * 4 || (long)height * stride > bgra.Length) return Array.Empty<string>();

        var gray = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            int row = y * stride;
            int outRow = y * width;
            for (int x = 0; x < width; x++)
            {
                int i = row + x * 4;
                int alpha = bgra[i + 3];
                int white = 255 - alpha;
                // Decoded pixels are premultiplied BGRA; add the white backdrop contribution for transparency.
                int b = Math.Min(255, bgra[i] + white);
                int g = Math.Min(255, bgra[i + 1] + white);
                int r = Math.Min(255, bgra[i + 2] + white);
                gray[outRow + x] = (byte)((r * 77 + g * 150 + b * 29) >> 8);
            }
        }
        return ScanLuminance(gray, width, height);
    }

    /// <summary>Scans an 8-bit grayscale image for QR codes (normal or inverted, single or multiple).</summary>
    public static IReadOnlyList<string> ScanLuminance(byte[] gray, int width, int height)
    {
        if (gray is null) throw new ArgumentNullException(nameof(gray));
        if (width <= 0 || height <= 0 || (long)width * height > gray.Length) return Array.Empty<string>();

        var source = new RGBLuminanceSource(gray, width, height, RGBLuminanceSource.BitmapFormat.Gray8);
        var bitmap = new BinaryBitmap(new HybridBinarizer(source));
        var hints = new Dictionary<DecodeHintType, object>
        {
            [DecodeHintType.TRY_HARDER] = true,
            [DecodeHintType.POSSIBLE_FORMATS] = new List<BarcodeFormat> { BarcodeFormat.QR_CODE },
            [DecodeHintType.CHARACTER_SET] = "UTF-8",
        };

        var values = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Collect(Result[]? found)
        {
            if (found is null) return;
            foreach (var result in found)
            {
                string? text = result?.Text;
                if (text is null || !seen.Add(text)) continue;
                values.Add(text);
            }
        }
        void CollectSingle(BinaryBitmap target)
        {
            try
            {
                var single = new QRCodeReader().decode(target, hints);
                if (single is not null) Collect([single]);
            }
            catch { }
        }

        try
        {
            Collect(new QRCodeMultiReader().decodeMultiple(bitmap, hints));
        }
        catch { }

        var matrix = bitmap.BlackMatrix;
        if (matrix is not null)
        {
            // QRCodeMultiReader ignores ALSO_INVERTED: flip the binarized matrix and scan again so
            // light-on-dark QR codes (and mixed sheets) are found too. Deduplication removes overlaps.
            matrix.flip();
            try
            {
                Collect(new QRCodeMultiReader().decodeMultiple(bitmap, hints));
            }
            catch { }

            if (values.Count == 0)
            {
                CollectSingle(bitmap);
                if (values.Count == 0)
                {
                    matrix.flip();
                    CollectSingle(bitmap);
                }
            }
        }

        return values;
    }
}
