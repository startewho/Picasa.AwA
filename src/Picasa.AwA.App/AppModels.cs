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

public sealed record MediaEntry(MediaItem Item, ImageHeader? Header, ExifInfo Exif, string? Error)
{
    public bool IsOk => Header is not null && Error is null;
    public bool IsInspected => Header is not null || Error is not null;
    public static MediaEntry Pending(MediaItem item) => new(item, null, ExifInfo.Empty, null);
}

public sealed record QuickFolder(string Label, string Path);

public static class AppLimits
{
    /// <summary>Maximum pixels decoded into one display frame. Desktop is larger; mobile trades resolution for memory safety.</summary>
    public static long DisplayPixels => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? 12_000_000 : 48_000_000;
    public static long AnimationPixels => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? 2_500_000 : 6_000_000;
    public const int StripThumbEdge = 256;
    public const int GridThumbEdge = 512;
}
