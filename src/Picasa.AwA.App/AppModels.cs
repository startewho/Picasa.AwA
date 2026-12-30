using System;
using System.Collections.Generic;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

public enum AppScreen
{
    Library,
    Viewer,
}

public enum LibrarySource
{
    Folder,
    Favorites,
    Recent,
    Picked,
}

public enum DocumentPhase
{
    Idle,
    Loading,
    Ready,
    Error,
}

public enum QrExtractionPhase
{
    Scanning,
    Found,
    NotFound,
    Error,
}

/// <summary>State of the modal QR extraction surface for one image.</summary>
public sealed record QrExtractionState(
    int Token,
    QrExtractionPhase Phase,
    string FileName,
    IReadOnlyList<string> Values,
    string Error);

public sealed record MediaEntry(MediaItem Item, ImageHeader? Header, ExifInfo Exif, string? Error)
{
    public bool IsOk => Header is not null && Error is null;
    public bool IsInspected => Header is not null || Error is not null;
    public static MediaEntry Pending(MediaItem item) => new(item, null, ExifInfo.Empty, null);
}

public sealed record QuickFolder(string LabelKey, string Path);

/// <summary>A user-configured external application shown in the image context menu ("用 … 打开").</summary>
public sealed record ExternalApp(string Name, string ExecutablePath, string Arguments = "");

public enum ContextMenuKind
{
    Item,
    LibraryBackground,
    ViewerBackground,
}

/// <summary>An open context menu request anchored at a client-space pointer position.</summary>
public sealed record ContextMenuRequest(
    ContextMenuKind Kind,
    MediaItem? Item,
    float X,
    float Y,
    int Token);

public static class AppLimits
{
    private static bool Mobile => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser();

    /// <summary>Initial decode budget cap: enough for fit-to-window viewing without paying full-resolution memory up front.</summary>
    public static long PreviewPixels => Mobile ? 6_000_000 : 8_000_000;

    /// <summary>Full-detail budget when zoomed in; covers 12–16 MP phone photos on mobile and 24 MP on desktop.</summary>
    public static long DisplayPixels => Mobile ? 16_000_000 : 24_000_000;

    /// <summary>Animations keep a tighter budget so frame buffers never pile up.</summary>
    public static long AnimationPixels => Mobile ? 1_500_000 : 4_000_000;

    public const int StripThumbEdge = 192;
    public const int GridThumbEdge = 384;
}
