using System;
using System.Collections.Generic;

namespace Picasa.AwA.Core;

/// <summary>Extension and display metadata for decoder formats. Actual decoding is always sniffed from content.</summary>
public static class FormatCatalog
{
    private static readonly (string Id, string Name, string[] Extensions, string[] MimeTypes)[] s_formats =
    [
        ("jpeg", "JPEG", ["jpg", "jpeg", "jpe", "jfif", "jfi"], ["image/jpeg"]),
        ("png", "PNG / APNG", ["png", "apng"], ["image/png", "image/apng"]),
        ("webp", "WebP", ["webp"], ["image/webp"]),
        ("gif", "GIF", ["gif"], ["image/gif"]),
        ("tiff", "TIFF", ["tif", "tiff", "btf"], ["image/tiff"]),
        ("bmp", "BMP", ["bmp", "dib"], ["image/bmp", "image/x-ms-bmp"]),
        ("ico", "ICO", ["ico"], ["image/x-icon", "image/vnd.microsoft.icon"]),
        ("cur", "CUR", ["cur"], ["image/x-icon"]),
        ("qoi", "QOI", ["qoi"], ["image/qoi"]),
        ("pnm", "Netpbm", ["pbm", "pgm", "ppm", "pnm", "pam", "pfm"], ["image/x-portable-bitmap", "image/x-portable-graymap", "image/x-portable-pixmap", "image/x-portable-anymap"]),
        ("jp2", "JPEG 2000", ["jp2", "j2k", "j2c", "jpc", "jpf"], ["image/jp2", "image/j2k"]),
        ("jbig2", "JBIG2", ["jb2", "jbig2"], ["image/jbig2"]),
        ("heif", "HEIC / HEIF", ["heic", "heif", "hif"], ["image/heic", "image/heif"]),
        ("avif", "AVIF", ["avif", "avis"], ["image/avif"]),
    ];

    private static readonly Dictionary<string, string> s_extToId = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> s_idToName = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> s_extToMime = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> s_allExt = new(StringComparer.OrdinalIgnoreCase);
    private static readonly FormatInfo[] s_formatsInfo;

    /// <summary>Format family with its supported file extensions (used by the association settings page).</summary>
    public sealed record FormatInfo(string Id, string Name, IReadOnlyList<string> Extensions);

    static FormatCatalog()
    {
        var infos = new FormatInfo[s_formats.Length];
        for (int i = 0; i < s_formats.Length; i++)
        {
            var (id, name, exts, mimes) = s_formats[i];
            infos[i] = new FormatInfo(id, name, exts);
            s_idToName[id] = name;
            foreach (var ext in exts)
            {
                s_extToId[ext] = id;
                s_allExt.Add(ext);
            }
            foreach (var mime in mimes) s_extToMime[id] = s_extToMime.TryGetValue(id, out var old) ? old : mime;
        }
        s_formatsInfo = infos;
    }

    public static IReadOnlyList<FormatInfo> Formats => s_formatsInfo;

    public static IReadOnlyCollection<string> AllExtensions => s_allExt;

    public static bool IsKnownExtension(string? extension)
    {
        if (string.IsNullOrEmpty(extension)) return false;
        return s_allExt.Contains(extension.TrimStart('.'));
    }

    public static string IdFromExtension(string? extension)
    {
        if (string.IsNullOrEmpty(extension)) return "unknown";
        return s_extToId.TryGetValue(extension.TrimStart('.'), out var id) ? id : "unknown";
    }

    public static string NameOf(string? formatId)
    {
        if (string.IsNullOrEmpty(formatId)) return "未知格式";
        return s_idToName.TryGetValue(formatId, out var name) ? name : formatId.ToUpperInvariant();
    }

    public static string MimeOf(string? formatId)
    {
        if (string.IsNullOrEmpty(formatId)) return "application/octet-stream";
        return s_extToMime.TryGetValue(formatId, out var mime) ? mime : "application/octet-stream";
    }

    public static string Describe(string formatId) => NameOf(formatId);
}
