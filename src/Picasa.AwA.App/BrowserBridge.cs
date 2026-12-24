using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Picasa.AwA.App;

/// <summary>One file returned by the browser's folder-upload picker (&lt;input webkitdirectory&gt;).</summary>
public sealed record BrowserPickedFile(
    string Name,
    string RelativePath,
    long SizeBytes,
    DateTime ModifiedUtc,
    Func<CancellationToken, Task<Stream>> OpenReadAsync,
    int SubfolderDepth = 0);

/// <summary>Result of a browser folder pick. A null pick means the user cancelled.</summary>
public sealed record BrowserFolderPick(string FolderName, IReadOnlyList<BrowserPickedFile> Files);

/// <summary>
/// Hook implemented by Picasa.AwA.Browser. The shared app stays platform-neutral; the browser head registers
/// the JS-backed folder picker before the application starts.
/// </summary>
public static class BrowserFileBridge
{
    public static Func<Task<BrowserFolderPick?>>? PickFolderAsync { get; set; }

    /// <summary>Returns files recursively collected from a dropped directory, or null when no directory drop is pending.</summary>
    public static Func<Task<BrowserFolderPick?>>? TakeDroppedAsync { get; set; }

    public static bool SupportsFolderPick => PickFolderAsync is not null;
}
