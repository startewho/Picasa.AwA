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
        public long Bytes { get; } = (long)bitmap.Width * bitmap.Height * 4;
    }

    private const long DefaultMaxBytes = 48L * 1024 * 1024;

    private readonly ImageCodecService _codec;
    private readonly SemaphoreSlim _decodeGate;
    private string? _cacheDirectory;
    private Func<string?>? _cacheDirectoryProvider;
    private bool _cacheDirectoryResolved = true;
    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _memory = new(StringComparer.Ordinal);
    private readonly LinkedList<CacheEntry> _lru = new();
    private readonly Dictionary<Bitmap, int> _pins = new();
    private readonly HashSet<Bitmap> _retiredPinned = new();
    private readonly int _maxEntries;
    private readonly long _maxBytes;
    private long _cachedBytes;
    private bool _disposed;
    private bool _foregroundBusy;
    private TaskCompletionSource<bool>? _resumeSignal;

    public ThumbnailService(ImageCodecService codec, string? cacheDirectory, int maxEntries = 220, long maxBytes = DefaultMaxBytes)
    {
        _codec = codec;
        _maxEntries = Math.Max(32, maxEntries);
        _maxBytes = Math.Max(1L * 1024 * 1024, maxBytes);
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

    /// <summary>Current unmanaged pixel memory held by the in-memory LRU (excluding retired-but-pinned bitmaps).</summary>
    public long CachedBytes
    {
        get { lock (_gate) return _cachedBytes; }
    }

    public int CachedEntryCount
    {
        get { lock (_gate) return _memory.Count; }
    }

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

    /// <summary>Cache lookup without pinning. Intended for callers that only inspect cache state or tests.</summary>
    public Bitmap? TryGetCached(MediaItem item, int edge)
    {
        var key = KeyOf(item, edge);
        lock (_gate)
        {
            if (_disposed || !_memory.TryGetValue(key, out var node)) return null;
            TouchLocked(node);
            return node.Value.Bitmap;
        }
    }

    /// <summary>
    /// Cache lookup for UI consumers. On a hit the returned bitmap is pinned until <see cref="Release"/> is called,
    /// so LRU eviction can never dispose pixels that are still being painted.
    /// </summary>
    public Bitmap? TryAcquireCached(MediaItem item, int edge)
    {
        var key = KeyOf(item, edge);
        lock (_gate)
        {
            if (_disposed || !_memory.TryGetValue(key, out var node)) return null;
            TouchLocked(node);
            PinLocked(node.Value.Bitmap);
            return node.Value.Bitmap;
        }
    }

    /// <summary>
    /// Loads a thumbnail shared through the cache without pinning it. UI cells should use
    /// <see cref="AcquireAsync"/> + <see cref="Release"/> so cache eviction can reclaim pixels safely.
    /// </summary>
    public async Task<Bitmap?> LoadAsync(MediaItem item, int edge, CancellationToken ct = default)
    {
        if (_disposed) return null;
        var key = KeyOf(item, edge);
        if (TryGetCached(item, edge) is { } cached) return cached;
        try
        {
            var loaded = await Task.Run(() => LoadCoreAsync(item, edge, key, ct), ct).ConfigureAwait(false);
            if (loaded is null) return null;
            Bitmap? result = null;
            Bitmap? duplicate = null;
            List<Bitmap>? evicted = null;
            lock (_gate)
            {
                if (_disposed)
                {
                    duplicate = loaded;
                }
                else if (_memory.TryGetValue(key, out var existing))
                {
                    TouchLocked(existing);
                    duplicate = loaded;
                    result = existing.Value.Bitmap;
                }
                else
                {
                    AddEntryLocked(key, loaded, ref evicted);
                    result = loaded;
                }
            }
            duplicate?.Dispose();
            DisposeList(evicted);
            return result;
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

    /// <summary>
    /// Loads a thumbnail and pins it for a UI consumer. The caller must call <see cref="Release"/> with the returned
    /// bitmap when done drawing it (cell unmount, replacement, or filmstrip scroll-out).
    /// </summary>
    public async Task<Bitmap?> AcquireAsync(MediaItem item, int edge, CancellationToken ct = default)
    {
        if (_disposed) return null;
        var key = KeyOf(item, edge);
        lock (_gate)
        {
            if (_disposed) return null;
            if (_memory.TryGetValue(key, out var node))
            {
                TouchLocked(node);
                PinLocked(node.Value.Bitmap);
                return node.Value.Bitmap;
            }
        }
        try
        {
            var loaded = await Task.Run(() => LoadCoreAsync(item, edge, key, ct), ct).ConfigureAwait(false);
            if (loaded is null) return null;
            Bitmap? result = null;
            Bitmap? duplicate = null;
            List<Bitmap>? evicted = null;
            lock (_gate)
            {
                if (_disposed)
                {
                    duplicate = loaded;
                }
                else if (_memory.TryGetValue(key, out var existing))
                {
                    TouchLocked(existing);
                    PinLocked(existing.Value.Bitmap);
                    duplicate = loaded;
                    result = existing.Value.Bitmap;
                }
                else
                {
                    AddEntryLocked(key, loaded, ref evicted);
                    PinLocked(loaded);
                    result = loaded;
                }
            }
            duplicate?.Dispose();
            DisposeList(evicted);
            return result;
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

    /// <summary>Releases one pin obtained from <see cref="TryAcquireCached"/> or <see cref="AcquireAsync"/>.</summary>
    public void Release(Bitmap? bitmap)
    {
        if (bitmap is null) return;
        bool dispose = false;
        lock (_gate)
        {
            if (_pins.TryGetValue(bitmap, out int count))
            {
                if (count <= 1)
                {
                    _pins.Remove(bitmap);
                    if (_retiredPinned.Remove(bitmap)) dispose = true;
                }
                else
                {
                    _pins[bitmap] = count - 1;
                }
            }
        }
        if (dispose) TryDispose(bitmap);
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
        }

        // Bound concurrent thumbnail work (both disk-cache reads and heavy decodes): large formats without native
        // scaling can transiently hold a full frame, and rapid grid scrolling must not fan out into many allocations.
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
            if (cachePath is not null && TryReadDisk(cachePath, out var diskBitmap)) return diskBitmap;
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
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 16 * 1024, FileOptions.SequentialScan);
            if (fs.Length < 12) return false;
            var header = new byte[12];
            fs.ReadExactly(header);
            if (header[0] != (byte)'P' || header[1] != (byte)'T' || header[2] != (byte)'H' || header[3] != (byte)'1') return false;
            int w = BitConverter.ToInt32(header, 4);
            int h = BitConverter.ToInt32(header, 8);
            if (w <= 0 || h <= 0 || w > 2048 || h > 2048) return false;
            long expected = (long)w * h * 4;
            if (fs.Length - 12 != expected) return false;
            var bmp = new Bitmap(new PixelSize(w, h), AwAUI.Graphics.PixelFormat.Bgra8888);
            try
            {
                for (int y = 0; y < h; y++)
                    fs.ReadExactly(bmp.GetRow(y));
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

    private static void TouchLocked(LinkedListNode<CacheEntry> node)
    {
        var list = node.List;
        if (list is null) return;
        list.Remove(node);
        list.AddFirst(node);
    }

    private void PinLocked(Bitmap bitmap)
    {
        _pins[bitmap] = (_pins.TryGetValue(bitmap, out int count) ? count : 0) + 1;
    }

    private void AddEntryLocked(string key, Bitmap bitmap, ref List<Bitmap>? disposeLater)
    {
        var entry = new CacheEntry(key, bitmap);
        var node = _lru.AddFirst(entry);
        _memory[key] = node;
        _cachedBytes += entry.Bytes;
        while ((_cachedBytes > _maxBytes || _memory.Count > _maxEntries) &&
               _lru.Last is { } last && !ReferenceEquals(last, node))
        {
            _lru.RemoveLast();
            _memory.Remove(last.Value.Key);
            _cachedBytes -= last.Value.Bytes;
            if (_pins.TryGetValue(last.Value.Bitmap, out int pins) && pins > 0)
            {
                // A visible cell/filmstrip still paints this bitmap; keep it alive until Release drops the last pin.
                _retiredPinned.Add(last.Value.Bitmap);
            }
            else
            {
                (disposeLater ??= new List<Bitmap>()).Add(last.Value.Bitmap);
            }
        }
    }

    private static void DisposeList(List<Bitmap>? bitmaps)
    {
        if (bitmaps is null) return;
        foreach (var bitmap in bitmaps) TryDispose(bitmap);
    }

    private static void TryDispose(Bitmap bitmap)
    {
        try { bitmap.Dispose(); } catch { }
    }

    public void ClearMemory()
    {
        List<Bitmap>? dispose = null;
        lock (_gate)
        {
            if (_disposed) return;
            foreach (var entry in _lru)
            {
                var bitmap = entry.Bitmap;
                if (_pins.TryGetValue(bitmap, out int pins) && pins > 0) _retiredPinned.Add(bitmap);
                else (dispose ??= new List<Bitmap>()).Add(bitmap);
            }
            _memory.Clear();
            _lru.Clear();
            _cachedBytes = 0;
        }
        DisposeList(dispose);
    }

    /// <summary>
    /// Releases every cached native thumbnail bitmap. Called when the root UI is torn down (for example an
    /// Android Activity being destroyed) so unmanaged pixel memory does not accumulate across reopen cycles.
    /// </summary>
    public void Dispose()
    {
        List<Bitmap>? entries = null;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _resumeSignal?.TrySetResult(true);
            _resumeSignal = null;
            entries = new List<Bitmap>(_lru.Count + _retiredPinned.Count);
            foreach (var entry in _lru) entries.Add(entry.Bitmap);
            foreach (var bitmap in _retiredPinned) entries.Add(bitmap);
            _memory.Clear();
            _lru.Clear();
            _pins.Clear();
            _retiredPinned.Clear();
            _cachedBytes = 0;
        }
        if (entries is not null)
        {
            foreach (var bitmap in entries) TryDispose(bitmap);
        }
    }
}
