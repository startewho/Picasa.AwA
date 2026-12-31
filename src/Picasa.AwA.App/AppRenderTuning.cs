using AwAUI.Graphics;

namespace Picasa.AwA.App;

/// <summary>
/// Bounded renderer-side caches for a photo viewer that mainly displays one large image at a time. AwAUI's
/// defaults target general apps and retain up to 48 MiB GPU textures + 32 MiB layers (or 64 MiB raster mips),
/// which dominated steady-state memory after rapid previewing on machines with limited VRAM/RAM.
/// </summary>
public static class AppRenderTuning
{
    public const long ImageCacheBytes = 24L * 1024 * 1024;
    public const long LayerCacheBytes = 8L * 1024 * 1024;
    public const long RasterImageCacheBytes = 16L * 1024 * 1024;
    public const long GlyphCacheBytes = 4L * 1024 * 1024;

    public static RenderCacheOptions CreateCacheOptions() => new()
    {
        MaxGpuImageCacheBytes = ImageCacheBytes,
        MaxGpuLayerCacheBytes = LayerCacheBytes,
        MaxRasterImageCacheBytes = RasterImageCacheBytes,
        MaxGlyphCacheBytes = GlyphCacheBytes,
    };
}
