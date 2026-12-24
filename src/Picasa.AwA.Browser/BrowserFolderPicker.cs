using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Threading;
using System.Threading.Tasks;
using Picasa.AwA.App;

namespace Picasa.AwA.Browser;

/// <summary>
/// Browser folder picker backed by &lt;input type="file" webkitdirectory&gt;. The browser exposes no real folder
/// path, so each selected file is kept as a JS File handle and read into WASM memory on demand.
/// </summary>
internal static partial class BrowserFolderPicker
{
    private const long MaxFileBytes = 256L * 1024 * 1024;
    private const char FieldSeparator = '\u001f';
    private const char RecordSeparator = '\n';

    private static Task? _importTask;

    [JSImport("pickFolder", "picasa-browser")]
    private static partial Task<string> PickFolderJs();

    [JSImport("readFile", "picasa-browser")]
    private static partial Task<bool> ReadFileJs(int id, int address, double length);

    private static Task EnsureImportedAsync() =>
        _importTask ??= JSHost.ImportAsync("picasa-browser", "../picasa-browser.js");

    public static async Task<BrowserFolderPick?> PickAsync()
    {
        await EnsureImportedAsync().ConfigureAwait(true);
        var payload = await PickFolderJs().ConfigureAwait(true);
        if (string.IsNullOrEmpty(payload)) return null;

        var files = new List<BrowserPickedFile>();
        string? folderName = null;
        foreach (var record in payload.Split(RecordSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = record.Split(FieldSeparator);
            if (fields.Length < 5) continue;
            if (!int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int handle)) continue;
            var name = Uri.UnescapeDataString(fields[1]);
            var relativePath = Uri.UnescapeDataString(fields[2]).Replace('\\', '/').TrimStart('/');
            if (relativePath.Length == 0) relativePath = name;
            if (!long.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long size)) size = 0;
            if (!long.TryParse(fields[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out long modifiedMs)) modifiedMs = 0;
            if (name.Length == 0) name = relativePath[(relativePath.LastIndexOf('/') + 1)..];
            if (folderName is null)
            {
                int slash = relativePath.IndexOf('/');
                folderName = slash > 0 ? relativePath[..slash] : "已选择文件夹";
            }
            var modifiedUtc = modifiedMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(modifiedMs).UtcDateTime : DateTime.UtcNow;
            files.Add(new BrowserPickedFile(name, relativePath, Math.Max(0, size), modifiedUtc, ct => OpenReadAsync(handle, size, ct)));
        }

        return new BrowserFolderPick(folderName ?? "已选择文件夹", files);
    }

    private static async Task<Stream> OpenReadAsync(int handle, long size, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (size < 0) size = 0;
        if (size > MaxFileBytes)
            throw new IOException($"The browser file is too large to read into memory ({size} bytes).");
        var bytes = new byte[checked((int)size)];
        if (bytes.Length > 0)
        {
            GCHandle pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                int address = checked((int)unchecked((IntPtr)pinned.AddrOfPinnedObject()).ToInt64());
                bool ok = await ReadFileJs(handle, address, bytes.Length).ConfigureAwait(true);
                if (!ok) throw new IOException("The browser could not read the file.");
            }
            finally
            {
                pinned.Free();
            }
        }
        return new MemoryStream(bytes, writable: false);
    }
}
