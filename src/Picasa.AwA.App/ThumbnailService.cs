using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwAUI.Graphics;
using Picasa.AwA.Core;
using Picasa.AwA.Imaging;

namespace Picasa.AwA.App;

/// <summary>Memory LRU + optional disk cache + background decoding for grid/filmstrip thumbnails.</summary>
public sealed class ThumbnailService
{
    private sealed class CacheEntry(string key, Bitmap bitmap)
    {
        public string Key { get; } = key;
        public Bitmap Bitmap { get; } = bitmap;
    }

    private readonly ImageCodecService _codec;
    private string? _cacheDirectory;
    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _memory = new(StringComparer.Ordinal);
    private readonly LinkedList<CacheEntry> _lru = new();
    private readonly int _maxEntries;

    public ThumbnailService(ImageCodecService codec, string? cacheDirectory, int maxEntries = 420)
    {
        _codec = codec;
        _maxEntries = Math.Max(32, maxEntries);
        _cacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory) ? null : cacheDirectory;
        if (_cacheDirectory is not null)
        {
            try { Directory.CreateDirectory(_cacheDirectory); } catch { _cacheDirectory = null; }
        }
    }

    public string? CacheDirectory => _cacheDirectory;

    /// <summary>Enable the on-disk thumbnail cache. Must be called before the first thumbnail is requested.</summary>
    public void EnableDiskCache(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;
        try
        {
            Directory.CreateDirectory(directory);
            _cacheDirectory = directory;
        }
        catch
        {
            _cacheDirectory = null;
        }
    }

    public static string KeyOf(MediaItem item, int edge) =>
        edge.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + item.Id + "|" + item.SizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + item.ModifiedUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public Bitmap? TryGetCached(MediaItem item, int edge)
    {
        var key = KeyOf(item, edge);
        lock (_gate)
        {
            if (!_memory.TryGetValue(key, out var node)) return null;
            _lru.Remove(node);
            _lru.AddFirst(node);
            return node.Value.Bitmap;
        }
    }

    public async Task<Bitmap?> LoadAsync(MediaItem item, int edge, CancellationToken ct = default)
    {
        var key = KeyOf(item, edge);
        if (TryGetCached(item, edge) is { } cached) return cached;
        try
        {
            var loaded = await Task.Run(() => LoadCoreAsync(item, edge, key, ct), ct).ConfigureAwait(false);
            if (loaded is not null) AddToMemory(key, loaded);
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
        if (_cacheDirectory is not null)
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            cachePath = Path.Combine(_cacheDirectory, hash[..2], hash + ".pth");
            if (TryReadDisk(cachePath, out var diskBitmap)) return diskBitmap;
        }

        var data = await _codec.DecodeThumbnailAsync(item, edge, ct).ConfigureAwait(false);
        var bmp = BitmapUtil.FromBgra(data.Pixels, data.Width, data.Height, data.Stride);
        if (cachePath is not null)
        {
            try { WriteDisk(cachePath, data); } catch { /* cache is best-effort */ }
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
            if (bytes.Length < 16 || bytes[0] != (byte)'P' || bytes[1] != (byte)'T' || bytes[2] != (byte)'H' || bytes[3] != (byte)'1') return false;
            int w = BitConverter.ToInt32(bytes, 4);
            int h = BitConverter.ToInt32(bytes, 8);
            if (w <= 0 || h <= 0 || w > 2048 || h > 2048) return false;
            long expected = (long)w * h * 4;
            if (bytes.Length - 12 != expected) return false;
            var pixels = new byte[expected];
            Buffer.BlockCopy(bytes, 12, pixels, 0, (int)expected);
            bitmap = BitmapUtil.FromBgra(pixels, w, h, w * 4);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void WriteDisk(string path, ThumbnailData data)
    {
        var dir = Path.GetDirectoryName(path);
        if (dir is not null) Directory.CreateDirectory(dir);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write((byte)'P'); bw.Write((byte)'T'); bw.Write((byte)'H'); bw.Write((byte)'1');
            bw.Write(data.Width);
            bw.Write(data.Height);
            int len = data.Width * data.Height * 4;
            if (data.Stride == data.Width * 4)
            {
                bw.Write(data.Pixels, 0, Math.Min(len, data.Pixels.Length));
            }
            else
            {
                var row = new byte[data.Width * 4];
                for (int y = 0; y < data.Height; y++)
                {
                    Buffer.BlockCopy(data.Pixels, y * data.Stride, row, 0, row.Length);
                    bw.Write(row, 0, row.Length);
                }
            }
        }
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    private void AddToMemory(string key, Bitmap bitmap)
    {
        lock (_gate)
        {
            if (_memory.ContainsKey(key)) return;
            var node = _lru.AddFirst(new CacheEntry(key, bitmap));
            _memory[key] = node;
            while (_memory.Count > _maxEntries && _lru.Last is { } last)
            {
                _lru.RemoveLast();
                _memory.Remove(last.Value.Key);
                // Do not dispose: UI elements may still hold this bitmap until their next rebuild.
            }
        }
    }

    public void ClearMemory()
    {
        lock (_gate)
        {
            _memory.Clear();
            _lru.Clear();
        }
    }
}
