using System;
using System.Buffers;
using System.IO;
using System.Text;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdCodecs.Jpeg;

namespace Picasa.AwA.Preview;

internal static class SampleImages
{
    public static void Generate(string folder)
    {
        Directory.CreateDirectory(folder);
        Save(Path.Combine(folder, "01-sunset.jpg"), 1600, 1067, Sunset, ImageFormat.Jpeg, 92);
        Save(Path.Combine(folder, "02-ocean.webp"), 1500, 1000, Ocean, ImageFormat.Webp);
        Save(Path.Combine(folder, "03-forest.png"), 1200, 1500, Forest, ImageFormat.Png);
        Save(Path.Combine(folder, "04-city.tiff"), 1440, 960, City, ImageFormat.Tiff);
        Save(Path.Combine(folder, "05-flower.qoi"), 900, 900, Flower, ImageFormat.Qoi);
        Save(Path.Combine(folder, "06-icon.bmp"), 640, 640, AppIcon, ImageFormat.Bmp);
        Save(Path.Combine(folder, "07-lagoon.jpg"), 1920, 1080, Lagoon, ImageFormat.Jpeg, 90);
        Save(Path.Combine(folder, "08-meadow.png"), 1000, 1250, Meadow, ImageFormat.Png);
        WriteAsciiPgm(Path.Combine(folder, "09-steps.pgm"), 960, 640);
        WriteBroken(Path.Combine(folder, "10-broken.jpg"));
        WriteAnimatedGif(Path.Combine(folder, "11-orbit.gif"));
        WriteMultiPageTiff(Path.Combine(folder, "12-pages.tiff"));
    }

    private static void WriteAnimatedGif(string path)
    {
        const int w = 480, h = 320, frames = 14;
        var buffer = new ArrayBufferWriter<byte>();
        using (var session = ImageCodecs.CreateEncoder(ImageFormat.Gif, buffer))
        {
            for (int f = 0; f < frames; f++)
            {
                var px = new byte[w * h * 4];
                float angle = f / (float)frames * MathF.PI * 2f;
                float cx = w * (0.5f + 0.26f * MathF.Cos(angle));
                float cy = h * (0.5f + 0.24f * MathF.Sin(angle));
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w, v = y / (float)h;
                        float r = 18 + 42 * v, g = 24 + 30 * u, b = 58 + 46 * (1 - v);
                        float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        if (d < 46f)
                        {
                            float k = 1f - d / 46f;
                            r = 255 - 60 * k; g = 170 + 55 * k; b = 72 + 80 * k;
                        }
                        float d2 = MathF.Sqrt((x - (w - cx)) * (x - (w - cx)) + (y - (h - cy)) * (y - (h - cy)));
                        if (d2 < 26f) { r = 105; g = 196; b = 255; }
                        int i = (y * w + x) * 4;
                        px[i] = (byte)Math.Clamp(b, 0, 255); px[i + 1] = (byte)Math.Clamp(g, 0, 255); px[i + 2] = (byte)Math.Clamp(r, 0, 255); px[i + 3] = 255;
                    }
                }
                var frame = session.AddFrame(w, h, PixelFormat.Bgra32, duration: TimeSpan.FromMilliseconds(110));
                frame.WriteRows(px, h, w * 4);
            }
            session.Commit();
        }
        File.WriteAllBytes(path, buffer.WrittenSpan.ToArray());
    }

    private static void WriteMultiPageTiff(string path)
    {
        const int w = 900, h = 600;
        (byte R, byte G, byte B)[] palettes = [(56, 110, 220), (220, 96, 84), (70, 170, 122)];
        string[] labels = ["01", "02", "03"];
        _ = labels;
        var buffer = new ArrayBufferWriter<byte>();
        using (var session = ImageCodecs.CreateEncoder(ImageFormat.Tiff, buffer))
        {
            for (int page = 0; page < 3; page++)
            {
                var (pr, pg, pb) = palettes[page];
                var px = new byte[w * h * 4];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w, v = y / (float)h;
                        float k = 0.45f + 0.45f * MathF.Sin((u + v) * 6f + page * 2.1f);
                        float stripe = ((x / 90 + y / 90 + page) % 2 == 0) ? 24f : 0f;
                        int i = (y * w + x) * 4;
                        px[i] = (byte)Math.Clamp(pb * (0.55f + 0.45f * (1 - k)) + stripe, 0, 255);
                        px[i + 1] = (byte)Math.Clamp(pg * (0.55f + 0.45f * k) + stripe, 0, 255);
                        px[i + 2] = (byte)Math.Clamp(pr * (0.55f + 0.45f * (1 - v)) + stripe, 0, 255);
                        px[i + 3] = 255;
                    }
                }
                var frame = session.AddFrame(w, h, PixelFormat.Bgra32);
                frame.WriteRows(px, h, w * 4);
            }
            session.Commit();
        }
        File.WriteAllBytes(path, buffer.WrittenSpan.ToArray());
    }

    public static void GenerateBig(string folder)
    {
        Directory.CreateDirectory(folder);
        Save(Path.Combine(folder, "big-24mp.jpg"), 6000, 4000, Lagoon, ImageFormat.Jpeg, 88);
    }

    private static void Save(string path, int w, int h, Func<int, int, int, int, (byte R, byte G, byte B)> pixel, ImageFormat format, int jpegQuality = 0)
    {
        var pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                var (r, g, b) = pixel(x, y, w, h);
                int i = row + x * 4;
                pixels[i] = b; pixels[i + 1] = g; pixels[i + 2] = r; pixels[i + 3] = 255;
            }
        }
        using var fs = File.Create(path);
        EncodeOptions? opts = format == ImageFormat.Jpeg && jpegQuality > 0 ? new JpegEncodeOptions { Quality = jpegQuality } : null;
        ImageCodecs.Encode(pixels, w, h, PixelFormat.Bgra32, format, fs, stride: w * 4, options: opts);
    }

    private static (byte, byte, byte) Sunset(int x, int y, int w, int h)
    {
        float u = x / (float)(w - 1), v = y / (float)(h - 1);
        const float horizon = 0.63f;
        if (v < horizon)
        {
            float t = v / horizon;
            (float r, float g, float b) = t < 0.55f ? Lerp((20, 24, 66), (168, 70, 118), t / 0.55f) : Lerp((168, 70, 118), (255, 170, 94), (t - 0.55f) / 0.45f);
            float dx = (u - 0.67f) * (w / (float)h), dy = v - 0.48f;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < 0.075f) { float k = 1f - d / 0.075f; r += 120 * k; g += 120 * k; b += 70 * k; }
            else if (d < 0.24f) { float k = (1f - (d - 0.075f) / 0.165f) * 0.36f; r += 90 * k; g += 46 * k; b += 12 * k; }
            float m1 = 0.59f + 0.045f * MathF.Sin(u * 9f) + 0.02f * MathF.Sin(u * 23f + 1.2f);
            float m2 = 0.605f + 0.03f * MathF.Sin(u * 13f + 2f);
            if (v > m2) { r = 86 + 22 * ((v - m2) / 0.06f); g = 52; b = 86; }
            if (v > m1) { r = 42 + 14 * (v - m1) / 0.06f; g = 34; b = 62; }
            return Clamp(r, g, b);
        }
        else
        {
            float t = (v - horizon) / (1f - horizon);
            (float r, float g, float b) = Lerp((48, 34, 66), (15, 16, 34), t);
            float dx = MathF.Abs(u - 0.67f);
            float shimmer = MathF.Max(0f, 1f - dx * 3.4f) * MathF.Max(0f, 1f - t * 1.5f);
            float wave = 0.52f + 0.48f * MathF.Sin(v * 210f + MathF.Sin(u * 46f) * 1.6f);
            r += shimmer * wave * 190f; g += shimmer * wave * 92f; b += shimmer * wave * 42f;
            return Clamp(r, g, b);
        }
    }

    private static (byte, byte, byte) Ocean(int x, int y, int w, int h)
    {
        float u = x / (float)(w - 1), v = y / (float)(h - 1);
        const float horizon = 0.42f;
        if (v < horizon)
        {
            float t = v / horizon;
            (float r, float g, float b) = Lerp((22, 82, 128), (150, 222, 232), MathF.Pow(t, 1.15f));
            float cloud = MathF.Sin(u * 11f + t * 5f) * MathF.Sin(u * 27f) + MathF.Sin(t * 19f + u * 4f);
            if (cloud > 0.9f && v < 0.32f) { r += 45; g += 30; b += 20; }
            float dx = (u - 0.28f) * (w / (float)h), dy = v - 0.2f;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < 0.065f) { r = 255; g = 246; b = 214; }
            float island = 0.405f - 0.05f * MathF.Exp(-MathF.Pow((u - 0.78f) * 7f, 2f)) - 0.025f * MathF.Exp(-MathF.Pow((u - 0.64f) * 11f, 2f));
            if (v > island) { r = 26; g = 56; b = 62; }
            return Clamp(r, g, b);
        }
        else
        {
            float t = (v - horizon) / (1f - horizon);
            (float r, float g, float b) = Lerp((38, 152, 174), (8, 48, 82), MathF.Pow(t, 0.85f));
            float wave = MathF.Sin(v * 190f + MathF.Sin(u * 21f) * 2.2f);
            float foam = MathF.Max(0f, wave - 0.72f) * 4f * (1f - t * 0.5f);
            r += foam * 170f; g += foam * 190f; b += foam * 195f;
            float glint = MathF.Max(0f, 1f - MathF.Abs(u - 0.28f) * 5f) * MathF.Max(0f, wave) * (1f - t) * 0.8f;
            r += glint * 180; g += glint * 180; b += glint * 160;
            return Clamp(r, g, b);
        }
    }

    private static (byte, byte, byte) Forest(int x, int y, int w, int h)
    {
        float u = x / (float)(w - 1), v = y / (float)(h - 1);
        (float r, float g, float b) = Lerp((214, 230, 208), (86, 132, 118), v);
        // Soft sun rays.
        float ray = MathF.Max(0f, MathF.Sin(u * 9f + v * 2.5f) * 0.5f + 0.5f) * (1f - v) * 26f;
        r += ray; g += ray; b += ray * 0.7f;
        // Three pine layers.
        for (int layer = 0; layer < 3; layer++)
        {
            float baseY = 0.42f + layer * 0.19f;
            float shade = layer == 0 ? 0.46f : layer == 1 ? 0.3f : 0.17f;
            float freq = 7.5f + layer * 2.2f;
            for (int tree = 0; tree < 36; tree++)
            {
                float cx = (tree * 0.6180339f + layer * 0.37f) % 1f;
                float height = 0.2f + ((tree * 7 + layer * 3) % 5) * 0.022f;
                float half = 0.022f + ((tree * 5 + layer) % 4) * 0.005f;
                float localV = v - baseY;
                float treeTop = -height;
                if (localV > treeTop && localV < 0.12f)
                {
                    float maxHalf = half * (1f - MathF.Abs(localV + height * 0.42f) / (height * 0.9f));
                    float dx = MathF.Abs(u - cx);
                    if (localV < -height * 0.82f) maxHalf *= 0.45f;
                    if (dx < maxHalf)
                    {
                        float edge = dx / MathF.Max(0.001f, maxHalf);
                        float m = shade + (1f - edge) * 0.08f + MathF.Sin(v * 70f + tree) * 0.015f;
                        r = Lerp(r, 24, m * 1.01f); g = Lerp(g, 74, m * 0.96f); b = Lerp(b, 58, m);
                    }
                }
            }
            _ = freq;
        }
        // Path in the centre.
        float path = 0.5f + 0.14f * MathF.Sin(v * 2.4f + 0.4f);
        float pw = 0.012f + v * 0.16f;
        if (v > 0.56f && MathF.Abs(u - path) < pw)
        {
            float k = 1f - MathF.Abs(u - path) / pw;
            r = Lerp(r, 232, 0.5f * k + 0.2f); g = Lerp(g, 214, 0.5f * k + 0.2f); b = Lerp(b, 178, 0.5f * k + 0.2f);
        }
        return Clamp(r, g, b);
    }

    private static (byte, byte, byte) City(int x, int y, int w, int h)
    {
        float u = x / (float)(w - 1), v = y / (float)(h - 1);
        (float r, float g, float b) = Lerp((18, 26, 58), (124, 86, 132), MathF.Pow(v, 1.3f));
        // Stars.
        int hash = (x * 73856093) ^ (y * 19349663);
        if (v < 0.35f && (hash & 0x7FF) == 5) { r = 220; g = 228; b = 255; }
        int[] heights = { 62, 92, 74, 118, 86, 140, 98, 160, 112, 132, 84, 148, 100, 76, 124, 90 };
        int cols = heights.Length;
        for (int i = 0; i < cols; i++)
        {
            float cx0 = i / (float)cols, cx1 = (i + 1) / (float)cols;
            float gap = 0.006f;
            if (u < cx0 + gap || u > cx1 - gap * 0.3f) continue;
            float top = 0.86f - heights[i] / 250f;
            if (v < top) continue;
            float shade = 0.05f + (i % 3) * 0.02f;
            r = 20 + shade * 220; g = 25 + shade * 210; b = 42 + shade * 250;
            float lx = (u - cx0) * cols * 4f, ly = (v - top) * 32f;
            bool window = (lx - MathF.Floor(lx)) is > 0.28f and < 0.68f && (ly - MathF.Floor(ly)) is > 0.25f and < 0.72f;
            if (window && ((i * 13 + (int)MathF.Floor(lx) * 7 + (int)MathF.Floor(ly) * 3) % 5) != 0)
            {
                r = 248; g = 202; b = 118;
                if ((i + (int)ly) % 4 == 0) { r = 158; g = 206; b = 248; }
            }
        }
        // Ground glow.
        if (v > 0.86f)
        {
            float t = (v - 0.86f) / 0.14f;
            (r, g, b) = Lerp((30, 34, 52), (10, 12, 22), t);
            float glow = MathF.Exp(-MathF.Pow((u - 0.48f) * 5f, 2f)) * (1f - t) * 50f;
            r += glow; g += glow * 0.72f; b += glow * 0.3f;
        }
        return Clamp(r, g, b);
    }

    private static (byte, byte, byte) Flower(int x, int y, int w, int h)
    {
        float u = (x / (float)(w - 1) - 0.5f) * 2f, v = (y / (float)(h - 1) - 0.5f) * 2f;
        float rho = MathF.Sqrt(u * u + v * v);
        float ang = MathF.Atan2(v, u);
        float petals = 0.58f + 0.17f * MathF.Cos(ang * 6f) + 0.06f * MathF.Sin(ang * 12f + rho * 8f);
        if (rho < petals)
        {
            float t = rho / petals;
            float vein = 0.5f + 0.5f * MathF.Cos(ang * 30f + t * 4f);
            (float r, float g, float b) = Lerp((255, 222, 244), (225, 62, 138), MathF.Pow(t, 0.8f));
            r += vein * 18f - 9f; g += vein * 8f; b += vein * 14f;
            if (rho < 0.16f + 0.025f * MathF.Cos(ang * 12f))
            {
                float k = rho / 0.19f;
                r = Lerp(255, 248, k); g = Lerp(224, 184, k); b = Lerp(112, 48, k);
            }
            return Clamp(r, g, b);
        }
        float bg = 1f - MathF.Min(1f, rho * 0.55f);
        (float rr, float gg, float bb) = Lerp((24, 14, 44), (54, 28, 86), bg);
        if (((x * 2654435761u) ^ (y * 40503u)) % 997 == 0) { rr = 210; gg = 190; bb = 255; }
        return Clamp(rr, gg, bb);
    }

    private static (byte, byte, byte) AppIcon(int x, int y, int w, int h)
    {
        float u = (x / (float)(w - 1) - 0.5f) * 2f, v = (y / (float)(h - 1) - 0.5f) * 2f;
        var (r, g, b) = Lerp((62, 108, 236), (132, 82, 240), (u + v + 2f) / 4f);
        float rho = MathF.Sqrt(u * u + v * v);
        if (rho < 0.48f)
        {
            float k = Math.Clamp((rho - 0.22f) / 0.26f, 0f, 1f);
            r = 244 + 10 * (1 - k); g = 247 - 30 * k; b = 255 - 20 * k;
        }
        if (rho < 0.2f) { r = 79; g = 125; b = 245; }
        if (MathF.Abs(u * 0.7f + v * 0.7f) < 0.025f && rho is > 0.1f and < 0.44f) { r = 255; g = 255; b = 255; }
        return Clamp(r, g, b);
    }

    private static (byte, byte, byte) Lagoon(int x, int y, int w, int h)
    {
        float u = x / (float)(w - 1), v = y / (float)(h - 1);
        const float horizon = 0.48f;
        if (v < horizon)
        {
            float t = v / horizon;
            var (r, g, b) = Lerp((26, 58, 124), (118, 190, 236), t);
            float cloud = MathF.Sin(u * 8f + t * 4f) * MathF.Cos(u * 17f - t * 9f) + 0.4f * MathF.Sin(u * 31f + t * 7f);
            if (cloud > 0.52f) { float k = MathF.Min(1f, (cloud - 0.52f) * 3.5f); r = Lerp(r, 250, k * 0.85f); g = Lerp(g, 248, k * 0.85f); b = Lerp(b, 252, k * 0.8f); }
            float d = MathF.Sqrt(MathF.Pow((u - 0.72f) * 1.6f, 2f) + MathF.Pow(v - 0.2f, 2f));
            if (d < 0.055f) { r = 255; g = 248; b = 224; }
            return Clamp(r, g, b);
        }
        float wt = (v - horizon) / (1f - horizon);
        (float rr, float gg, float bb) = Lerp((34, 166, 176), (8, 76, 118), MathF.Pow(wt, 0.9f));
        float island = 0.465f - 0.045f * MathF.Exp(-MathF.Pow((u - 0.2f) * 8f, 2f)) - 0.035f * MathF.Exp(-MathF.Pow((u - 0.36f) * 13f, 2f));
        if (v < island) { rr = 34; gg = 94; bb = 74; }
        else
        {
            float wave = MathF.Sin(v * 230f + MathF.Sin(u * 28f) * 2.4f);
            float foam = MathF.Max(0f, wave - 0.7f) * 3.2f * (1f - wt * 0.6f);
            rr += foam * 150; gg += foam * 170; bb += foam * 180;
            float refl = MathF.Max(0f, 1f - MathF.Abs(u - 0.72f) * 4.5f) * MathF.Max(0f, wave) * (1f - wt) * 0.7f;
            rr += refl * 190; gg += refl * 180; bb += refl * 140;
        }
        return Clamp(rr, gg, bb);
    }

    private static (byte, byte, byte) Meadow(int x, int y, int w, int h)
    {
        float u = x / (float)(w - 1), v = y / (float)(h - 1);
        var (r, g, b) = Lerp((108, 182, 234), (226, 242, 250), MathF.Pow(v, 0.6f) * 0.7f);
        float hill1 = 0.42f + 0.05f * MathF.Sin(u * 5.2f) + 0.02f * MathF.Sin(u * 13f + 0.8f);
        float hill2 = 0.54f + 0.04f * MathF.Sin(u * 8.4f + 2.1f);
        float hill3 = 0.68f + 0.025f * MathF.Sin(u * 11f + 0.3f);
        if (v > hill1) { (r, g, b) = Lerp((86, 134, 92), (116, 162, 102), (v - hill1) * 2.2f); }
        if (v > hill2) { (r, g, b) = Lerp((64, 130, 84), (88, 158, 92), (v - hill2) * 2.4f); }
        if (v > hill3) { (r, g, b) = Lerp((52, 118, 72), (36, 88, 56), (v - hill3) * 3f); }
        // Flowers as small dots on the meadow.
        int hash = (x * 374761393 + y * 668265263) & 0x7FFFFFFF;
        if (hash % 211 == 0 && v > hill2) { r = 255; g = 228; b = 122; }
        else if (hash % 257 == 0 && v > hill3) { r = 255; g = 176; b = 198; }
        // Lone tree on the second hill.
        float tx = 0.72f + (v - 0.42f) * 0.06f;
        if (v > 0.4f && v < 0.66f && MathF.Abs(u - tx) < 0.008f) { r = 68; g = 46; b = 36; }
        float crown = MathF.Sqrt(MathF.Pow((u - 0.72f) * 1.2f, 2f) + MathF.Pow(v - 0.43f, 2f));
        if (crown < 0.085f) { float k = crown / 0.085f; r = 42 + 34 * k; g = 94 + 56 * k; b = 58 + 28 * k; }
        return Clamp(r, g, b);
    }

    private static void WriteAsciiPgm(string path, int w, int h)
    {
        var sb = new StringBuilder();
        sb.Append("P2\n").Append(w).Append(' ').Append(h).Append("\n255\n");
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double wave = 128 + 70 * Math.Sin(x * 0.018 + y * 0.006) * Math.Cos(y * 0.014 - x * 0.004);
                double v = Math.Clamp(wave + (x / 32 + y / 32) % 2 * 16, 0, 255);
                sb.Append((int)v).Append(' ');
            }
            sb.Append('\n');
        }
        File.WriteAllText(path, sb.ToString(), Encoding.ASCII);
    }

    private static void WriteBroken(string path) => File.WriteAllBytes(path, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00]);

    private static (float R, float G, float B) Lerp((float R, float G, float B) a, (float R, float G, float B) b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    private static (byte, byte, byte) Clamp(float r, float g, float b) =>
        ((byte)Math.Clamp(r + 0.5f, 0, 255), (byte)Math.Clamp(g + 0.5f, 0, 255), (byte)Math.Clamp(b + 0.5f, 0, 255));
}
