using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Picasa.AwA.App;
using Picasa.AwA.Core;
using Picasa.AwA.Imaging;
using Xunit;

namespace Picasa.AwA.Tests;

public sealed class ImagingTests
{
    [Fact]
    public async Task Builtin_formats_are_inspected_and_decoded()
    {
        CodecBootstrapper.RegisterBuiltins(enableHeif: true);
        var codec = new ImageCodecService();
        var results = new Dictionary<string, MediaScanResult>();
        foreach (var path in Directory.EnumerateFiles(TestFiles.SampleDirectory))
        {
            var item = MediaItem.FromPath(path);
            results[item.Name] = await codec.InspectAsync(item, readMetadata: true);
        }

        foreach (var name in new[] { "a-gradient.png", "b-photo.jpg", "c-web.webp", "d-orbit.gif", "e-pages.tiff", "f-scan.pgm" })
        {
            Assert.True(results[name].IsOk, name + ": " + results[name].Error);
            Assert.NotNull(results[name].Header);
        }
        Assert.False(results["z-broken.jpg"].IsOk);
        Assert.NotNull(results["z-broken.jpg"].Error);
        Assert.Equal("png", results["a-gradient.png"].Header!.FormatId);
        Assert.Equal("jpeg", results["b-photo.jpg"].Header!.FormatId);
        Assert.Equal("gif", results["d-orbit.gif"].Header!.FormatId);
        Assert.Equal(FrameKind.Animation, results["d-orbit.gif"].Header!.FrameKind);
        Assert.Equal(4, results["d-orbit.gif"].Header!.FrameCount);
        Assert.Equal(FrameKind.Pages, results["e-pages.tiff"].Header!.FrameKind);
        Assert.Equal(2, results["e-pages.tiff"].Header!.FrameCount);
        Assert.Equal(320, results["a-gradient.png"].Header!.Width);
        Assert.Equal(200, results["a-gradient.png"].Header!.Height);
    }

    [Fact]
    public async Task Decode_first_frame_returns_header_and_bitmap_in_one_open()
    {
        var codec = new ImageCodecService();
        var still = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg"));
        var stillResult = await codec.DecodeFirstFrameWithInfoAsync(still, 8_000_000, readMetadata: false);
        try
        {
            Assert.Equal("jpeg", stillResult.Header.FormatId);
            Assert.Equal(640, stillResult.Header.Width);
            Assert.Equal(480, stillResult.Header.Height);
            Assert.Equal(FrameKind.Still, stillResult.Header.FrameKind);
            Assert.Equal(640, stillResult.Decode.Bitmap.Width);
            Assert.True(stillResult.Decode.Levels.Count > 0);
        }
        finally { stillResult.Decode.DisposeAll(); }

        var noLevels = await codec.DecodeFirstFrameWithInfoAsync(still, 8_000_000, readMetadata: false, buildDisplayLevels: false);
        try
        {
            Assert.Empty(noLevels.Decode.Levels);
            var snapshot = ImageCodecService.CloneBitmapForDisplayLevels(noLevels.Decode.Bitmap);
            try
            {
                var levels = ImageCodecService.BuildDisplayLevels(snapshot);
                Assert.NotEmpty(levels);
                foreach (var level in levels) level.Dispose();
            }
            finally { snapshot.Dispose(); }
        }
        finally { noLevels.Decode.DisposeAll(); }

        var animated = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "d-orbit.gif"));
        var animResult = await codec.DecodeFirstFrameWithInfoAsync(animated, 4_000_000, readMetadata: false);
        try
        {
            Assert.Equal(FrameKind.Animation, animResult.Header.FrameKind);
            Assert.Equal(4, animResult.Header.FrameCount);
            Assert.Empty(animResult.Decode.Levels);
            Assert.True(animResult.Decode.Bitmap.Width > 0);
        }
        finally { animResult.Decode.DisposeAll(); }
    }

    [Fact]
    public async Task Decode_frame_returns_bgra_premultiplied_pixels()
    {
        var codec = new ImageCodecService();
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"));
        var decoded = await codec.DecodeFrameAsync(item, 0, 48_000_000);
        Assert.Equal(320, decoded.Width);
        Assert.Equal(200, decoded.Height);
        Assert.Equal(320 * 4, decoded.Stride);
        Assert.Equal(320 * 200 * 4, decoded.Pixels.Length);
        Assert.False(decoded.WasDownscaled);
        // Top-left pixel: R≈0, G≈0, B=180 → BGRA premultiplied.
        Assert.InRange(decoded.Pixels[0], (byte)172, (byte)188);
        Assert.InRange(decoded.Pixels[2], (byte)0, (byte)12);
        Assert.Equal(255, decoded.Pixels[3]);
    }

    [Fact]
    public async Task Decode_frame_honors_pixel_budget()
    {
        var codec = new ImageCodecService();
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg"));
        var decoded = await codec.DecodeFrameAsync(item, 0, 100_000);
        Assert.True(decoded.WasDownscaled);
        Assert.True(decoded.Width * decoded.Height <= 100_000);
        Assert.True(decoded.Width > 0 && decoded.Height > 0);
    }

    [Fact]
    public async Task Multi_page_document_decodes_different_pages()
    {
        var codec = new ImageCodecService();
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "e-pages.tiff"));
        var p0 = await codec.DecodeFrameAsync(item, 0, 48_000_000);
        var p1 = await codec.DecodeFrameAsync(item, 1, 48_000_000);
        Assert.Equal(p0.Width, p1.Width);
        Assert.False(p0.Pixels.AsSpan().SequenceEqual(p1.Pixels));
    }

    [Fact]
    public async Task Direct_bitmap_decode_uses_exact_area_resample_instead_of_coarse_power_of_two_drop()
    {
        var codec = new ImageCodecService();
        var dir = TestFiles.CreateLargeImageDirectory(3000, 2000);
        var item = MediaItem.FromPath(Path.Combine(dir, "large-photo.jpg"));
        var mid = await codec.DecodeFrameToBitmapAsync(item, 0, 1_100_000);
        try
        {
            Assert.True(mid.WasDownscaled);
            Assert.True(mid.Width >= 1200, $"expected near-budget resample, got {mid.Width}×{mid.Height}");
            Assert.True((long)mid.Width * mid.Height <= 1_100_000);
            Assert.Equal(mid.Width, mid.Bitmap.Width);
            Assert.Equal(mid.Height, mid.Bitmap.Height);
        }
        finally { mid.DisposeAll(); }
    }

    [Fact]
    public async Task Display_pyramid_is_dense_and_stage_never_selects_an_upscaled_half_level()
    {
        var codec = new ImageCodecService();
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg"));
        var result = await codec.DecodeFirstFrameWithInfoAsync(item, 8_000_000, readMetadata: false, buildDisplayLevels: false);
        var levels = ImageCodecService.BuildDisplayLevels(result.Decode.Bitmap);
        try
        {
            Assert.NotEmpty(levels);
            int previous = result.Decode.Bitmap.Width;
            foreach (var level in levels)
            {
                Assert.True(previous / (double)level.Width <= 1.43, $"pyramid gap too steep: {previous} -> {level.Width}");
                previous = level.Width;
            }
            int first = levels[0].Width;
            var picked = StageController.SelectDisplayBitmap(result.Decode.Bitmap, levels, 400, 1.0);
            Assert.Same(first >= 400 ? levels[0] : result.Decode.Bitmap, picked);
            var pickedSmall = StageController.SelectDisplayBitmap(result.Decode.Bitmap, levels, 300, 1.0);
            Assert.True(pickedSmall.Width >= 300);
            Assert.True(pickedSmall.Width <= 430, $"unexpected upscaled level: {pickedSmall.Width}");
            Assert.Same(result.Decode.Bitmap, StageController.SelectDisplayBitmap(result.Decode.Bitmap, levels, 1000, 1.0));
        }
        finally
        {
            foreach (var level in levels) level.Dispose();
            result.Decode.DisposeAll();
        }
    }

    [Fact]
    public async Task Display_pyramid_build_observes_cancellation()
    {
        var codec = new ImageCodecService();
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"));
        var result = await codec.DecodeFirstFrameWithInfoAsync(item, 8_000_000, readMetadata: false, buildDisplayLevels: false);
        try
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            Assert.ThrowsAny<OperationCanceledException>(() => ImageCodecService.BuildDisplayLevels(result.Decode.Bitmap, cts.Token));
        }
        finally { result.Decode.DisposeAll(); }
    }

    [Fact]
    public async Task Thumbnail_cache_respects_byte_budget_and_pins()
    {
        var codec = new ImageCodecService();
        var service = new ThumbnailService(codec, null, maxEntries: 100, maxBytes: 1_048_576);
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"));
        try
        {
            var pinned = await service.AcquireAsync(item, 200);
            Assert.NotNull(pinned);
            for (int edge = 201; edge <= 230; edge++)
            {
                var bitmap = await service.LoadAsync(item, edge);
                Assert.NotNull(bitmap);
                Assert.True(service.CachedBytes <= 1_048_576, $"memory cache exceeded byte budget: {service.CachedBytes}");
            }
            Assert.True(service.CachedBytes <= 1_048_576);
            service.Release(pinned);
            Assert.True(service.CachedBytes <= 1_048_576);
        }
        finally
        {
            service.Dispose();
        }
    }

    [Fact]
    public async Task Thumbnail_decodes_pause_while_foreground_image_is_loading()
    {
        var codec = new ImageCodecService();
        var service = new ThumbnailService(codec, null);
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"));
        service.SetForegroundBusy(true);
        var pending = service.LoadAsync(item, 96);
        await Task.Delay(80);
        Assert.False(pending.IsCompleted, "thumbnail decode should wait while foreground is busy");
        service.SetForegroundBusy(false);
        var bitmap = await pending.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            Assert.NotNull(bitmap);
            Assert.True(bitmap!.Width <= 96 && bitmap.Height <= 96);
        }
        finally { bitmap?.Dispose(); service.Dispose(); }
    }

    [Fact]
    public async Task Thumbnails_load_for_every_valid_format_and_cache_in_memory_and_on_disk()
    {
        var cacheDir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "thumbs-" + Guid.NewGuid().ToString("N"));
        var codec = new ImageCodecService();
        var service = new ThumbnailService(codec, cacheDir);
        var items = Directory.EnumerateFiles(TestFiles.SampleDirectory)
            .Select(p => MediaItem.FromPath(p))
            .Where(i => i.Name != "z-broken.jpg")
            .ToArray();

        var thumbs = await Task.WhenAll(items.Select(i => service.LoadAsync(i, 256)));
        for (int i = 0; i < items.Length; i++)
        {
            Assert.NotNull(thumbs[i]);
            Assert.True(thumbs[i]!.Width <= 256 && thumbs[i]!.Height <= 256, items[i].Name);
            Assert.True(thumbs[i]!.Width > 0 && thumbs[i]!.Height > 0, items[i].Name);
        }
        // Memory cache hit returns the same bitmap.
        var again = await service.LoadAsync(items[0], 256);
        Assert.Same(thumbs[0], again);

        // A fresh service in the same process reads through its disk cache path (no memory cache).
        var service2 = new ThumbnailService(codec, cacheDir);
        var disk = await service2.LoadAsync(items[1], 256);
        Assert.NotNull(disk);
        Assert.Equal(thumbs[1]!.Width, disk!.Width);
        Assert.Equal(thumbs[1]!.Height, disk.Height);

        // Broken file yields null instead of throwing through the public API.
        var broken = await service.LoadAsync(MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "z-broken.jpg")), 256);
        Assert.Null(broken);
    }

    [Fact]
    public async Task Lazy_thumbnail_cache_provider_resolves_on_first_thumbnail_request()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "lazy-thumbs-" + Guid.NewGuid().ToString("N"));
        var codec = new ImageCodecService();
        int providerCalls = 0;
        var service = new ThumbnailService(codec, null);
        service.EnableLazyDiskCache(() =>
        {
            Interlocked.Increment(ref providerCalls);
            return cacheDir;
        });
        Assert.Equal(0, providerCalls);
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"));
        var bmp = await service.LoadAsync(item, 128);
        Assert.NotNull(bmp);
        Assert.Equal(1, providerCalls);
        var again = await service.LoadAsync(item, 128);
        Assert.Same(bmp, again);
        Assert.Equal(1, providerCalls);

        var service2 = new ThumbnailService(codec, null);
        service2.EnableLazyDiskCache(() => cacheDir);
        var disk = await service2.LoadAsync(item, 128);
        Assert.NotNull(disk);
        Assert.Equal(bmp!.Width, disk!.Width);
        Assert.Equal(bmp.Height, disk.Height);
        bmp.Dispose();
        disk.Dispose();
        service.Dispose();
        service2.Dispose();
    }

    [Fact]
    public async Task Animation_player_yields_multiple_composited_frames()
    {
        var codec = new ImageCodecService();
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "d-orbit.gif"));
        var frames = new List<AnimationFrame>();
        using var cts = new CancellationTokenSource();
        try
        {
            await codec.PlayAnimationAsync(item, 4_000_000, frame =>
            {
                lock (frames) frames.Add(frame);
                if (frames.Count >= 2) cts.Cancel();
            }, cts.Token);
        }
        catch (OperationCanceledException) { }
        Assert.True(frames.Count >= 2, "frames=" + frames.Count);
        Assert.Equal(4, frames[0].FrameCount);
        Assert.Equal(0, frames[0].Index);
        Assert.Equal(1, frames[1].Index);
        Assert.True(frames[0].Duration >= TimeSpan.FromMilliseconds(20));
        Assert.Equal(80, frames[0].Image.Width);
        Assert.Equal(60, frames[0].Image.Height);
        bool differs = false;
        for (int y = 0; y < frames[0].Image.Height && !differs; y++)
            differs = !frames[0].Image.GetRow(y).SequenceEqual(frames[1].Image.GetRow(y));
        Assert.True(differs, "animation frames should differ");
        foreach (var f in frames) f.Image.Dispose();
    }

    [Fact]
    public async Task Direct_bitmap_decode_uses_budget_tiers_and_returns_bgra_bitmap()
    {
        var codec = new ImageCodecService();
        var dir = TestFiles.CreateLargeImageDirectory(3000, 2000);
        var item = MediaItem.FromPath(Path.Combine(dir, "large-photo.jpg"));

        // Preview tier: must fit the 1.5 MP budget (3000x2000 → 1500x1000 at 1/2 scale).
        var preview = await codec.DecodeFrameToBitmapAsync(item, 0, 1_500_000);
        try
        {
            Assert.True(preview.WasDownscaled);
            Assert.Equal(3000, preview.SourceWidth);
            Assert.Equal(2000, preview.SourceHeight);
            Assert.True((long)preview.Width * preview.Height <= 1_500_000);
            Assert.Equal(preview.Width, preview.Bitmap.Width);
            Assert.Equal(preview.Height, preview.Bitmap.Height);
            Assert.Equal(AwAUI.Graphics.PixelFormat.Bgra8888, preview.Bitmap.Format);
            Assert.Equal(255, preview.Bitmap.GetRow(10)[15]);
        }
        finally { preview.Bitmap.Dispose(); }

        // Full tier: budget covers all 6 MP, so the bitmap is decoded at native resolution.
        var full = await codec.DecodeFrameToBitmapAsync(item, 0, 12_000_000);
        try
        {
            Assert.False(full.WasDownscaled);
            Assert.Equal(3000, full.Width);
            Assert.Equal(2000, full.Height);
            Assert.Equal(3000 * 4, full.Bitmap.RowBytes);
        }
        finally { full.Bitmap.Dispose(); }
    }

    [Fact]
    public async Task Direct_thumbnail_decode_is_small_and_bounded()
    {
        var codec = new ImageCodecService();
        var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg"));
        var (bmp, embedded) = await codec.DecodeThumbnailToBitmapAsync(item, 192);
        try
        {
            Assert.False(embedded);
            Assert.True(bmp.Width <= 192 && bmp.Height <= 192);
            Assert.Equal(192, Math.Max(bmp.Width, bmp.Height));
        }
        finally { bmp.Dispose(); }
    }

    [Fact]
    public async Task Qr_scanner_extracts_unicode_payload_from_decoded_image()
    {
        const string payload = "https://example.com/图片?q=1&name=测试";
        string dir = TestFiles.CreateQrDirectory(payload);
        try
        {
            var codec = new ImageCodecService();
            var item = MediaItem.FromPath(Path.Combine(dir, "qr-code.png"));
            var decoded = await codec.DecodeFrameAsync(item, 0, 48_000_000);
            var results = QrCodeScanner.ScanBgra(decoded.Pixels, decoded.Width, decoded.Height, decoded.Stride);
            Assert.Contains(payload, results);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void Qr_scanner_detects_multiple_normal_and_inverted_codes()
    {
        const int cell = 300, gap = 40;
        byte[] first = TestFiles.BuildQrBgra("https://example.com/first", cell);
        byte[] second = TestFiles.BuildQrBgra("inverted payload", cell, inverted: true);
        int width = cell * 2 + gap;
        var sheet = new byte[width * cell * 4];
        Array.Fill(sheet, (byte)255);
        for (int y = 0; y < cell; y++)
        {
            Array.Copy(first, y * cell * 4, sheet, y * width * 4, cell * 4);
            Array.Copy(second, y * cell * 4, sheet, (y * width + cell + gap) * 4, cell * 4);
        }
        var results = QrCodeScanner.ScanBgra(sheet, width, cell, width * 4);
        Assert.Contains("https://example.com/first", results);
        Assert.Contains("inverted payload", results);
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public void Qr_scanner_composites_transparent_background_over_white()
    {
        const int size = 300;
        byte[] px = TestFiles.BuildQrBgra("transparent qr", size);
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i] == 255)
            {
                px[i] = 0; px[i + 1] = 0; px[i + 2] = 0; px[i + 3] = 0;
            }
        }
        var results = QrCodeScanner.ScanBgra(px, size, size, size * 4);
        Assert.Contains("transparent qr", results);
    }
}
