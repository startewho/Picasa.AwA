using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Picasa.AwA.Core;

/// <summary>One image file or picked media item. Immutable.</summary>
public sealed record MediaItem
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    /// <summary>Full path (desktop) or content URI (Android SAF).</summary>
    public required string Location { get; init; }
    /// <summary>Real file system path when available; null for SAF content items.</summary>
    public string? FilePath { get; init; }
    public string Extension { get; init; } = "";
    public long SizeBytes { get; init; }
    public DateTime ModifiedUtc { get; init; }
    public string? FolderName { get; init; }
    /// <summary>Optional opener for picked items whose location is not a readable file path.</summary>
    public Func<CancellationToken, Task<Stream>>? OpenReadAsync { get; init; }
    public bool CanDelete { get; init; }

    public static MediaItem FromPath(string fullPath, string? folderName = null)
    {
        var info = new FileInfo(fullPath);
        var ext = Path.GetExtension(fullPath).TrimStart('.').ToLowerInvariant();
        return new MediaItem
        {
            Id = fullPath,
            Name = info.Name,
            Location = fullPath,
            FilePath = fullPath,
            Extension = ext,
            SizeBytes = info.Exists ? info.Length : 0,
            ModifiedUtc = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue,
            FolderName = folderName,
            CanDelete = true,
        };
    }
}

public enum FrameKind
{
    Still,
    Animation,
    Pages,
    IconSizes,
}

public sealed record ImageHeader
{
    public string FormatId { get; init; } = "unknown";
    public string FormatName { get; init; } = "未知格式";
    public int StoredWidth { get; init; }
    public int StoredHeight { get; init; }
    /// <summary>Oriented display width.</summary>
    public int Width { get; init; }
    public int Height { get; init; }
    public int BitDepth { get; init; } = 8;
    public string SampleFormat { get; init; } = "UInt8";
    public int Channels { get; init; } = 4;
    public bool HasAlpha { get; init; }
    public int FrameCount { get; init; } = 1;
    public FrameKind FrameKind { get; init; } = FrameKind.Still;
    public int Orientation { get; init; } = 1;
    public string ColorPrimaries { get; init; } = "sRGB / BT.709";
    public string TransferFunction { get; init; } = "sRGB";
    public bool IsHdr { get; init; }
    public string? IccDescription { get; init; }
    public bool HasIccProfile { get; init; }
    public bool HasEmbeddedThumbnail { get; init; }
    public int? LoopCount { get; init; }
    public double? DpiX { get; init; }
    public double? DpiY { get; init; }
    public string? Note { get; init; }

    public bool IsAnimated => FrameKind == FrameKind.Animation;
    public bool IsMultiFrame => FrameCount > 1;
}

public sealed record ExifInfo
{
    public static ExifInfo Empty { get; } = new();

    public string? Make { get; init; }
    public string? Model { get; init; }
    public string? Lens { get; init; }
    public string? CapturedAt { get; init; }
    public string? ExposureTime { get; init; }
    public string? FNumber { get; init; }
    public int? Iso { get; init; }
    public string? FocalLength { get; init; }
    public int? FocalLength35 { get; init; }
    public string? Software { get; init; }
    public string? Artist { get; init; }
    public string? Copyright { get; init; }
    public bool HasGps { get; init; }
    public string? GpsText { get; init; }
    public string CameraSummary => string.Join(" ", new[] { Make, Model }.WhereNonEmpty()) ?? "";
    public bool IsEmpty => CameraSummary.Length == 0 && CapturedAt is null && ExposureTime is null && FNumber is null && Iso is null && FocalLength is null && !HasGps;
}

internal static class StringListExtensions
{
    public static IEnumerable<string> WhereNonEmpty(this IEnumerable<string?> values)
    {
        foreach (var v in values)
            if (!string.IsNullOrWhiteSpace(v)) yield return v.Trim();
    }
}

/// <summary>Decoded pixels, always 8-bit BGRA with premultiplied alpha, top-down, tightly packed or with stride.</summary>
public sealed class DecodedImage
{
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int Stride { get; init; }
    public required byte[] Pixels { get; init; }
    public bool WasDownscaled { get; init; }
    public int ScaleDenominator { get; init; } = 1;
    public bool ToneMapped { get; init; }
    public string? Note { get; init; }
}

public sealed record ThumbnailData(byte[] Pixels, int Width, int Height, int Stride, bool FromEmbeddedThumbnail);

/// <summary>Result of scanning one item: header or a human-readable failure.</summary>
public sealed record MediaScanResult(MediaItem Item, ImageHeader? Header, ExifInfo Exif, string? Error)
{
    public bool IsOk => Header is not null && Error is null;
}

public enum FolderSort
{
    DateNewest,
    Name,
    SizeLargest,
    Type,
}

public sealed record DateGroup(string Key, string Title, IReadOnlyList<MediaItem> Items);
