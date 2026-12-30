using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using ZXing;
using ZXing.QrCode;

namespace Picasa.AwA.Tests;

internal static class TestFiles
{
    public static string SampleDirectory { get; } = CreateSampleDirectory();

    public static string IsolatedDirectory(string fileName)
    {
        var dir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "one-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.Copy(Path.Combine(SampleDirectory, fileName), Path.Combine(dir, fileName));
        return dir;
    }

    public static string LargeImageDirectory { get; } = CreateLargeImageDirectory(4000, 3000);

    public static string CreateQrDirectory(string payload, string fileName = "qr-code.png")
    {
        string dir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "qr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        WriteQrImage(Path.Combine(dir, fileName), payload);
        return dir;
    }

    public static byte[] BuildQrBgra(string payload, int size = 360, bool inverted = false, int margin = 4)
    {
        var writer = new QRCodeWriter();
        var hints = new Dictionary<EncodeHintType, object?>
        {
            [EncodeHintType.MARGIN] = margin,
            [EncodeHintType.CHARACTER_SET] = "UTF-8",
        };
        var matrix = writer.encode(payload, BarcodeFormat.QR_CODE, size, size, hints);
        var px = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool dark = matrix[x, y];
                bool bright = inverted ? dark : !dark;
                byte value = bright ? (byte)255 : (byte)0;
                int i = (y * size + x) * 4;
                px[i] = value;
                px[i + 1] = value;
                px[i + 2] = value;
                px[i + 3] = 255;
            }
        }
        return px;
    }

    public static void WriteQrImage(string path, string payload, int size = 360, bool inverted = false)
    {
        byte[] px = BuildQrBgra(payload, size, inverted);
        using var fs = File.Create(path);
        ImageCodecs.Encode(px, size, size, PixelFormat.Bgra32, ImageFormat.Png, fs, stride: size * 4);
    }

    public static string CreateLargeImageDirectory(int width = 3000, int height = 2000)
    {
        var dir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "large-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        WriteJpeg(Path.Combine(dir, "large-photo.jpg"), width, height, (x, y, w, h) => ((byte)(40 + 150 * x / w), (byte)(70 + 120 * y / h), (byte)(120 + 80 * (x + y) / (w + h))));
        return dir;
    }

    private static string CreateSampleDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        WritePng(Path.Combine(dir, "a-gradient.png"), 320, 200, (x, y, w, h) => ((byte)(x * 255 / w), (byte)(y * 255 / h), 180));
        WriteJpeg(Path.Combine(dir, "b-photo.jpg"), 640, 480, (x, y, w, h) => ((byte)(80 + 120 * x / w), (byte)(60 + 140 * y / h), 90));
        WriteStaticWebp(Path.Combine(dir, "c-web.webp"), 240, 160);
        WriteAnimatedGif(Path.Combine(dir, "d-orbit.gif"));
        WriteMultiPageTiff(Path.Combine(dir, "e-pages.tiff"));
        File.WriteAllText(Path.Combine(dir, "f-scan.pgm"), "P2\n16 12\n255\n" + string.Join(" ", Repeat(192)), Encoding.ASCII);
        var broken = Path.Combine(dir, "z-broken.jpg");
        File.WriteAllBytes(broken, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46]);
        File.SetLastWriteTimeUtc(broken, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        // Timestamps vary; the default library order is natural file name: a-gradient, b-photo, c-web, d-orbit, e-pages, f-scan, z-broken.
        var baseline = DateTime.UtcNow.AddMinutes(-30);
        string[] ordered = ["f-scan.pgm", "e-pages.tiff", "d-orbit.gif", "c-web.webp", "b-photo.jpg", "a-gradient.png"];
        for (int i = 0; i < ordered.Length; i++)
            File.SetLastWriteTimeUtc(Path.Combine(dir, ordered[i]), baseline.AddMinutes(ordered.Length - i));
        return dir;
    }

    private static string Repeat(int n)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < n; i++) sb.Append((i * 37 % 256).ToString()).Append(' ');
        return sb.ToString();
    }

    private static byte[] Pixels(int w, int h, Func<int, int, int, int, (byte R, byte G, byte B)> fn, byte alpha = 255)
    {
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var (r, g, b) = fn(x, y, w, h);
                int i = (y * w + x) * 4;
                px[i] = b; px[i + 1] = g; px[i + 2] = r; px[i + 3] = alpha;
            }
        return px;
    }

    private static void WritePng(string path, int w, int h, Func<int, int, int, int, (byte, byte, byte)> fn)
    {
        using var fs = File.Create(path);
        ImageCodecs.Encode(Pixels(w, h, fn), w, h, PixelFormat.Bgra32, ImageFormat.Png, fs, stride: w * 4);
    }

    private static void WriteJpeg(string path, int w, int h, Func<int, int, int, int, (byte, byte, byte)> fn)
    {
        using var fs = File.Create(path);
        ImageCodecs.Encode(Pixels(w, h, fn), w, h, PixelFormat.Bgra32, ImageFormat.Jpeg, fs, stride: w * 4);
    }

    private static void WriteStaticWebp(string path, int w, int h)
    {
        using var fs = File.Create(path);
        ImageCodecs.Encode(Pixels(w, h, (x, y, ww, hh) => ((byte)(30 + 180 * x / ww), (byte)(150 + 70 * y / hh), 200)), w, h, PixelFormat.Bgra32, ImageFormat.Webp, fs, stride: w * 4);
    }

    private static void WriteAnimatedGif(string path)
    {
        const int w = 80, h = 60, frames = 4;
        var buffer = new ArrayBufferWriter<byte>();
        using (var session = ImageCodecs.CreateEncoder(ImageFormat.Gif, buffer))
        {
            for (int f = 0; f < frames; f++)
            {
                var px = Pixels(w, h, (x, y, ww, hh) => (f % 2 == 0 ? (byte)240 : (byte)30, (byte)(80 + 40 * f), (byte)(100 + 80 * x / ww)));
                var frame = session.AddFrame(w, h, PixelFormat.Bgra32, duration: TimeSpan.FromMilliseconds(80));
                frame.WriteRows(px, h, w * 4);
            }
            session.Commit();
        }
        File.WriteAllBytes(path, buffer.WrittenSpan.ToArray());
    }

    private static void WriteMultiPageTiff(string path)
    {
        const int w = 96, h = 64;
        var buffer = new ArrayBufferWriter<byte>();
        using (var session = ImageCodecs.CreateEncoder(ImageFormat.Tiff, buffer))
        {
            for (int p = 0; p < 2; p++)
            {
                var px = Pixels(w, h, (x, y, ww, hh) => (p == 0 ? (byte)220 : (byte)40, (byte)(60 + p * 120), (byte)(120 + 80 * x / ww)));
                var frame = session.AddFrame(w, h, PixelFormat.Bgra32);
                frame.WriteRows(px, h, w * 4);
            }
            session.Commit();
        }
        File.WriteAllBytes(path, buffer.WrittenSpan.ToArray());
    }
}
