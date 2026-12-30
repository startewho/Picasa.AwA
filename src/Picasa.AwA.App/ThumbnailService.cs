using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Graphics;
using Picasa.AwA.Core;
using Picasa.AwA.Imaging;

namespace Picasa.AwA.App;

/// <summary>Memory LRU + optional disk cache + bounded background decoding for grid/filmstrip thumbnails.</summary>
public sealed class ThumbnailService
{
    private sealed class CacheEntry(string key, Bitmap bitmap)
    {
        public string Key { get; } = key;
        public Bitmap Bitmap { get; } = bitmap;
    }

    private readonly ImageCodecService _codec;
    private readonly SemaphoreSlim _decodeGate;
    private string? _cacheDirectory;
    private Func<string?>? _cacheDirectoryProvider;
    private bool _cacheDirectoryResolved = true;
    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _memory = new(StringComparer.Ordinal);
    private readonly LinkedList<CacheEntry> _lru = new();
    private readonly int _maxEntries;
    private bool _disposed;
    private bool _foregroundBusy;
    private TaskCompletionSource<bool>? _resumeSignal;

    public ThumbnailService(ImageCodecService codec, string? cacheDirectory, int maxEntries = 220)
    {
        _codec = codec;
        _maxEntries = Math.Max(32, maxEntries);
        bool mobile = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser();
        int decodeConcurrency = mobile ? 1 : 2;
        _decodeGate = new SemaphoreSlim(decodeConcurrency, decodeConcurrency);
        _cacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory) ? null : cacheDirectory;
    }

    /// <summary>
    /// Pauses new thumbnail decodes while the main image is loading so filmstrip/grid work does not compete with
    /// the foreground decode; cached bitmaps and already-running decodes are unaffected.
    /// </summary>
    public void SetForegroundBusy(bool busy)
    {
        lock (_gate)
        {
            if (_disposed || _foregroundBusy == busy) return;
            _foregroundBusy = busy;
            if (busy)
            {
                _resumeSignal ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            else
            {
                _resumeSignal?.TrySetResult(true);
                _resumeSignal = null;
            }
        }
    }

    private async Task WaitForForegroundAsync(CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            Task? wait;
            lock (_gate)
            {
                if (_disposed) throw new OperationCanceledException(ct);
                wait = _foregroundBusy ? (_resumeSignal ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)).Task : null;
            }
            if (wait is null) return;
            await wait.WaitAsync(ct).ConfigureAwait(false);
        }
    }

    public string? CacheDirectory => _cacheDirectory;

    /// <summary>Enable the on-disk thumbnail cache. Must be called before the first thumbnail is requested.</summary>
    public void EnableDiskCache(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;
        _cacheDirectory = directory;
        _cacheDirectoryProvider = null;
        _cacheDirectoryResolved = true;
    }

    /// <summary>
    /// Enable the disk cache with a lazily resolved directory. The provider runs off the UI thread on the first
    /// thumbnail request, so path creation/validation does not delay cold start.
    /// </summary>
    public void EnableLazyDiskCache(Func<string?> directoryProvider)
    {
        _cacheDirectoryProvider = directoryProvider ?? throw new ArgumentNullException(nameof(directoryProvider));
        _cacheDirectory = null;
        _cacheDirectoryResolved = false;
    }

    private string? ResolveCacheDirectory()
    {
        lock (_gate)
        {
            if (_cacheDirectoryResolved) return _cacheDirectory;
            _cacheDirectoryResolved = true;
            try
            {
                var directory = _cacheDirectoryProvider?.Invoke();
                _cacheDirectory = string.IsNullOrWhiteSpace(directory) ? null : directory;
            }
            catch
            {
                _cacheDirectory = null;
            }
            _cacheDirectoryProvider = null;
            return _cacheDirectory;
        }
    }

    public static string KeyOf(MediaItem item, int edge) =>
        edge.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + item.Id + "|" + item.SizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + item.ModifiedUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|v2";

    public Bitmap? TryGetCached(MediaItem item, int edge)
    {
        var key = KeyOf(item, edge);
        lock (_gate)
        {
            if (_disposed || !_memory.TryGetValue(key, out var node)) return null;
            _lru.Remove(node);
            _lru.AddFirst(node);
            return node.Value.Bitmap;
        }
    }

    public async Task<Bitmap?> LoadAsync(MediaItem item, int edge, CancellationToken ct = default)
    {
        if (_disposed) return null;
        var key = KeyOf(item, edge);
        if (TryGetCached(item, edge) is { } cached) return cached;
        try
        {
            var loaded = await Task.Run(() => LoadCoreAsync(item, edge, key, ct), ct).ConfigureAwait(false);
            if (loaded is not null && !AddToMemory(key, loaded))
            {
                loaded.Dispose();
                return null;
            }
            return loaded;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<Bitmap?> LoadCoreAsync(MediaItem item, int edge, string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string? cachePath = null;
        string? cacheDirectory = ResolveCacheDirectory();
        if (cacheDirectory is not null)
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            cachePath = Path.Combine(cacheDirectory, hash[..2], hash + ".pth");
            if (TryReadDisk(cachePath, out var diskBitmap)) return diskBitmap;
        }

        // Bound concurrent heavy decodes: large formats without native scaling can transiently hold a full frame.
        // While the main viewer image is loading, thumbnails wait instead of competing for CPU/IO.
        Bitmap? bmp = null;
        while (true)
        {
            await WaitForForegroundAsync(ct).ConfigureAwait(false);
            await _decodeGate.WaitAsync(ct).ConfigureAwait(false);
            bool allowed;
            lock (_gate) allowed = !_disposed && !_foregroundBusy;
            if (allowed) break;
            _decodeGate.Release();
            if (_disposed) throw new OperationCanceledException(ct);
        }
        try
        {
            ct.ThrowIfCancellationRequested();
            (bmp, _) = await _codec.DecodeThumbnailToBitmapAsync(item, edge, ct).ConfigureAwait(false);
        }
        finally
        {
            _decodeGate.Release();
        }

        if (bmp is not null && cachePath is not null)
        {
            try { WriteDisk(cachePath, bmp); } catch { /* cache is best-effort */ }
        }
        return bmp;
    }

    private static bool TryReadDisk(string path, out Bitmap? bitmap)
    {
        bitmap = null;
        try
        {
            if (!File.Exists(path)) return false;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 12 || bytes[0] != (byte)'P' || bytes[1] != (byte)'T' || bytes[2] != (byte)'H' || bytes[3] != (byte)'1') return false;
            int w = BitConverter.ToInt32(bytes, 4);
            int h = BitConverter.ToInt32(bytes, 8);
            if (w <= 0 || h <= 0 || w > 2048 || h > 2048) return false;
            long expected = (long)w * h * 4;
            if (bytes.Length - 12 != expected) return false;
            var bmp = new Bitmap(new PixelSize(w, h), AwAUI.Graphics.PixelFormat.Bgra8888);
            try
            {
                for (int y = 0; y < h; y++)
                    bytes.AsSpan(12 + y * w * 4, w * 4).CopyTo(bmp.GetRow(y));
                bmp.Invalidate();
                bitmap = bmp;
                return true;
            }
            catch
            {
                bmp.Dispose();
                return false;
            }
        }
        catch
        {
            return false;
        }
    }

    private static void WriteDisk(string path, Bitmap bmp)
    {
        var dir = Path.GetDirectoryName(path);
        if (dir is not null) Directory.CreateDirectory(dir);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write((byte)'P'); bw.Write((byte)'T'); bw.Write((byte)'H'); bw.Write((byte)'1');
            bw.Write(bmp.Width);
            bw.Write(bmp.Height);
            for (int y = 0; y < bmp.Height; y++) bw.Write(bmp.GetRow(y));
        }
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    private bool AddToMemory(string key, Bitmap bitmap)
    {
        lock (_gate)
        {
            if (_disposed) return false;
            if (_memory.ContainsKey(key)) return true;
            var node = _lru.AddFirst(new CacheEntry(key, bitmap));
            _memory[key] = node;
            while (_memory.Count > _maxEntries && _lru.Last is { } last)
            {
                _lru.RemoveLast();
                _memory.Remove(last.Value.Key);
                // Do not dispose: visible cells may still hold this bitmap until their next rebuild.
                // Once unreferenced, Bitmap's finalizer releases the unmanaged pixels.
            }
            return true;
        }
    }

    public void ClearMemory()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _memory.Clear();
            _lru.Clear();
        }
    }

    /// <summary>
    /// Releases every cached native thumbnail bitmap. Called when the root UI is torn down (for example an
    /// Android Activity being destroyed) so unmanaged pixel memory does not accumulate across reopen cycles.
    /// </summary>
    public void Dispose()
    {
        List<CacheEntry>? entries = null;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _resumeSignal?.TrySetResult(true);
            _resumeSignal = null;
            entries = new List<CacheEntry>(_lru);
            _memory.Clear();
            _lru.Clear();
        }
        if (entries is not null)
        {
            foreach (var entry in entries)
            {
                try { entry.Bitmap.Dispose(); } catch { }
            }
        }
    }
}
