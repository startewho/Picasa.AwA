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
        Assert.False(frames[0].Image.Pixels.AsSpan().SequenceEqual(frames[1].Image.Pixels));
    }
}
