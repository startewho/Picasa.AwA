using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwA.Arc;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Core;
using Picasa.AwA.Imaging;

namespace Picasa.AwA.App;

/// <summary>Application state and actions. UI components read State fields in Build() and call methods for discrete events.</summary>
public sealed class AppStore
{
    private readonly ImageCodecService _codec;
    private readonly ThumbnailService _thumbnails;
    private readonly object _localizationGate = new();
    private LocalizationManager? _localization;
    private readonly ConcurrentQueue<Action> _posted = new();
    private readonly Dictionary<string, MediaItem> _sessionItems = new(StringComparer.Ordinal);
    private string? _settingsPath;
    private string? _legacySettingsPath;
    private CancellationTokenSource? _scanCts;
    private CancellationTokenSource? _folderFillCts;
    private int _folderFillGen;
    private readonly ConcurrentQueue<MediaItem> _inspectQueue = new();
    private readonly ConcurrentDictionary<string, byte> _inspectRequested = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _inspectFixedGate;
    private readonly SemaphoreSlim _inspectSlowGate;
    private readonly object _inspectWakeLock = new();
    private TaskCompletionSource<bool>? _inspectWake;
    private CancellationTokenSource? _inspectCts = new();
    private int _inspectEpoch;
    private int _inspectWorkersStarted;
    private readonly SemaphoreSlim _docDecodeGate = new(1, 1);
    private const int PyramidDelayMs = 160;
    private CancellationTokenSource? _docCts;
    private CancellationTokenSource? _animCts;
    private CancellationTokenSource? _frameCts;
    private CancellationTokenSource? _upgradeCts;
    private CancellationTokenSource? _metaCts;
    private string? _metadataItemId;
    private int _docGen;
    private int _animGen;
    private int _frameGen;
    private int _toastSeq;
    private int _contextSeq;
    private CancellationTokenSource? _qrCts;
    private int _qrGen;
    private bool _upgradeInFlight;
    private bool _previewTierUpgraded;
    private TimeSpan _slideshowDue = TimeSpan.MinValue;

    public AppStore()
    {
        _codec = new ImageCodecService(TranslateImaging);
        bool mobile = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser();
        long thumbnailCacheBytes = OperatingSystem.IsBrowser() ? 16L * 1024 * 1024 : mobile ? 24L * 1024 * 1024 : 48L * 1024 * 1024;
        _thumbnails = new ThumbnailService(_codec, null, OperatingSystem.IsBrowser() ? 64 : mobile ? 80 : 220, thumbnailCacheBytes);
        int fixedConcurrency = mobile ? 2 : Math.Clamp(Environment.ProcessorCount, 2, 4);
        _inspectFixedGate = new SemaphoreSlim(fixedConcurrency, fixedConcurrency);
        _inspectSlowGate = new SemaphoreSlim(2, 2);
        Stage.DetailRequested += OnDetailRequested;
        // Warm globalization data off the UI thread so official CultureInfo-based localization does not block
        // window creation on first use.
        _ = Task.Run(() =>
        {
            try
            {
                _ = CultureInfo.GetCultureInfo(AppLocalization.Chinese).DateTimeFormat;
                _ = CultureInfo.GetCultureInfo(AppLocalization.English).DateTimeFormat;
            }
            catch { }
        });
    }

    public ImageCodecService Codec => _codec;
    public ThumbnailService Thumbnails => _thumbnails;
    public StageController Stage { get; } = new();

    /// <summary>Official AwAUI localization manager backed by the embedded JSON catalogs.</summary>
    public LocalizationManager Localization
    {
        get
        {
            var current = System.Threading.Volatile.Read(ref _localization);
            if (current is not null) return current;
            lock (_localizationGate)
            {
                _localization ??= AppLocalization.CreateManager(Language.Peek());
                return _localization;
            }
        }
    }

    public State<string> Language { get; } = new(AppLocalization.DefaultLanguage);

    private string TranslateImaging(string key, object?[] args) => Localization.T(key, args);

    private string Tr(string key) => Localization.T(key);

    private string Tr(string key, params object?[] args) => Localization.T(key, args);

    // ---- navigation / content state
    public State<AppScreen> Screen { get; } = new(AppScreen.Library);
    public State<IReadOnlyList<MediaEntry>> Entries { get; } = new(Array.Empty<MediaEntry>());
    public State<int> ActiveIndex { get; } = new(-1);
    public State<LibrarySource> Source { get; } = new(LibrarySource.Folder);
    public State<string?> FolderPath { get; } = new((string?)null);
    public State<string> FolderTitle { get; } = new("图库");
    public State<bool> IsBusy { get; } = new(false);
    public State<string> StatusText { get; } = new("");
    public State<string> ToastText { get; } = new("");
    public State<bool> IsLightTheme { get; } = new(false);
    public State<bool> IsDragOver { get; } = new(false);
    public State<ContextMenuRequest?> ContextMenu { get; } = new((ContextMenuRequest?)null);

    // ---- settings (Windows file associations + external "open with" apps)
    public State<bool> SettingsOpen { get; } = new(false);
    public State<bool> SettingsInSeparateWindow { get; } = new(false);
    public State<bool> IncludeSubfolders { get; } = new(false);
    public State<int> PreviewMaxMegapixels { get; } = new(0);
    public State<IReadOnlyList<ExternalApp>> ExternalApps { get; } = new(Array.Empty<ExternalApp>());
    public State<IReadOnlyList<string>> AssociatedExtensions { get; } = new(Array.Empty<string>());
    public event Action? SettingsCloseRequested;

    // ---- library view state
    public State<string> SearchQuery { get; } = new("");
    public State<FolderSort> Sort { get; } = new(FolderSort.Name);
    public State<int> TileSize { get; } = new(190);
    public State<bool> SidebarOpen { get; } = new(false);
    public State<string> SelectedId { get; } = new("");
    public State<IReadOnlyList<string>> Favorites { get; } = new(Array.Empty<string>());
    public State<IReadOnlyList<string>> Recents { get; } = new(Array.Empty<string>());

    // ---- viewer state
    public State<bool> InfoOpen { get; } = new(false);
    public State<bool> FilmstripOpen { get; } = new(true);
    public State<DocumentPhase> Phase { get; } = new(DocumentPhase.Idle);
    public State<string> DocumentError { get; } = new("");
    public State<ImageHeader?> ActiveHeader { get; } = new((ImageHeader?)null);
    public State<ExifInfo> ActiveExif { get; } = new(ExifInfo.Empty);
    public State<string> FrameNote { get; } = new("");
    public State<bool> IsAnimationPlaying { get; } = new(false);
    public State<int> CurrentFrameIndex { get; } = new(0);
    public State<QrExtractionState?> QrExtraction { get; } = new((QrExtractionState?)null);

    // ---- slideshow state
    public State<bool> IsSlideshowActive { get; } = new(false);
    public State<bool> IsSlideshowPaused { get; } = new(false);
    public State<int> SlideshowIntervalSeconds { get; } = new(3);

    // ------------------------------------------------------------------ setup

    public void ConfigureStorage(AppPaths paths)
    {
        if (!OperatingSystem.IsBrowser())
        {
            try { _thumbnails.EnableLazyDiskCache(() => Path.Combine(paths.Cache, "thumbs")); } catch { }
            try
            {
                var appData = paths.AppData;
                Directory.CreateDirectory(appData);
                _settingsPath = Path.Combine(appData, "settings.ini");
                _legacySettingsPath = Path.Combine(appData, "lists.txt");
                LoadSettings();
            }
            catch { _settingsPath = null; }
        }
        if (PicasaApplication.ForceLightTheme is { } forced)
        {
            bool light = forced;
            IsLightTheme.Value = light;
            ApplyTheme(light);
        }
        else
        {
            ApplyTheme(IsLightTheme.Peek());
        }
    }

    public static void ApplyArcTheme(bool light) =>
        ArcTheme.Apply(t => (light ? t.Light() : t.Dark()).Accent(ArcAccentPreset.Blue));

    public void ApplyTheme(bool light)
    {
        IsLightTheme.Value = light;
        ApplyArcTheme(light);
        Stage.SetStageTheme(light);
    }

    public void ToggleTheme()
    {
        bool light = !IsLightTheme.Peek();
        ApplyTheme(light);
        SaveSettings();
    }

    public void SetLanguage(string? language)
    {
        string normalized = AppLocalization.NormalizeLanguage(language);
        bool changed = Language.Peek() != normalized;
        Language.Value = normalized;
        LocalizationManager manager;
        lock (_localizationGate)
        {
            _localization ??= AppLocalization.CreateManager(normalized);
            manager = _localization;
        }
        manager.SetCulture(CultureInfo.GetCultureInfo(normalized));
        if (!changed) return;
        if (Source.Peek() == LibrarySource.Favorites) FolderTitle.Value = Localization.T("title.favorites");
        else if (Source.Peek() == LibrarySource.Recent) FolderTitle.Value = Localization.T("title.recent");
        else if (Source.Peek() == LibrarySource.Picked) FolderTitle.Value = Localization.T("title.picked");
        else if (FolderTitle.Peek() is "图库" or "Library") FolderTitle.Value = Localization.T("library.title");
        if (!string.IsNullOrEmpty(StatusText.Peek())) StatusText.Value = "";
        if (!string.IsNullOrEmpty(ToastText.Peek())) ToastText.Value = "";
        SaveSettings();
    }

    private Action? _postWake;
    private int _postWakePending;

    /// <summary>Thread-safe: queue work to run on the UI thread during the next drain tick.</summary>
    public void Post(Action action)
    {
        _posted.Enqueue(action);
        // Wake the UI immediately (instead of waiting for the next 8 ms clock tick) and coalesce bursts.
        if (Interlocked.CompareExchange(ref _postWakePending, 1, 0) == 0)
        {
            try { _postWake?.Invoke(); }
            catch { _postWakePending = 0; }
        }
    }

    /// <summary>Optional UI-thread wake hook installed by the shell so background results apply before the next frame.</summary>
    public void SetPostWake(Action? wake) => _postWake = wake;

    /// <summary>Runs on the UI thread from PicasaShell's clock-driven pump or the dispatcher wake callback.</summary>
    public void DrainPosted()
    {
        Interlocked.Exchange(ref _postWakePending, 0);
        int budget = 64;
        while (budget-- > 0 && _posted.TryDequeue(out var action))
        {
            try { action(); }
            catch { /* UI callbacks must never take down the post pump */ }
        }
        if (!_posted.IsEmpty && Interlocked.CompareExchange(ref _postWakePending, 1, 0) == 0)
        {
            try { _postWake?.Invoke(); }
            catch { _postWakePending = 0; }
        }
    }

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    private static readonly string[] LegacyPrefixes =
    [
        "FAV\t", "REC\t", "EXTAPP\t", "THEME\t", "LANGUAGE\t", "SUBFOLDERS\t", "PREVIEW_MAX_MP\t",
    ];

    private static bool LooksLikeLegacyLists(IReadOnlyList<string> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].TrimStart('\uFEFF');
            for (int p = 0; p < LegacyPrefixes.Length; p++)
                if (line.StartsWith(LegacyPrefixes[p], StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private void LoadSettings()
    {
        if (_settingsPath is null) return;
        string? source = null;
        bool fromLegacyFile = false;
        if (File.Exists(_settingsPath)) source = _settingsPath;
        else if (_legacySettingsPath is not null && File.Exists(_legacySettingsPath))
        {
            source = _legacySettingsPath;
            fromLegacyFile = true;
        }
        if (source is null) return;

        var lines = File.ReadAllLines(source);
        bool legacyFormat = fromLegacyFile || LooksLikeLegacyLists(lines);
        var fav = new List<string>();
        var rec = new List<string>();
        var apps = new List<ExternalApp>();
        bool? light = null;

        if (legacyFormat)
        {
            foreach (var raw in lines) ParseLegacyLine(raw, fav, rec, apps, ref light);
        }
        else
        {
            var ini = IniConfig.Parse(lines);
            if (ini.Get("General", "theme") is { } theme)
            {
                if (theme.Equals("light", StringComparison.OrdinalIgnoreCase)) light = true;
                else if (theme.Equals("dark", StringComparison.OrdinalIgnoreCase)) light = false;
            }
            if (ini.Get("General", "language") is { } language)
                Language.Value = AppLocalization.NormalizeLanguage(language);
            if (ini.Get("General", "includeSubfolders") is { } subfolders && TryParseIniBool(subfolders, out bool include))
                IncludeSubfolders.Value = include;
            if (ini.Get("General", "previewMaxMegapixels") is { } cap &&
                int.TryParse(cap, NumberStyles.Integer, CultureInfo.InvariantCulture, out int previewMp))
                PreviewMaxMegapixels.Value = previewMp <= 0 ? 0 : Math.Clamp(previewMp, 1, 64);
            foreach (var value in ini.GetValues("Favorites"))
                if (!string.IsNullOrWhiteSpace(value)) fav.Add(value);
            foreach (var value in ini.GetValues("Recent"))
                if (!string.IsNullOrWhiteSpace(value)) rec.Add(value);
            foreach (var value in ini.GetValues("ExternalApps"))
                ParseIniExternalApp(value, apps);
        }

        Favorites.Value = fav.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        Recents.Value = rec.Distinct(StringComparer.OrdinalIgnoreCase).Take(120).ToArray();
        ExternalApps.Value = apps.ToArray();
        if (light is { } saved) IsLightTheme.Value = saved;
        var localization = System.Threading.Volatile.Read(ref _localization);
        if (localization is not null) localization.SetCulture(CultureInfo.GetCultureInfo(Language.Peek()));

        // Migrate the old lists.txt format (or a legacy-format settings.ini) to INI immediately.
        if (legacyFormat) SaveSettings();
    }

    private void ParseLegacyLine(string raw, List<string> fav, List<string> rec, List<ExternalApp> apps, ref bool? light)
    {
        if (raw.StartsWith("FAV\t", StringComparison.Ordinal)) fav.Add(raw[4..]);
        else if (raw.StartsWith("REC\t", StringComparison.Ordinal)) rec.Add(raw[4..]);
        else if (raw.StartsWith("EXTAPP\t", StringComparison.Ordinal))
        {
            string[] parts = raw.Split('\t');
            if (parts.Length >= 4)
            {
                string? name = DecodeListField(parts[1]);
                string? exe = DecodeListField(parts[2]);
                string? args = DecodeListField(parts[3]);
                if (exe is not null && args is not null && !string.IsNullOrWhiteSpace(exe))
                {
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        try { name = Path.GetFileNameWithoutExtension(exe); } catch { name = Localization.T("external.defaultName"); }
                    }
                    apps.Add(new ExternalApp(string.IsNullOrWhiteSpace(name) ? Localization.T("external.defaultName") : name!, exe, args));
                }
            }
        }
        else if (raw == "THEME\tlight") light = true;
        else if (raw == "THEME\tdark") light = false;
        else if (raw.StartsWith("LANGUAGE\t", StringComparison.Ordinal))
            Language.Value = AppLocalization.NormalizeLanguage(raw["LANGUAGE\t".Length..]);
        else if (raw == "SUBFOLDERS\t1" || raw == "SUBFOLDERS\ttrue") IncludeSubfolders.Value = true;
        else if (raw == "SUBFOLDERS\t0" || raw == "SUBFOLDERS\tfalse") IncludeSubfolders.Value = false;
        else if (raw.StartsWith("PREVIEW_MAX_MP\t", StringComparison.Ordinal))
        {
            if (int.TryParse(raw["PREVIEW_MAX_MP\t".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int previewMp))
                PreviewMaxMegapixels.Value = previewMp <= 0 ? 0 : Math.Clamp(previewMp, 1, 64);
        }
    }

    private void ParseIniExternalApp(string value, List<ExternalApp> apps)
    {
        string[] parts = value.Split('|');
        if (parts.Length < 3) return;
        string? name = DecodeListField(parts[0]);
        string? exe = DecodeListField(parts[1]);
        string? args = DecodeListField(parts[2]);
        if (exe is null || args is null || string.IsNullOrWhiteSpace(exe)) return;
        if (string.IsNullOrWhiteSpace(name))
        {
            try { name = Path.GetFileNameWithoutExtension(exe); } catch { name = Localization.T("external.defaultName"); }
        }
        apps.Add(new ExternalApp(string.IsNullOrWhiteSpace(name) ? Localization.T("external.defaultName") : name!, exe, args));
    }

    private static bool TryParseIniBool(string value, out bool result)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "1":
            case "true":
            case "yes":
            case "on":
                result = true;
                return true;
            case "0":
            case "false":
            case "no":
            case "off":
                result = false;
                return true;
            default:
                result = false;
                return false;
        }
    }

    private void SaveSettings()
    {
        if (_settingsPath is null) return;
        try
        {
            var lines = new List<string>
            {
                "[General]",
                "theme=" + (IsLightTheme.Peek() ? "light" : "dark"),
                "language=" + Language.Peek(),
                "includeSubfolders=" + (IncludeSubfolders.Peek() ? "true" : "false"),
                "previewMaxMegapixels=" + PreviewMaxMegapixels.Peek().ToString(CultureInfo.InvariantCulture),
                "",
                "[Favorites]",
            };
            int index = 1;
            foreach (var p in Favorites.Peek())
                lines.Add((index++).ToString(CultureInfo.InvariantCulture) + "=" + p);
            lines.Add("");
            lines.Add("[Recent]");
            index = 1;
            foreach (var p in Recents.Peek())
                lines.Add((index++).ToString(CultureInfo.InvariantCulture) + "=" + p);
            lines.Add("");
            lines.Add("[ExternalApps]");
            index = 1;
            foreach (var app in ExternalApps.Peek())
                lines.Add((index++).ToString(CultureInfo.InvariantCulture) + "=" + EncodeListField(app.Name) + "|" + EncodeListField(app.ExecutablePath) + "|" + EncodeListField(app.Arguments));
            var tmp = _settingsPath + ".tmp";
            File.WriteAllLines(tmp, lines, Utf8NoBom);
            File.Move(tmp, _settingsPath, overwrite: true);
            if (_legacySettingsPath is not null)
            {
                try { if (File.Exists(_legacySettingsPath)) File.Delete(_legacySettingsPath); } catch { }
                _legacySettingsPath = null;
            }
        }
        catch { /* persistence is best-effort */ }
    }

    private static string EncodeListField(string? value) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));

    private static string? DecodeListField(string value)
    {
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); }
        catch { return null; }
    }

    public void Toast(string message)
    {
        ToastText.Value = message;
        int seq = ++_toastSeq;
        _ = Task.Delay(2800).ContinueWith(_ => Post(() =>
        {
            if (seq == _toastSeq) ToastText.Value = "";
        }), TaskScheduler.Default);
    }

    /// <summary>
    /// Stable key for favorites/recents. Real paths are persisted; browser-picked files have no path and
    /// live only for the current page session, keyed by their transient item id.
    /// </summary>
    private static string? StorageKeyOf(MediaItem item)
    {
        if (!string.IsNullOrEmpty(item.FilePath)) return item.FilePath;
        return OperatingSystem.IsBrowser() ? item.Id : null;
    }

    private void RememberSessionItem(MediaItem item)
    {
        if (OperatingSystem.IsBrowser() && string.IsNullOrEmpty(item.FilePath))
            _sessionItems[item.Id] = item;
    }

    public bool IsFavorite(MediaItem item)
    {
        var key = StorageKeyOf(item);
        if (key is null) return false;
        return Favorites.Peek().Any(p => string.Equals(p, key, StringComparison.OrdinalIgnoreCase));
    }

    public void ToggleFavorite(MediaItem item)
    {
        var key = StorageKeyOf(item);
        if (key is null)
        {
            Toast(Tr("toast.favoriteNotSupported"));
            return;
        }
        RememberSessionItem(item);
        var list = Favorites.Peek().ToList();
        int idx = list.FindIndex(p => string.Equals(p, key, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
        {
            list.RemoveAt(idx);
            Toast(Tr("toast.unfavorited"));
        }
        else
        {
            list.Insert(0, key);
            Toast(Tr("toast.favorited"));
        }
        Favorites.Value = list.ToArray();
        SaveSettings();
    }

    private void TrackRecent(MediaItem item)
    {
        var key = StorageKeyOf(item);
        if (key is null) return;
        RememberSessionItem(item);
        var list = Recents.Peek().ToList();
        list.RemoveAll(p => string.Equals(p, key, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, key);
        if (list.Count > 120) list.RemoveRange(120, list.Count - 120);
        Recents.Value = list.ToArray();
        SaveSettings();
    }

    public static IReadOnlyList<QuickFolder> GetQuickFolders()
    {
        var result = new List<QuickFolder>();
        if (OperatingSystem.IsBrowser()) return result;
        void Add(string labelKey, Environment.SpecialFolder folder)
        {
            try
            {
                var path = Environment.GetFolderPath(folder);
                if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path) && !result.Any(q => string.Equals(q.Path, path, StringComparison.OrdinalIgnoreCase)))
                    result.Add(new QuickFolder(labelKey, path));
            }
            catch { }
        }
        Add("library.quick.pictures", Environment.SpecialFolder.MyPictures);
        Add("library.quick.desktop", Environment.SpecialFolder.DesktopDirectory);
        try
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var downloads = string.IsNullOrEmpty(home) ? null : Path.Combine(home, "Downloads");
            if (downloads is not null && Directory.Exists(downloads) && !result.Any(q => string.Equals(q.Path, downloads, StringComparison.OrdinalIgnoreCase)))
                result.Add(new QuickFolder("library.quick.downloads", downloads));
        }
        catch { }
        return result;
    }

    // ------------------------------------------------------------------ loading lists

    private void CancelScan()
    {
        try { _scanCts?.Cancel(); } catch { }
        _scanCts?.Dispose();
        _scanCts = null;
    }

    /// <summary>Cancels background folder completion work (sibling scan/inspection) and invalidates pending UI merges.</summary>
    private void CancelFolderFill()
    {
        _folderFillGen++;
        try { _folderFillCts?.Cancel(); } catch { }
        _folderFillCts?.Dispose();
        _folderFillCts = null;
    }

    private void ResetLazyInspection()
    {
        try { _inspectCts?.Cancel(); } catch { }
        _inspectCts?.Dispose();
        _inspectCts = new CancellationTokenSource();
        _inspectEpoch++;
        _inspectWorkersStarted = 0;
        _inspectRequested.Clear();
        while (_inspectQueue.TryDequeue(out _)) { }
        WakeInspectWorkers();
    }

    private void CancelLazyInspection()
    {
        try { _inspectCts?.Cancel(); } catch { }
        _inspectCts?.Dispose();
        _inspectCts = null;
        _inspectEpoch++;
        _inspectWorkersStarted = 0;
        _inspectRequested.Clear();
        while (_inspectQueue.TryDequeue(out _)) { }
        WakeInspectWorkers();
    }

    /// <summary>
    /// Queues header inspection for a visible/needed entry on a low-priority background worker. Called by
    /// GridCell/Filmstrip so only visible-range images pay header parsing instead of the whole folder.
    /// </summary>
    internal void RequestInspect(MediaItem item)
    {
        var cts = _inspectCts;
        if (cts is null || cts.IsCancellationRequested) return;
        if (!_inspectRequested.TryAdd(item.Id, 0)) return;
        _inspectQueue.Enqueue(item);
        WakeInspectWorkers();
        if (Interlocked.Exchange(ref _inspectWorkersStarted, 1) == 0)
        {
            int epoch = _inspectEpoch;
            var ct = cts.Token;
            for (int i = 0; i < 4; i++) _ = Task.Run(() => InspectWorkerAsync(epoch, ct));
        }
    }

    private void WakeInspectWorkers()
    {
        TaskCompletionSource<bool>? wake;
        lock (_inspectWakeLock)
        {
            wake = _inspectWake;
            _inspectWake = null;
        }
        wake?.TrySetResult(true);
    }

    private Task WaitForInspectWakeAsync(CancellationToken ct)
    {
        Task waitTask;
        lock (_inspectWakeLock)
        {
            if (!_inspectQueue.IsEmpty) return Task.CompletedTask;
            _inspectWake ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            waitTask = _inspectWake.Task;
        }
        return waitTask.WaitAsync(ct);
    }

    private async Task InspectWorkerAsync(int epoch, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (!_inspectQueue.TryDequeue(out var item))
                {
                    await WaitForInspectWakeAsync(ct).ConfigureAwait(false);
                    continue;
                }
                // Do not compete with the foreground image decode; after Ready/Error the visible entries inspect.
                while (Phase.Peek() == DocumentPhase.Loading && !ct.IsCancellationRequested)
                    await Task.Delay(25, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested) break;
                var gate = IsSlowStoragePath(item.FilePath) ? _inspectSlowGate : _inspectFixedGate;
                await gate.WaitAsync(ct).ConfigureAwait(false);
                MediaScanResult scan;
                try { scan = await _codec.InspectAsync(item, readMetadata: false, ct).ConfigureAwait(false); }
                finally { gate.Release(); }
                if (ct.IsCancellationRequested) break;
                var updated = scan.IsOk
                    ? new MediaEntry(item, scan.Header, scan.Exif, null)
                    : new MediaEntry(item, null, ExifInfo.Empty, scan.Error ?? Tr("library.unreadable"));
                Post(() =>
                {
                    if (epoch != _inspectEpoch || ct.IsCancellationRequested) return;
                    UpdateEntryInspection(item.Id, updated, onlyIfUninspected: true);
                });
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    private static bool IsSlowStoragePath(string? path)
    {
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser()) return true;
        if (string.IsNullOrEmpty(path)) return true;
        try
        {
            if (path!.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            string? root = Path.GetPathRoot(path);
            if (!string.IsNullOrEmpty(root))
            {
                var type = new DriveInfo(root).DriveType;
                if (type is DriveType.Network or DriveType.Removable or DriveType.CDRom) return true;
            }
        }
        catch { return true; }
        return false;
    }

    private void UpdateEntryInspection(string id, MediaEntry updated, bool onlyIfUninspected)
    {
        var entries = Entries.Peek();
        int index = -1;
        for (int i = 0; i < entries.Count; i++)
            if (string.Equals(entries[i].Item.Id, id, StringComparison.Ordinal)) { index = i; break; }
        if (index < 0) return;
        if (onlyIfUninspected && entries[index].IsInspected) return;
        var next = new MediaEntry[entries.Count];
        for (int i = 0; i < entries.Count; i++) next[i] = i == index ? updated : entries[i];
        Entries.Value = next;
    }

    private void StopDocumentWork()
    {
        _docGen++;
        _animGen++;
        _frameGen++;
        _upgradeInFlight = false;
        try { _docCts?.Cancel(); } catch { }
        try { _animCts?.Cancel(); } catch { }
        try { _frameCts?.Cancel(); } catch { }
        try { _upgradeCts?.Cancel(); } catch { }
        try { _metaCts?.Cancel(); } catch { }
        _docCts?.Dispose(); _docCts = null;
        _animCts?.Dispose(); _animCts = null;
        _frameCts?.Dispose(); _frameCts = null;
        _upgradeCts?.Dispose(); _upgradeCts = null;
        _metaCts?.Dispose(); _metaCts = null;
        _metadataItemId = null;
        IsAnimationPlaying.Value = false;
    }

    private void StopFrameWork()
    {
        _animGen++;
        _frameGen++;
        _upgradeInFlight = false;
        try { _animCts?.Cancel(); } catch { }
        try { _frameCts?.Cancel(); } catch { }
        try { _upgradeCts?.Cancel(); } catch { }
        _animCts?.Dispose(); _animCts = null;
        _frameCts?.Dispose(); _frameCts = null;
        _upgradeCts?.Dispose(); _upgradeCts = null;
        IsAnimationPlaying.Value = false;
    }

    private void SetPhase(DocumentPhase phase)
    {
        Phase.Value = phase;
        _thumbnails.SetForegroundBusy(phase == DocumentPhase.Loading);
    }

    private void ResetForLibrary()
    {
        _docGen++;
        StopDocumentWork();
        ResetLazyInspection();
        CloseContextMenu();
        CloseQrExtraction();
        if (IsDragOver.Peek()) IsDragOver.Value = false;
        StopSlideshow();
        Screen.Value = AppScreen.Library;
        ActiveIndex.Value = -1;
        InfoOpen.Value = false;
        SelectedId.Value = "";
        SetPhase(DocumentPhase.Idle);
        DocumentError.Value = "";
        ActiveHeader.Value = null;
        ActiveExif.Value = ExifInfo.Empty;
        FrameNote.Value = "";
        CurrentFrameIndex.Value = 0;
        Stage.SetEmpty();
    }

    public async Task LoadFolderAsync(string path, bool enterFirst = false, string? focusFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        CancelScan();
        CancelFolderFill();
        ResetForLibrary();
        var autoOpen = PicasaApplication.AutoOpenIndex;
        PicasaApplication.AutoOpenIndex = -1;
        var includeSubfolders = IncludeSubfolders.Peek();
        var scanCts = new CancellationTokenSource();
        _scanCts = scanCts;
        var ct = scanCts.Token;
        Source.Value = LibrarySource.Folder;
        FolderPath.Value = path;
        string title;
        try { title = new DirectoryInfo(path).Name; } catch { title = path; }
        FolderTitle.Value = string.IsNullOrWhiteSpace(title) ? path : title;
        SearchQuery.Value = "";
        IsBusy.Value = true;
        StatusText.Value = Tr("status.scanning");
        Stage.SetEmpty();
        try
        {
            // Enumerate in batches and push pending tiles as they are discovered; the viewer opens as soon as
            // enumeration finishes without waiting for every image header to be inspected.
            var items = await Task.Run(() => EnumerateFolderBatched(path, includeSubfolders, ct, batch =>
            {
                if (ct.IsCancellationRequested) return;
                Post(() => AppendPendingFolderBatch(ct, path, batch));
            }), ct).ConfigureAwait(false);
            if (ct.IsCancellationRequested) return;
            var scanned = items.ToArray();
            Post(() =>
            {
                if (ct.IsCancellationRequested) return;
                var sorted = SortEntries(scanned.Select(MediaEntry.Pending).ToArray(), Sort.Peek());
                Entries.Value = sorted;
                IsBusy.Value = false;
                StatusText.Value = sorted.Count == 0 ? Tr("status.folderEmpty") : "";
                if (sorted.Count > 0)
                {
                    int focusIndex = focusFilePath is null ? -1 : IndexOfFilePath(sorted, focusFilePath);
                    if (focusIndex >= 0) EnterViewer(focusIndex);
                    else if (autoOpen >= 0) EnterViewer(Math.Clamp(autoOpen, 0, sorted.Count - 1));
                    else if (enterFirst) EnterViewer(0);
                }
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Post(() =>
            {
                if (ct.IsCancellationRequested) return;
                Entries.Value = Array.Empty<MediaEntry>();
                IsBusy.Value = false;
                StatusText.Value = "";
                Toast(Tr("toast.folderReadFailed", Short(ex.Message, 80)));
            });
        }
    }

    private void AppendPendingFolderBatch(CancellationToken ct, string folderPath, IReadOnlyList<MediaItem> batch)
    {
        if (ct.IsCancellationRequested || batch.Count == 0) return;
        if (Source.Peek() != LibrarySource.Folder) return;
        if (!string.Equals(FolderPath.Peek(), folderPath, FilePathComparison)) return;
        var existing = Entries.Peek();
        var combined = new List<MediaEntry>(existing.Count + batch.Count);
        combined.AddRange(existing);
        foreach (var item in batch) combined.Add(MediaEntry.Pending(item));
        Entries.Value = combined.ToArray();
        StatusText.Value = Tr("status.scanningFound", combined.Count);
    }

    private const int FolderBatchSize = 64;
    private const int FolderBatchIntervalMs = 80;
    // Sibling fill after opening a single file can be heavier than a normal folder scan: use fewer, larger UI updates.
    private const int SiblingFillBatchSize = 512;
    private const int SiblingFillIntervalMs = 250;

    private static IReadOnlyList<MediaItem> EnumerateFolderBatched(
        string path,
        bool includeSubfolders,
        CancellationToken ct,
        Action<IReadOnlyList<MediaItem>>? onBatch,
        int batchSize = FolderBatchSize,
        int batchIntervalMs = FolderBatchIntervalMs)
    {
        const int maxItems = 20000;
        var items = new List<MediaItem>();
        var batch = new List<MediaItem>(batchSize);
        string folderName = Path.GetFileName(path);
        var pending = new Stack<string>();
        pending.Push(path);
        var sinceFlush = System.Diagnostics.Stopwatch.StartNew();
        void Flush()
        {
            if (batch.Count == 0) return;
            var copy = batch.ToArray();
            batch.Clear();
            onBatch?.Invoke(copy);
            sinceFlush.Restart();
        }
        while (pending.Count > 0 && items.Count < maxItems)
        {
            ct.ThrowIfCancellationRequested();
            string current = pending.Pop();
            try
            {
                foreach (var file in Directory.EnumerateFiles(current, "*", SearchOption.TopDirectoryOnly))
                {
                    if (items.Count >= maxItems) break;
                    ct.ThrowIfCancellationRequested();
                    var ext = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
                    if (!FormatCatalog.IsKnownExtension(ext)) continue;
                    try
                    {
                        var attrs = File.GetAttributes(file);
                        if ((attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        if ((attrs & FileAttributes.Directory) != 0) continue;
                        var item = MediaItem.FromPath(file, folderName);
                        items.Add(item);
                        batch.Add(item);
                        if (batch.Count >= batchSize || sinceFlush.ElapsedMilliseconds >= batchIntervalMs) Flush();
                    }
                    catch { }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { }
            if (!includeSubfolders || items.Count >= maxItems) continue;
            try
            {
                foreach (var sub in Directory.EnumerateDirectories(current, "*", SearchOption.TopDirectoryOnly))
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        var attrs = File.GetAttributes(sub);
                        if ((attrs & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
                        pending.Push(sub);
                    }
                    catch { }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { }
        }
        Flush();
        return items;
    }

    private Task LoadItemsAsync(IReadOnlyList<MediaItem> items, LibrarySource source, string title, string? folderPath, bool enterFirst, string? openFilePath = null)
    {
        CancelScan();
        CancelFolderFill();
        ResetForLibrary();
        Source.Value = source;
        FolderPath.Value = folderPath;
        FolderTitle.Value = title;
        SearchQuery.Value = "";
        IsBusy.Value = false;
        var sorted = SortEntries(items.Select(MediaEntry.Pending).ToArray(), Sort.Peek());
        Entries.Value = sorted;
        SelectedId.Value = "";
        StatusText.Value = sorted.Count == 0 ? Tr("status.listEmpty") : "";
        if (sorted.Count > 0)
        {
            if (!string.IsNullOrEmpty(openFilePath))
            {
                int target = IndexOfFilePath(sorted, openFilePath!);
                if (target >= 0) EnterViewer(target);
                else if (enterFirst) EnterViewer(0);
            }
            else if (enterFirst) EnterViewer(0);
        }
        return Task.CompletedTask;
    }

    // ------------------------------------------------------------------ library actions

    public void SetSearch(string? text) => SearchQuery.Value = text ?? "";

    public void ToggleTileSize()
    {
        int cur = TileSize.Value;
        TileSize.Value = cur switch { < 170 => 210, < 215 => 250, _ => 150 };
    }

    public void CycleSort()
    {
        var next = Sort.Value switch
        {
            FolderSort.DateNewest => FolderSort.Name,
            FolderSort.Name => FolderSort.SizeLargest,
            FolderSort.SizeLargest => FolderSort.Type,
            _ => FolderSort.DateNewest,
        };
        Sort.Value = next;
        Entries.Value = SortEntries(Entries.Peek(), next);
    }

    public string SortLabel(FolderSort sort) => sort switch
    {
        FolderSort.DateNewest => Tr("library.sort.date"),
        FolderSort.Name => Tr("library.sort.name"),
        FolderSort.SizeLargest => Tr("library.sort.size"),
        _ => Tr("library.sort.type"),
    };

    private static IReadOnlyList<MediaEntry> SortEntries(IReadOnlyList<MediaEntry> entries, FolderSort sort)
    {
        if (entries.Count <= 1) return entries;
        var copy = new MediaEntry[entries.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = entries[i];
        Array.Sort(copy, new EntrySortComparer(sort));
        return copy;
    }

    private static int CompareEntries(MediaEntry left, MediaEntry right, FolderSort sort)
    {
        var names = NaturalFileNameComparer.Instance;
        int result;
        switch (sort)
        {
            case FolderSort.SizeLargest:
                result = right.Item.SizeBytes.CompareTo(left.Item.SizeBytes);
                if (result != 0) return result;
                break;
            case FolderSort.Type:
                result = StringComparer.OrdinalIgnoreCase.Compare(left.Item.Extension, right.Item.Extension);
                if (result != 0) return result;
                break;
            case FolderSort.DateNewest:
                result = right.Item.ModifiedUtc.CompareTo(left.Item.ModifiedUtc);
                if (result != 0) return result;
                break;
        }
        result = names.Compare(left.Item.Name, right.Item.Name);
        if (result != 0) return result;
        result = names.Compare(left.Item.Location, right.Item.Location);
        if (result != 0) return result;
        return StringComparer.OrdinalIgnoreCase.Compare(left.Item.Id, right.Item.Id);
    }

    private sealed class EntrySortComparer(FolderSort sort) : IComparer<MediaEntry>
    {
        public int Compare(MediaEntry? x, MediaEntry? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x is null) return -1;
            if (y is null) return 1;
            return CompareEntries(x, y, sort);
        }
    }

    /// <summary>Merges newly discovered sibling entries into an already sorted list without re-sorting existing items.</summary>
    private static MediaEntry[] MergeSortedEntries(MediaEntry[] existing, IReadOnlyList<MediaEntry> incoming, FolderSort sort)
    {
        var merged = new MediaEntry[existing.Length + incoming.Count];
        int i = 0, j = 0, k = 0;
        while (i < existing.Length && j < incoming.Count)
        {
            merged[k++] = CompareEntries(existing[i], incoming[j], sort) <= 0 ? existing[i++] : incoming[j++];
        }
        while (i < existing.Length) merged[k++] = existing[i++];
        while (j < incoming.Count) merged[k++] = incoming[j++];
        return merged;
    }

    private static bool IsDesktopHost() => OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    private static StringComparison FilePathComparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static bool IsSameFilePath(string? left, string right) =>
        !string.IsNullOrEmpty(left) && string.Equals(left, right, FilePathComparison);

    private static int IndexOfFilePath(IReadOnlyList<MediaEntry> entries, string path)
    {
        for (int i = 0; i < entries.Count; i++)
            if (IsSameFilePath(entries[i].Item.FilePath, path)) return i;
        return -1;
    }

    public async Task OpenSingleFileAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        string fullPath = Path.GetFullPath(path);
        string? folder = Path.GetDirectoryName(fullPath);
        MediaItem target;
        try { target = MediaItem.FromPath(fullPath, string.IsNullOrEmpty(folder) ? null : Path.GetFileName(folder)); }
        catch { return; }
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            await LoadItemsAsync([target], LibrarySource.Picked, Tr("title.picked"), folder, enterFirst: true, openFilePath: fullPath);
            return;
        }

        // Show the requested image right away; scanning/inspecting sibling files happens in the background so
        // opening one file never waits for the whole folder (large folders, network shares, HEIC/TIFF etc.).
        CancelScan();
        CancelFolderFill();
        ResetForLibrary();
        string title = Path.GetFileName(folder);
        if (string.IsNullOrWhiteSpace(title)) title = folder;
        Source.Value = LibrarySource.Folder;
        FolderPath.Value = folder;
        FolderTitle.Value = title;
        SearchQuery.Value = "";
        IsBusy.Value = false;
        StatusText.Value = "";
        Entries.Value = [MediaEntry.Pending(target)];
        EnterViewer(0);

        bool includeSubfolders = IncludeSubfolders.Peek();
        var cts = new CancellationTokenSource();
        _folderFillCts = cts;
        int fillGen = _folderFillGen;
        var ct = cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                // Let the foreground target finish decoding first; directory enumeration on slow/network shares
                // should not compete with the image the user is waiting to see.
                while (Phase.Peek() == DocumentPhase.Loading && !ct.IsCancellationRequested)
                    await Task.Delay(25, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested) return;
                // Larger batches for background sibling fill keep per-update UI/filmstrip churn low while still
                // making neighbors available while the folder scan is still running.
                EnumerateFolderBatched(folder, includeSubfolders, ct,
                    batch => Post(() => MergeSiblingBatch(fillGen, batch, fullPath, cts, ct)),
                    SiblingFillBatchSize, SiblingFillIntervalMs);
                if (!ct.IsCancellationRequested) Post(() => CompleteSingleFileFolderFill(fillGen, cts, ct));
            }
            catch (OperationCanceledException) { }
            catch { }
        }, ct);
    }

    private void MergeSiblingBatch(int gen, IReadOnlyList<MediaItem> batch, string fallbackPath, CancellationTokenSource source, CancellationToken ct)
    {
        if (gen != _folderFillGen || ct.IsCancellationRequested) return;
        if (batch.Count == 0) return;
        var current = Entries.Peek();
        string? activeId = ActiveItem()?.Id;
        string? activePath = ActiveItem()?.FilePath;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < current.Count; i++) seen.Add(current[i].Item.Id);
        var incoming = new List<MediaEntry>(batch.Count);
        foreach (var item in batch)
        {
            if (seen.Add(item.Id)) incoming.Add(MediaEntry.Pending(item));
        }
        if (incoming.Count == 0) return;
        var sort = Sort.Peek();
        var sortedIncoming = SortEntries(incoming, sort);
        MediaEntry[] existing;
        if (current is MediaEntry[] array)
        {
            existing = array;
        }
        else
        {
            existing = new MediaEntry[current.Count];
            for (int i = 0; i < existing.Length; i++) existing[i] = current[i];
        }
        var sorted = MergeSortedEntries(existing, sortedIncoming, sort);
        Entries.Value = sorted;
        int activeIndex = -1;
        if (!string.IsNullOrEmpty(activePath)) activeIndex = IndexOfFilePath(sorted, activePath!);
        if (activeIndex < 0 && !string.IsNullOrEmpty(activeId))
        {
            for (int i = 0; i < sorted.Length; i++)
                if (string.Equals(sorted[i].Item.Id, activeId, StringComparison.Ordinal)) { activeIndex = i; break; }
        }
        if (activeIndex < 0 && (activeId is not null || activePath is not null))
            activeIndex = IndexOfFilePath(sorted, fallbackPath);
        if (Screen.Peek() == AppScreen.Viewer && activeIndex >= 0)
        {
            if (ActiveIndex.Peek() != activeIndex) ActiveIndex.Value = activeIndex;
            SelectedId.Value = sorted[activeIndex].Item.Id;
        }
        else if (Screen.Peek() == AppScreen.Viewer && activeIndex < 0)
        {
            int targetIndex = IndexOfFilePath(sorted, fallbackPath);
            if (targetIndex >= 0)
            {
                ActiveIndex.Value = targetIndex;
                SelectedId.Value = sorted[targetIndex].Item.Id;
            }
        }
    }

    private void CompleteSingleFileFolderFill(int gen, CancellationTokenSource source, CancellationToken ct)
    {
        if (gen != _folderFillGen || ct.IsCancellationRequested) return;
        if (ReferenceEquals(_folderFillCts, source))
        {
            _folderFillCts = null;
            source.Dispose();
        }
    }

    /// <summary>Cold-start entry: explicit path argument, or the user's Pictures folder when available.</summary>
    /// <summary>True when the platform file picker can pick a folder (false in most browsers).</summary>
    public static bool CanPickFolder(PlatformServices platform)
    {
        // AwAUI's browser StorageProvider reports All capabilities but OpenFolderAsync is a no-op;
        // the browser head instead registers a <input webkitdirectory> folder-upload picker.
        if (OperatingSystem.IsBrowser()) return BrowserFileBridge.SupportsFolderPick;
        try { return platform.Files.IsSupported && (platform.Files.Capabilities & FilePickerCapabilities.OpenFolder) != 0; }
        catch { return false; }
    }

    public async Task LoadInitialAsync(string? argument)
    {
        // The browser has no local file system to auto-scan; wait for the user to pick image files.
        if (OperatingSystem.IsBrowser()) return;
        try
        {
            if (!string.IsNullOrWhiteSpace(argument))
            {
                if (Directory.Exists(argument)) { await LoadFolderAsync(argument); return; }
                if (File.Exists(argument)) { await OpenSingleFileAsync(argument); return; }
            }
            var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (!string.IsNullOrWhiteSpace(pictures) && Directory.Exists(pictures))
            {
                await LoadFolderAsync(pictures);
                return;
            }
        }
        catch (Exception ex)
        {
            Toast(Tr("toast.startupFailed", Short(ex.Message, 80)));
        }
    }

    private IReadOnlyList<MediaItem> ResolveStoredItems(IReadOnlyList<string> keys)
    {
        var list = new List<MediaItem>();
        foreach (var key in keys)
        {
            if (File.Exists(key))
            {
                list.Add(MediaItem.FromPath(key));
            }
            else if (_sessionItems.TryGetValue(key, out var item))
            {
                list.Add(item);
            }
        }
        return list;
    }

    public async Task ShowFavoritesAsync()
    {
        var list = ResolveStoredItems(Favorites.Peek());
        await LoadItemsAsync(list, LibrarySource.Favorites, Tr("title.favorites"), null, false);
        if (list.Count == 0) Toast(Tr("toast.noFavorites"));
    }

    public async Task ShowRecentAsync()
    {
        var list = ResolveStoredItems(Recents.Peek());
        await LoadItemsAsync(list, LibrarySource.Recent, Tr("title.recent"), null, false);
    }

    public void GoLibrary()
    {
        CancelScan();
        ResetForLibrary();
    }

    // ------------------------------------------------------------------ settings / external apps / file associations

    public void OpenSettings()
    {
        CloseContextMenu();
        RefreshFileAssociations();
        bool separate = SettingsWindowService.TryOpen(this);
        SettingsInSeparateWindow.Value = separate;
        SettingsOpen.Value = true;
    }

    public void CloseSettings()
    {
        if (SettingsOpen.Peek()) SettingsOpen.Value = false;
        SettingsCloseRequested?.Invoke();
    }

    public void NotifySettingsClosed()
    {
        SettingsInSeparateWindow.Value = false;
        if (SettingsOpen.Peek()) SettingsOpen.Value = false;
    }

    public void SetIncludeSubfolders(bool value)
    {
        if (IncludeSubfolders.Peek() == value) return;
        IncludeSubfolders.Value = value;
        SaveSettings();
        if (OperatingSystem.IsBrowser()) return;
        string? folder = FolderPath.Peek();
        if (string.IsNullOrWhiteSpace(folder) || Source.Peek() != LibrarySource.Folder || !Directory.Exists(folder)) return;
        if (Screen.Peek() == AppScreen.Viewer)
        {
            string? activePath = ActiveItem()?.FilePath;
            _ = LoadFolderAsync(folder!, enterFirst: false, focusFilePath: activePath);
        }
        else if (Screen.Peek() == AppScreen.Library)
        {
            _ = LoadFolderAsync(folder!, enterFirst: false);
        }
    }

    /// <summary>Effective initial preview pixel cap: 0 = automatic platform default, otherwise configured MP.</summary>
    public long EffectivePreviewPixels => PreviewMaxMegapixels.Peek() > 0
        ? PreviewMaxMegapixels.Peek() * 1_000_000L
        : AppLimits.PreviewPixels;

    /// <summary>Full-detail pixel budget; never lower than the configured preview cap.</summary>
    public long EffectiveDisplayPixels => Math.Max(AppLimits.DisplayPixels, EffectivePreviewPixels);

    public void SetPreviewMaxMegapixels(int megapixels)
    {
        int normalized = megapixels <= 0 ? 0 : Math.Clamp(megapixels, 1, 64);
        if (PreviewMaxMegapixels.Peek() == normalized) return;
        PreviewMaxMegapixels.Value = normalized;
        SaveSettings();
        if (Screen.Peek() == AppScreen.Viewer && !IsSlideshowActive.Peek() &&
            Phase.Peek() is DocumentPhase.Ready or DocumentPhase.Error && ActiveItem() is not null)
            LoadActive();
    }

    public void RefreshFileAssociations()
    {
        if (!FileAssociationBridge.IsSupported)
        {
            AssociatedExtensions.Value = Array.Empty<string>();
            return;
        }
        try
        {
            var list = new List<string>();
            foreach (var raw in FileAssociationBridge.GetAssociated())
            {
                string ext = raw.Trim().TrimStart('.').ToLowerInvariant();
                if (ext.Length == 0 || !FormatCatalog.IsKnownExtension(ext)) continue;
                if (!list.Contains(ext, StringComparer.OrdinalIgnoreCase)) list.Add(ext);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            AssociatedExtensions.Value = list.ToArray();
        }
        catch
        {
            AssociatedExtensions.Value = Array.Empty<string>();
        }
    }

    public bool IsExtensionAssociated(string extension)
    {
        string ext = extension.Trim().TrimStart('.');
        foreach (var item in AssociatedExtensions.Peek())
            if (string.Equals(item, ext, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public void ToggleFileAssociation(string extension)
    {
        if (!FileAssociationBridge.IsSupported)
        {
            Toast(Tr("assoc.windowsOnly"));
            return;
        }
        string ext = extension.Trim().TrimStart('.').ToLowerInvariant();
        if (!FormatCatalog.IsKnownExtension(ext)) return;
        bool on = IsExtensionAssociated(ext);
        string? error = FileAssociationBridge.SetAssociated(ext, !on, Localization);
        if (!string.IsNullOrEmpty(error))
        {
            Toast(Tr("toast.associationFailed", Short(error!, 70)));
            return;
        }
        RefreshFileAssociations();
        Toast(!on ? Tr("toast.associationOn", ext) : Tr("toast.associationOff", ext));
    }

    public void ToggleFormatAssociation(string formatName, IReadOnlyList<string> extensions)
    {
        bool allOn = true;
        foreach (string raw in extensions)
        {
            string ext = raw.Trim().TrimStart('.').ToLowerInvariant();
            if (ext.Length == 0 || !IsExtensionAssociated(ext)) { allOn = false; break; }
        }
        SetFormatAssociation(formatName, extensions, !allOn);
    }

    public void SetFormatAssociation(string formatName, IReadOnlyList<string> extensions, bool associate)
    {
        if (!FileAssociationBridge.IsSupported)
        {
            Toast(Tr("assoc.windowsOnly"));
            return;
        }
        if (extensions.Count == 0) return;
        bool target = associate;
        int failures = 0;
        string? firstError = null;
        int changed = 0;
        foreach (string raw in extensions)
        {
            string ext = raw.Trim().TrimStart('.').ToLowerInvariant();
            if (ext.Length == 0 || !FormatCatalog.IsKnownExtension(ext)) continue;
            string? error = FileAssociationBridge.SetAssociated(ext, target, Localization);
            if (!string.IsNullOrEmpty(error))
            {
                failures++;
                firstError ??= error;
            }
            else changed++;
        }
        RefreshFileAssociations();
        if (failures > 0) Toast(Tr("toast.formatAssocFailed", formatName, Short(firstError ?? "", 60)));
        else if (changed > 0) Toast(target ? Tr("toast.formatAssocOn", formatName, changed) : Tr("toast.formatAssocOff", formatName));
    }

    public void SetAllFileAssociations(bool associate)
    {
        if (!FileAssociationBridge.IsSupported)
        {
            Toast(Tr("assoc.windowsOnly"));
            return;
        }
        int failures = 0;
        string? firstError = null;
        foreach (var raw in FormatCatalog.AllExtensions)
        {
            string ext = raw.Trim().TrimStart('.').ToLowerInvariant();
            if (ext.Length == 0) continue;
            string? error = FileAssociationBridge.SetAssociated(ext, associate, Localization);
            if (!string.IsNullOrEmpty(error))
            {
                failures++;
                firstError ??= error;
            }
        }
        RefreshFileAssociations();
        if (failures > 0)
            Toast(Tr("toast.someAssocFailed", failures, Short(firstError ?? "", 60)));
        else
            Toast(associate ? Tr("toast.allAssocOn", AssociatedExtensions.Peek().Count) : Tr("toast.allAssocOff"));
    }

    public void OpenDefaultAppsSettings()
    {
        string? error = FileAssociationBridge.OpenDefaultApps(Localization);
        if (!string.IsNullOrEmpty(error)) Toast(Tr("toast.openDefaultAppsFailed", Short(error!, 60)));
    }

    public bool AddExternalApp(string? name, string? executable, string? arguments)
    {
        string exe = (executable ?? "").Trim().Trim('"');
        if (exe.Length == 0)
        {
            Toast(Tr("toast.externalPathRequired"));
            return false;
        }
        try { exe = Environment.ExpandEnvironmentVariables(exe); }
        catch { }
        if ((Path.IsPathRooted(exe) || exe.Contains('/') || exe.Contains('\\')) && !File.Exists(exe))
        {
            Toast(Tr("toast.externalNotFound", Short(exe, 60)));
            return false;
        }
        string appName = (name ?? "").Trim();
        if (appName.Length == 0)
        {
            try { appName = Path.GetFileNameWithoutExtension(exe); } catch { appName = ""; }
        }
        if (appName.Length == 0) appName = Tr("external.defaultName");
        string args = (arguments ?? "").Trim();
        var list = new List<ExternalApp>(ExternalApps.Peek()) { new(appName, exe, args) };
        ExternalApps.Value = list.ToArray();
        SaveSettings();
        Toast(Tr("toast.externalAdded", Short(appName, 30)));
        return true;
    }

    public bool UpdateExternalApp(int index, string? name, string? executable, string? arguments)
    {
        var list = new List<ExternalApp>(ExternalApps.Peek());
        if (index < 0 || index >= list.Count) return false;
        string exe = (executable ?? "").Trim().Trim('"');
        if (exe.Length == 0)
        {
            Toast(Tr("toast.externalPathRequired"));
            return false;
        }
        try { exe = Environment.ExpandEnvironmentVariables(exe); }
        catch { }
        if ((Path.IsPathRooted(exe) || exe.Contains('/') || exe.Contains('\\')) && !File.Exists(exe))
        {
            Toast(Tr("toast.externalNotFound", Short(exe, 60)));
            return false;
        }
        string appName = (name ?? "").Trim();
        if (appName.Length == 0)
        {
            try { appName = Path.GetFileNameWithoutExtension(exe); } catch { appName = ""; }
        }
        if (appName.Length == 0) appName = Tr("external.defaultName");
        list[index] = new ExternalApp(appName, exe, (arguments ?? "").Trim());
        ExternalApps.Value = list.ToArray();
        SaveSettings();
        Toast(Tr("toast.externalUpdated", Short(appName, 30)));
        return true;
    }

    public void RemoveExternalApp(int index)
    {
        var list = new List<ExternalApp>(ExternalApps.Peek());
        if (index < 0 || index >= list.Count) return;
        var removed = list[index];
        list.RemoveAt(index);
        ExternalApps.Value = list.ToArray();
        SaveSettings();
        Toast(Tr("toast.externalRemoved", Short(removed.Name, 30)));
    }

    public void OpenWithExternalApp(ExternalApp app, MediaItem? item = null)
    {
        item ??= ActiveItem();
        if (item is null) return;
        if (string.IsNullOrWhiteSpace(item.FilePath) || !File.Exists(item.FilePath))
        {
            Toast(Tr("toast.externalNoLocalPath"));
            return;
        }
        string? error = ExternalAppBridge.Launch(app, item.FilePath, Localization);
        if (!string.IsNullOrEmpty(error)) Toast(error);
    }

    // ------------------------------------------------------------------ pickers / Android SAF

    private FilePickerFileType BuildImageFilter()
    {
        var filter = new FilePickerFileType(Tr("picker.images"));
        filter.MimeTypes.Add("image/*");
        foreach (var ext in FormatCatalog.AllExtensions) filter.Patterns.Add("*." + ext);
        return filter;
    }

    private async Task OpenBrowserFolderAsync()
    {
        if (BrowserFileBridge.PickFolderAsync is not { } pick)
        {
            return;
        }
        try
        {
            var picked = await pick().ConfigureAwait(false);
            if (picked is null) return;
            var folderTitle = string.IsNullOrWhiteSpace(picked.FolderName) ? Tr("title.folderFallback") : picked.FolderName;
            var items = BuildBrowserItems(picked, folderTitle);
            Post(() => _ = LoadItemsAsync(items, LibrarySource.Folder, folderTitle, null, enterFirst: true));
        }
        catch (Exception ex)
        {
            Toast(Tr("toast.openFolderFailed", Short(ex.Message, 80)));
        }
    }

    private IReadOnlyList<MediaItem> BuildBrowserItems(BrowserFolderPick picked, string title)
    {
        bool includeSubfolders = IncludeSubfolders.Peek();
        var items = new List<MediaItem>();
        foreach (var file in picked.Files)
        {
            var ext = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
            if (!FormatCatalog.IsKnownExtension(ext)) continue;
            if (!includeSubfolders && file.SubfolderDepth > 0) continue;
            string relative = file.RelativePath.Replace('\\', '/');
            items.Add(new MediaItem
            {
                Id = "folder:" + title + "/" + relative,
                Name = file.Name,
                Location = file.RelativePath,
                FilePath = null,
                Extension = ext,
                SizeBytes = Math.Max(0, file.SizeBytes),
                ModifiedUtc = file.ModifiedUtc,
                FolderName = title,
                OpenReadAsync = file.OpenReadAsync,
                CanDelete = false,
            });
        }
        return items;
    }

    public async Task OpenFolderPickerAsync(PlatformServices platform)
    {
        if (OperatingSystem.IsBrowser())
        {
            if (BrowserFileBridge.SupportsFolderPick)
            {
                await OpenBrowserFolderAsync().ConfigureAwait(false);
                return;
            }
            await OpenFilesPickerAsync(platform).ConfigureAwait(false);
            return;
        }
        if (!CanPickFolder(platform))
        {
            await OpenFilesPickerAsync(platform).ConfigureAwait(false);
            return;
        }
        try
        {
            var options = new FilePickerOptions { Title = Tr("picker.openFolderTitle") };
            var result = await platform.Files.PickFolderAsync(options).ConfigureAwait(false);
            if (result.Status == PickerStatus.Cancelled) return;
            if (result.IsOk && result.Value is { } folder)
            {
                var path = folder.Path;
                if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                {
                    Post(() => _ = LoadFolderAsync(path, enterFirst: true));
                    return;
                }
                // SAF tree folder (Android): enumerate through the platform storage abstraction.
                var picked = new List<MediaItem>();
                await CollectStorageFolderAsync(folder, picked, IncludeSubfolders.Peek(), 0, CancellationToken.None).ConfigureAwait(false);
                string folderTitle = string.IsNullOrWhiteSpace(folder.Name) ? Tr("title.folderFallback") : folder.Name;
                Post(() => _ = LoadItemsAsync(picked, LibrarySource.Picked, folderTitle, null, enterFirst: true));
                return;
            }
            if (result.Status == PickerStatus.Unsupported)
            {
                // Browser / restricted platforms: transparently fall back to picking individual image files.
                await OpenFilesPickerAsync(platform).ConfigureAwait(false);
                return;
            }
            if (result.Status == PickerStatus.Failed) Toast(Tr("toast.openFolderFailed", Short(result.Error?.Message ?? "", 80)));
        }
        catch (Exception ex)
        {
            Toast(Tr("toast.openFolderFailed", Short(ex.Message, 80)));
        }
    }

    public async Task OpenFilesPickerAsync(PlatformServices platform)
    {
        try
        {
            var options = new FilePickerOptions { Title = Tr("picker.chooseImagesTitle"), AllowMultiple = true };
            options.FileTypes.Add(BuildImageFilter());
            var result = await platform.Files.PickFilesAsync(options).ConfigureAwait(false);
            if (result.Status == PickerStatus.Cancelled) return;
            if (!result.IsOk || result.Value is null || result.Value.Count == 0)
            {
                if (result.Status == PickerStatus.Unsupported) Toast(Tr("toast.pickerUnsupported"));
                else if (result.Status == PickerStatus.Failed) Toast(Tr("toast.chooseImagesFailed", Short(result.Error?.Message ?? "", 80)));
                return;
            }
            if (result.Value.Count == 1 && IsDesktopHost() && !string.IsNullOrWhiteSpace(result.Value[0].Path) && File.Exists(result.Value[0].Path))
            {
                await OpenSingleFileAsync(result.Value[0].Path).ConfigureAwait(false);
                return;
            }
            var items = new List<MediaItem>();
            foreach (var file in result.Value)
            {
                var ext = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
                if (ext.Length > 0 && !FormatCatalog.IsKnownExtension(ext))
                {
                    // Still accept it: content sniffing is authoritative for picked files.
                }
                items.Add(await CreatePickedItemAsync(file).ConfigureAwait(false));
            }
            Post(() => _ = LoadItemsAsync(items, LibrarySource.Picked, Tr("title.picked"), null, enterFirst: true));
        }
        catch (Exception ex)
        {
            Toast(Tr("toast.chooseImagesFailed", Short(ex.Message, 80)));
        }
    }

    private async Task CollectStorageFolderAsync(StorageFolder folder, List<MediaItem> picked, bool includeSubfolders, int depth, CancellationToken ct)
    {
        if (depth > 32 || picked.Count >= 20000) return;
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<StorageFile> files;
        try { files = await folder.GetFilesAsync().ConfigureAwait(false); }
        catch { files = Array.Empty<StorageFile>(); }
        foreach (var file in files)
        {
            if (picked.Count >= 20000) break;
            ct.ThrowIfCancellationRequested();
            var ext = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
            if (!FormatCatalog.IsKnownExtension(ext)) continue;
            try { picked.Add(await CreatePickedItemAsync(file).ConfigureAwait(false)); }
            catch { }
        }
        if (!includeSubfolders || picked.Count >= 20000) return;
        IReadOnlyList<StorageFolder> children;
        try { children = await folder.GetFoldersAsync().ConfigureAwait(false); }
        catch { return; }
        foreach (var child in children)
        {
            if (picked.Count >= 20000) break;
            await CollectStorageFolderAsync(child, picked, true, depth + 1, ct).ConfigureAwait(false);
        }
    }

    private async Task<MediaItem> CreatePickedItemAsync(StorageFile file)
    {
        long size = 0;
        try { size = await file.GetSizeAsync().ConfigureAwait(false); } catch { size = 0; }
        var name = string.IsNullOrWhiteSpace(file.Name) ? Tr("item.unnamedImage") : file.Name;
        var ext = Path.GetExtension(name).TrimStart('.').ToLowerInvariant();
        var path = file.Path ?? "";
        bool realFile = false;
        DateTime modified = DateTime.UtcNow;
        try
        {
            realFile = !string.IsNullOrWhiteSpace(path) && File.Exists(path);
            if (realFile)
            {
                if (size <= 0) size = new FileInfo(path).Length;
                modified = File.GetLastWriteTimeUtc(path);
            }
        }
        catch { realFile = false; }
        var id = realFile ? path : "picked:" + Guid.NewGuid().ToString("N");
        return new MediaItem
        {
            Id = id,
            Name = name,
            Location = realFile ? path : (string.IsNullOrWhiteSpace(path) ? name : path),
            FilePath = realFile ? path : null,
            Extension = ext,
            SizeBytes = Math.Max(0, size),
            ModifiedUtc = modified,
            FolderName = Tr("title.picked"),
            OpenReadAsync = async _ => await file.OpenReadAsync().ConfigureAwait(false),
            CanDelete = false,
        };
    }

    // ------------------------------------------------------------------ viewer actions

    public void EnterViewer(int index)
    {
        var entries = Entries.Peek();
        if (index < 0 || index >= entries.Count) return;
        CancelScan();
        ActiveIndex.Value = index;
        SelectedId.Value = entries[index].Item.Id;
        SidebarOpen.Value = false;
        InfoOpen.Value = PicasaApplication.AutoOpenInfo;
        Screen.Value = AppScreen.Viewer;
        _ = SelectIndexAsync(index, force: true);
    }

    public void SelectFromGrid(string id)
    {
        SelectedId.Value = id;
    }

    public Task SelectIndexAsync(int index, bool force = false)
    {
        var entries = Entries.Peek();
        if (index < 0 || index >= entries.Count) return Task.CompletedTask;
        if (!force && index == ActiveIndex.Peek() && Screen.Peek() == AppScreen.Viewer && Phase.Peek() is DocumentPhase.Ready or DocumentPhase.Loading)
            return Task.CompletedTask;
        int previous = ActiveIndex.Peek();
        if (Screen.Peek() == AppScreen.Viewer)
            Stage.BeginSwitch(index > previous ? 1 : index < previous ? -1 : 0);
        ActiveIndex.Value = index;
        _slideshowDue = TimeSpan.MinValue;
        LoadActive();
        return Task.CompletedTask;
    }

    public void Next() => _ = SelectIndexAsync(ActiveIndex.Peek() + 1, true);
    public void Previous() => _ = SelectIndexAsync(ActiveIndex.Peek() - 1, true);

    public void GoFirst() => _ = SelectIndexAsync(0, true);
    public void GoLast() => _ = SelectIndexAsync(Entries.Peek().Count - 1, true);

    public void RetryActive() => LoadActive();

    public void ToggleFavoriteCurrent()
    {
        var item = ActiveItem();
        if (item is not null) ToggleFavorite(item);
    }

    public void ToggleInfo()
    {
        bool next = !InfoOpen.Peek();
        InfoOpen.Value = next;
        if (next) EnsureActiveMetadata();
    }

    public void SetInfoOpen(bool open)
    {
        if (InfoOpen.Peek() != open) InfoOpen.Value = open;
        if (open) EnsureActiveMetadata();
    }

    /// <summary>EXIF/ICC/XMP parsing is off the image-open critical path; load it only when the info panel opens.</summary>
    private void EnsureActiveMetadata()
    {
        if (Screen.Peek() != AppScreen.Viewer || Phase.Peek() != DocumentPhase.Ready) return;
        var item = ActiveItem();
        if (item is null) return;
        StartActiveMetadataLoad(_docGen, item);
    }

    private void StartActiveMetadataLoad(int docGen, MediaItem item)
    {
        if (docGen != _docGen || _metadataItemId == item.Id) return;
        _metadataItemId = item.Id;
        try { _metaCts?.Cancel(); } catch { }
        _metaCts?.Dispose();
        var cts = new CancellationTokenSource();
        _metaCts = cts;
        var ct = cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                var scan = await _codec.InspectAsync(item, readMetadata: true, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested || !scan.IsOk || scan.Header is null) return;
                Post(() =>
                {
                    if (docGen != _docGen || ct.IsCancellationRequested) return;
                    ActiveHeader.Value = scan.Header;
                    ActiveExif.Value = scan.Exif;
                });
            }
            catch (OperationCanceledException) { }
            catch { }
        }, ct);
    }

    public MediaItem? ActiveItem()
    {
        var e = Entries.Peek();
        int i = ActiveIndex.Peek();
        return i >= 0 && i < e.Count ? e[i].Item : null;
    }

    public void LoadActive()
    {
        var entries = Entries.Peek();
        int index = ActiveIndex.Peek();
        if (index < 0 || index >= entries.Count) return;
        var item = entries[index].Item;
        _slideshowDue = TimeSpan.MinValue;
        StopDocumentWork();
        int gen = ++_docGen;
        _previewTierUpgraded = false;
        var cts = new CancellationTokenSource();
        _docCts = cts;
        var ct = cts.Token;
        SetPhase(DocumentPhase.Loading);
        DocumentError.Value = "";
        FrameNote.Value = "";
        CurrentFrameIndex.Value = 0;
        ActiveHeader.Value = entries[index].Header;
        ActiveExif.Value = entries[index].Exif;
        TrackRecent(item);

        // Do not flash a thumbnail placeholder here: while switching, StageController keeps the outgoing image on
        // screen until the new decode finishes; on first open the stage shows its loading state and then the fitted image.
        Stage.SetEmpty();
        long previewBudget = Stage.PreviewDecodeBudget(EffectivePreviewPixels);

        _ = Task.Run(async () =>
        {
            DecodedFirstFrame? first = null;
            try
            {
                // One decoder open: build header + decode frame 0 together. EXIF/ICC metadata is deferred until
                // the info panel is actually opened (or loaded in the background after the image is visible).
                // Serialize foreground decodes so rapid preview switching never stacks multiple full decode buffers.
                await _docDecodeGate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    first = await _codec.DecodeFirstFrameWithInfoAsync(item, previewBudget, false, false, ct).ConfigureAwait(false);
                }
                finally
                {
                    _docDecodeGate.Release();
                }
                ct.ThrowIfCancellationRequested();
                var frameResult = first;
                first = null;
                var previewCommitted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Post(() =>
                {
                    if (gen != _docGen || ct.IsCancellationRequested)
                    {
                        frameResult.Decode.DisposeAll();
                        previewCommitted.TrySetResult(false);
                        return;
                    }
                    var header = frameResult.Header;
                    var decoded = frameResult.Decode;
                    ActiveHeader.Value = header;
                    ActiveExif.Value = frameResult.Exif;
                    FrameNote.Value = BuildDecodeNote(decoded, upgraded: false);
                    bool canUpgrade = CanUpgrade(decoded);
                    double fraction = decoded.SourceWidth > 0 ? (double)decoded.Width / decoded.SourceWidth : 1.0;
                    Stage.SetImage(decoded.Bitmap, decoded.Width, decoded.Height, placeholder: false, preserveView: false, ownsBitmap: true, canUpgradeDetail: canUpgrade, decodedFraction: fraction, levels: decoded.Levels);
                    SetPhase(DocumentPhase.Ready);
                    CurrentFrameIndex.Value = 0;
                    UpdateEntryInspection(item.Id, new MediaEntry(item, header, frameResult.Exif, null), onlyIfUninspected: false);
                    if (header.FrameKind == FrameKind.Animation && header.FrameCount > 1) StartAnimation(gen, item);
                    else IsAnimationPlaying.Value = false;
                    if (InfoOpen.Peek()) StartActiveMetadataLoad(gen, item);
                    previewCommitted.TrySetResult(true);
                });
                if (!await previewCommitted.Task.WaitAsync(ct).ConfigureAwait(false)) return;

                // Rapid preview often advances before the pyramid is needed. Defer building display levels briefly
                // (cancelled immediately on switch) so skipped images never allocate the snapshot + dense levels.
                await Task.Delay(PyramidDelayMs, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                var displayedBitmap = frameResult.Decode.Bitmap;
                if (frameResult.Header.FrameKind == FrameKind.Animation ||
                    Math.Max(displayedBitmap.Width, displayedBitmap.Height) <= 64)
                    return;

                // Clone the displayed bitmap on the UI thread only after the image has settled, so the background
                // pyramid builder can never race with the stage retiring/disposing the displayed source bitmap.
                var cloneReady = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
                Post(() =>
                {
                    if (gen != _docGen || ct.IsCancellationRequested || !ReferenceEquals(Stage.Bitmap, displayedBitmap))
                    {
                        cloneReady.TrySetResult(null);
                        return;
                    }
                    Bitmap? snapshot = null;
                    try { snapshot = ImageCodecService.CloneBitmapForDisplayLevels(displayedBitmap); }
                    catch { snapshot = null; }
                    if (snapshot is not null && (gen != _docGen || ct.IsCancellationRequested))
                    {
                        try { snapshot.Dispose(); } catch { }
                        snapshot = null;
                    }
                    cloneReady.TrySetResult(snapshot);
                });
                Bitmap? pyramidSource;
                try
                {
                    pyramidSource = await cloneReady.Task.WaitAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // The queued UI clone may still complete after cancellation; make sure its bitmap is released.
                    _ = cloneReady.Task.ContinueWith(static t =>
                    {
                        if (t.Status == TaskStatus.RanToCompletion && t.Result is { } bmp)
                        {
                            try { bmp.Dispose(); } catch { }
                        }
                    }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                    throw;
                }
                if (pyramidSource is null) return;

                IReadOnlyList<Bitmap>? levels = null;
                try
                {
                    ct.ThrowIfCancellationRequested();
                    levels = ImageCodecService.BuildDisplayLevels(pyramidSource, ct);
                }
                catch (OperationCanceledException) { }
                catch { levels = null; }
                finally { pyramidSource.Dispose(); }
                if (levels is { Count: > 0 })
                {
                    if (ct.IsCancellationRequested)
                    {
                        foreach (var level in levels) { try { level.Dispose(); } catch { } }
                    }
                    else
                    {
                        var builtLevels = levels;
                        Post(() =>
                        {
                            if (gen != _docGen || ct.IsCancellationRequested)
                            {
                                foreach (var level in builtLevels) { try { level.Dispose(); } catch { } }
                                return;
                            }
                            Stage.AttachDisplayLevels(displayedBitmap, builtLevels);
                        });
                    }
                }
            }
            catch (OperationCanceledException)
            {
                first?.Decode.DisposeAll();
            }
            catch (Exception ex)
            {
                first?.Decode.DisposeAll();
                Post(() =>
                {
                    if (gen != _docGen || ct.IsCancellationRequested) return;
                    string error = FriendlyError(item, ex);
                    SetPhase(DocumentPhase.Error);
                    DocumentError.Value = error;
                    IsAnimationPlaying.Value = false;
                    UpdateEntryInspection(item.Id, new MediaEntry(item, null, ExifInfo.Empty, error), onlyIfUninspected: false);
                    Stage.SetEmpty(Stage.Bitmap);
                });
            }
        }, ct);
    }

    /// <summary>True when the source has more pixels than the decoded preview and fits the full-detail budget.</summary>
    private bool CanUpgrade(BitmapDecodeResult preview)
    {
        long sourcePixels = (long)preview.SourceWidth * preview.SourceHeight;
        long decodedPixels = (long)preview.Width * preview.Height;
        return preview.WasDownscaled && decodedPixels < sourcePixels && sourcePixels <= EffectiveDisplayPixels;
    }

    private string BuildDecodeNote(BitmapDecodeResult result, bool upgraded)
    {
        var parts = new List<string>();
        if (result.WasDownscaled)
        {
            if (CanUpgrade(result)) parts.Add(Tr("note.preview", result.Width, result.Height));
            else if (upgraded) parts.Add(Tr("note.upgraded", result.Width, result.Height));
            else parts.Add(Tr("note.downscaled", result.Width, result.Height));
        }
        if (result.ToneMapped) parts.Add(Tr("note.toneMapped"));
        return string.Join(" · ", parts);
    }

    private void OnDetailRequested()
    {
        _ = UpgradeResolutionAsync();
    }

    /// <summary>Re-decodes the current still/page at full detail when zooming past the preview bitmap's native resolution.</summary>
    private async Task UpgradeResolutionAsync()
    {
        var entries = Entries.Peek();
        int index = ActiveIndex.Peek();
        if (index < 0 || index >= entries.Count || Phase.Peek() != DocumentPhase.Ready || _upgradeInFlight) return;
        var header = ActiveHeader.Peek();
        if (header is null || header.FrameKind == FrameKind.Animation || header.FrameKind == FrameKind.IconSizes) return;
        var item = entries[index].Item;
        int docGen = _docGen;
        int frame = header.FrameKind == FrameKind.Pages ? Math.Clamp(CurrentFrameIndex.Peek(), 0, Math.Max(0, header.FrameCount - 1)) : 0;
        _upgradeInFlight = true;
        try { _upgradeCts?.Cancel(); } catch { }
        _upgradeCts?.Dispose();
        var cts = new CancellationTokenSource();
        _upgradeCts = cts;
        var ct = cts.Token;

        BitmapDecodeResult? result = null;
        try
        {
            // On high-DPI displays the fit-to-window view can be larger than the fast startup preview. Upgrade to
            // the viewport-sized preview tier first instead of jumping straight to a full 24 MP decode; full detail
            // remains available on a second request when the user actually zooms beyond that tier.
            long fullBudget = EffectiveDisplayPixels;
            long previewBudget = Stage.PreviewDecodeBudget(EffectivePreviewPixels);
            long currentPixels = (long)Stage.ImageWidth * Stage.ImageHeight;
            bool intermediate = !_previewTierUpgraded && currentPixels < previewBudget && previewBudget < fullBudget;
            long decodeBudget = intermediate ? previewBudget : fullBudget;
            if (intermediate) _previewTierUpgraded = true;
            await _docDecodeGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                result = await Task.Run(() => _codec.DecodeFrameToBitmapAsync(item, frame, decodeBudget, ct), ct).ConfigureAwait(false);
            }
            finally
            {
                _docDecodeGate.Release();
            }
            var upgraded = result;
            result = null;
            Post(() =>
            {
                _upgradeInFlight = false;
                if (docGen != _docGen || ct.IsCancellationRequested || Phase.Peek() != DocumentPhase.Ready)
                {
                    upgraded.DisposeAll();
                    return;
                }
                // Skip a redundant decode that did not add pixels or enable HDR tone mapping.
                if (upgraded.Width * (long)upgraded.Height <= (long)Stage.ImageWidth * Stage.ImageHeight && !upgraded.ToneMapped)
                {
                    upgraded.DisposeAll();
                    return;
                }
                FrameNote.Value = BuildDecodeNote(upgraded, upgraded: true);
                double fraction = upgraded.SourceWidth > 0 ? (double)upgraded.Width / upgraded.SourceWidth : 1.0;
                Stage.SetImage(upgraded.Bitmap, upgraded.Width, upgraded.Height, placeholder: false, preserveView: true, ownsBitmap: true, canUpgradeDetail: CanUpgrade(upgraded), decodedFraction: fraction, reusePreviousAsLevels: true);
            });
        }
        catch (OperationCanceledException)
        {
            result?.DisposeAll();
            _upgradeInFlight = false;
        }
        catch
        {
            result?.DisposeAll();
            _upgradeInFlight = false;
        }
    }

    private string FriendlyError(MediaItem item, Exception ex)
    {
        if (ex is NotSupportedException or PlatformNotSupportedException)
        {
            if (FormatCatalog.IdFromExtension(item.Extension) == "heif" || item.Extension is "heic" or "heif")
                return CodecBootstrapper.HeifAvailable ? Tr("codec.error.heifVariant") : Tr("codec.error.heifDisabled");
            return Tr("codec.error.unsupportedFormat");
        }
        if (ex is InvalidDataException) return Tr("codec.error.corruptWithDetail", Short(ex.Message, 140));
        if (ex is FileNotFoundException or DirectoryNotFoundException) return Tr("error.fileMoved");
        if (ex is UnauthorizedAccessException) return Tr("error.noReadPermission");
        if (ex is IOException) return Tr("codec.error.readFailed", Short(ex.Message, 100));
        if (ex is OutOfMemoryException) return Tr("codec.error.outOfMemory");
        return Tr("codec.error.openFailed", Short(ex.Message, 120));
    }

    private void StartAnimation(int docGen, MediaItem item)
    {
        try { _animCts?.Cancel(); } catch { }
        _animCts?.Dispose();
        var cts = new CancellationTokenSource();
        _animCts = cts;
        var ct = cts.Token;
        int agen = ++_animGen;
        IsAnimationPlaying.Value = true;
        _ = Task.Run(async () =>
        {
            try
            {
                await _codec.PlayAnimationAsync(item, AppLimits.AnimationPixels, frame =>
                {
                    var bmp = frame.Image;
                    if (ct.IsCancellationRequested) { bmp.Dispose(); return; }
                    Post(() =>
                    {
                        if (agen != _animGen || docGen != _docGen || ct.IsCancellationRequested)
                        {
                            bmp.Dispose();
                            return;
                        }
                        Stage.SetAnimationFrame(bmp, bmp.Width, bmp.Height, ownsBitmap: true);
                        CurrentFrameIndex.Value = frame.Index;
                    });
                }, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Post(() =>
                {
                    if (agen != _animGen || docGen != _docGen) return;
                    IsAnimationPlaying.Value = false;
                    Toast(Tr("toast.animationInterrupted", Short(ex.Message, 80)));
                });
            }
        }, ct);
    }

    public void ToggleAnimationPlayback()
    {
        var header = ActiveHeader.Peek();
        if (header is null || header.FrameKind != FrameKind.Animation || header.FrameCount <= 1) return;
        if (IsAnimationPlaying.Peek())
        {
            try { _animCts?.Cancel(); } catch { }
            _animGen++;
            IsAnimationPlaying.Value = false;
        }
        else
        {
            StartAnimation(_docGen, ActiveEntryItem());
        }
    }

    private MediaItem ActiveEntryItem()
    {
        var e = Entries.Peek();
        int i = ActiveIndex.Peek();
        return e[Math.Clamp(i, 0, e.Count - 1)].Item;
    }

    public void ChangeFrame(int delta)
    {
        var header = ActiveHeader.Peek();
        if (header is null || header.FrameCount <= 1 || header.FrameKind == FrameKind.Animation) return;
        int current = CurrentFrameIndex.Peek();
        int next = Math.Clamp(current + delta, 0, header.FrameCount - 1);
        if (next == current) return;
        CurrentFrameIndex.Value = next;
        try { _frameCts?.Cancel(); } catch { }
        _frameCts?.Dispose();
        var cts = new CancellationTokenSource();
        _frameCts = cts;
        var ct = cts.Token;
        int fgen = ++_frameGen;
        int docGen = _docGen;
        _previewTierUpgraded = false;
        var item = ActiveEntryItem();
        long previewBudget = EffectivePreviewPixels;
        SetPhase(DocumentPhase.Loading);
        DocumentError.Value = "";
        _ = Task.Run(async () =>
        {
            BitmapDecodeResult? decoded = null;
            try
            {
                await _docDecodeGate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    decoded = await _codec.DecodeFrameToBitmapAsync(item, next, previewBudget, ct, buildDisplayLevels: true).ConfigureAwait(false);
                }
                finally
                {
                    _docDecodeGate.Release();
                }
                var loaded = decoded;
                Post(() =>
                {
                    if (fgen != _frameGen || docGen != _docGen || ct.IsCancellationRequested)
                    {
                        loaded.DisposeAll();
                        return;
                    }
                    FrameNote.Value = BuildDecodeNote(loaded, upgraded: false);
                    double fraction = loaded.SourceWidth > 0 ? (double)loaded.Width / loaded.SourceWidth : 1.0;
                    Stage.SetImage(loaded.Bitmap, loaded.Width, loaded.Height, placeholder: false, preserveView: header.FrameKind != FrameKind.IconSizes, ownsBitmap: true, canUpgradeDetail: CanUpgrade(loaded), decodedFraction: fraction, levels: loaded.Levels);
                    SetPhase(DocumentPhase.Ready);
                });
            }
            catch (OperationCanceledException) { decoded?.DisposeAll(); }
            catch (Exception ex)
            {
                decoded?.DisposeAll();
                Post(() =>
                {
                    if (fgen != _frameGen || docGen != _docGen) return;
                    SetPhase(DocumentPhase.Error);
                    DocumentError.Value = FriendlyError(item, ex);
                });
            }
        }, ct);
    }

    // ------------------------------------------------------------------ context menu / item actions

    public int FindEntryIndex(string? id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        var entries = Entries.Peek();
        for (int i = 0; i < entries.Count; i++)
            if (string.Equals(entries[i].Item.Id, id, StringComparison.Ordinal)) return i;
        return -1;
    }

    public MediaItem? SelectedItem()
    {
        int idx = FindEntryIndex(SelectedId.Peek());
        return idx >= 0 ? Entries.Peek()[idx].Item : null;
    }

    public void OpenContextMenu(ContextMenuKind kind, MediaItem? item, float x, float y)
    {
        if (kind == ContextMenuKind.Item && item is null) kind = Screen.Peek() == AppScreen.Viewer ? ContextMenuKind.ViewerBackground : ContextMenuKind.LibraryBackground;
        if (kind == ContextMenuKind.Item && item is not null && Screen.Peek() == AppScreen.Library)
            SelectedId.Value = item.Id;
        ContextMenu.Value = new ContextMenuRequest(kind, item, x, y, ++_contextSeq);
    }

    public void CloseContextMenu()
    {
        if (ContextMenu.Peek() is not null) ContextMenu.Value = null;
    }

    public bool CanRecycleItem(MediaItem? item) =>
        item is not null && RecycleBin.IsDesktopFileSystem && !string.IsNullOrWhiteSpace(item.FilePath);

    /// <summary>Copies the decoded image pixels to the system clipboard. All clipboard calls happen on the UI thread.</summary>
    public void CopyImageAsync(PlatformServices platform, MediaItem? item = null)
    {
        item ??= Screen.Peek() == AppScreen.Viewer ? ActiveItem() : SelectedItem();
        if (item is null) { Toast(Tr("toast.noCopyableImage")); return; }
        var clipboard = platform.Clipboard;
        bool supportsImage = clipboard.IsSupported && (clipboard.SupportedFormats & ClipboardFormats.Image) != 0;
        if (!supportsImage)
        {
            if (clipboard.IsSupported && (clipboard.SupportedFormats & ClipboardFormats.Text) != 0 && !string.IsNullOrWhiteSpace(item.FilePath))
                StartTextClipboardCopy(platform, item.FilePath!, Tr("toast.copyImageUnsupportedPathCopied"));
            else
                Toast(Tr("toast.copyImageUnsupported"));
            return;
        }

        var active = ActiveItem();
        if (Screen.Peek() == AppScreen.Viewer && active is not null && active.Id == item.Id
            && Phase.Peek() == DocumentPhase.Ready && Stage.Bitmap is { } stageBmp && !Stage.IsPlaceholder)
        {
            Bitmap? snapshot = null;
            try
            {
                var rgba = stageBmp.ToRgbaUnpremultiplied();
                snapshot = Bitmap.FromRgbaUnpremultiplied(rgba, new PixelSize(stageBmp.Width, stageBmp.Height));
            }
            catch { snapshot = null; }
            if (snapshot is null) { Toast(Tr("toast.copyImageFailed")); return; }
            var snap = snapshot;
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            BeginClipboardImageWrite(platform, snap, () => snap.Dispose(), tcs);
            return;
        }

        var target = item;
        long displayBudget = EffectiveDisplayPixels;
        _ = Task.Run(async () =>
        {
            BitmapDecodeResult? decoded = null;
            try
            {
                decoded = await _codec.DecodeFrameToBitmapAsync(target, 0, displayBudget, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                decoded?.DisposeAll();
                decoded = null;
            }
            var result = decoded;
            Post(() =>
            {
                if (result is null) { Toast(Tr("toast.cannotReadImage")); return; }
                BeginClipboardImageWrite(platform, result.Bitmap, () => result.DisposeAll(), null);
            });
        });
    }

    private void BeginClipboardImageWrite(PlatformServices platform, Bitmap bitmap, Action cleanup, TaskCompletionSource<bool>? tcs)
    {
        Task<bool> task;
        try { task = platform.Clipboard.SetImageAsync(bitmap); }
        catch { task = Task.FromResult(false); }
        _ = CompleteClipboardTaskAsync(task, cleanup, Tr("toast.imageCopied"), Tr("toast.copyImageUnavailable"), tcs);
    }

    private async Task CompleteClipboardTaskAsync(Task<bool> task, Action? cleanup, string okText, string failText, TaskCompletionSource<bool>? tcs = null)
    {
        bool ok = false;
        try { ok = await task.ConfigureAwait(false); }
        catch { ok = false; }
        Post(() =>
        {
            try { cleanup?.Invoke(); } catch { }
            Toast(ok ? okText : failText);
            tcs?.TrySetResult(ok);
        });
    }

    private void StartTextClipboardCopy(PlatformServices platform, string text, string okText)
    {
        Task<bool> task;
        try { task = platform.Clipboard.SetTextAsync(text); }
        catch { task = Task.FromResult(false); }
        _ = CompleteClipboardTaskAsync(task, null, okText, Tr("toast.copyFailedUnavailable"));
    }

    /// <summary>Copies the real file to the clipboard file list when supported, otherwise copies its path as text.</summary>
    public void CopyFileAsync(PlatformServices platform, MediaItem? item = null)
    {
        item ??= Screen.Peek() == AppScreen.Viewer ? ActiveItem() : SelectedItem();
        string? path = item?.FilePath;
        if (string.IsNullOrWhiteSpace(path)) { Toast(Tr("toast.noLocalPathForCopy")); return; }
        var clipboard = platform.Clipboard;
        if (!clipboard.IsSupported) { Toast(Tr("toast.clipboardUnsupported")); return; }
        bool canFiles = (clipboard.SupportedFormats & ClipboardFormats.Files) != 0;
        bool canText = (clipboard.SupportedFormats & ClipboardFormats.Text) != 0;
        if (!canFiles && !canText) { Toast(Tr("toast.copyFilesUnsupported")); return; }
        if (canFiles && File.Exists(path))
        {
            Task<StorageFile?> lookup;
            try { lookup = platform.Files.TryGetFileFromPathAsync(path!); }
            catch { lookup = Task.FromResult<StorageFile?>(null); }
            _ = CompleteFileCopyLookupAsync(platform, lookup, path!, canText);
            return;
        }
        if (canText) StartTextClipboardCopy(platform, path!, Tr("toast.filePathCopied"));
        else Toast(Tr("toast.copyFilesUnsupported"));
    }

    private async Task CompleteFileCopyLookupAsync(PlatformServices platform, Task<StorageFile?> lookup, string path, bool textFallback)
    {
        StorageFile? file = null;
        try { file = await lookup.ConfigureAwait(false); }
        catch { file = null; }
        Post(() =>
        {
            if (file is not null)
            {
                Task<bool> setTask;
                try { setTask = platform.Clipboard.SetFilesAsync(new[] { file }); }
                catch { setTask = Task.FromResult(false); }
                _ = CompleteFileWriteAsync(setTask, platform, path, textFallback);
            }
            else if (textFallback) StartTextClipboardCopy(platform, path, Tr("toast.filePathCopied"));
            else Toast(Tr("toast.copyFileNotFound"));
        });
    }

    private async Task CompleteFileWriteAsync(Task<bool> setTask, PlatformServices platform, string path, bool textFallback)
    {
        bool ok = false;
        try { ok = await setTask.ConfigureAwait(false); }
        catch { ok = false; }
        Post(() =>
        {
            if (ok) { Toast(Tr("toast.fileCopied")); return; }
            if (textFallback) StartTextClipboardCopy(platform, path, Tr("toast.filePathCopied"));
            else Toast(Tr("toast.copyFileUnavailable"));
        });
    }

    // ------------------------------------------------------------------ QR code extraction

    private void CancelQrExtraction()
    {
        _qrGen++;
        try { _qrCts?.Cancel(); } catch { }
        _qrCts?.Dispose();
        _qrCts = null;
    }

    public void CloseQrExtraction()
    {
        CancelQrExtraction();
        if (QrExtraction.Peek() is not null) QrExtraction.Value = null;
    }

    /// <summary>Starts QR code extraction for the current viewer image or the selected library item.</summary>
    public void ExtractQrCode(MediaItem? item = null)
    {
        item ??= Screen.Peek() == AppScreen.Viewer ? ActiveItem() : SelectedItem();
        if (item is null)
        {
            Toast(Tr("toast.qrNoImage"));
            return;
        }
        CloseContextMenu();
        CancelQrExtraction();
        int gen = _qrGen;
        var cts = new CancellationTokenSource();
        _qrCts = cts;
        var ct = cts.Token;

        int frameIndex = 0;
        if (Screen.Peek() == AppScreen.Viewer && string.Equals(ActiveItem()?.Id, item.Id, StringComparison.Ordinal))
        {
            var header = ActiveHeader.Peek();
            if (header is { FrameKind: FrameKind.Pages or FrameKind.IconSizes, FrameCount: > 1 })
                frameIndex = Math.Clamp(CurrentFrameIndex.Peek(), 0, header.FrameCount - 1);
        }

        QrExtraction.Value = new QrExtractionState(gen, QrExtractionPhase.Scanning, item.Name, Array.Empty<string>(), "");
        long previewBudget = EffectivePreviewPixels;
        long displayBudget = EffectiveDisplayPixels;
        _ = Task.Run(async () =>
        {
            try
            {
                ct.ThrowIfCancellationRequested();
                var decoded = await _codec.DecodeFrameAsync(item, frameIndex, previewBudget, ct).ConfigureAwait(false);
                var found = QrCodeScanner.ScanBgra(decoded.Pixels, decoded.Width, decoded.Height, decoded.Stride);
                if (found.Count == 0 && decoded.WasDownscaled && displayBudget > previewBudget)
                {
                    // Small QR codes can disappear during preview downscaling; retry once at full display detail.
                    ct.ThrowIfCancellationRequested();
                    decoded = await _codec.DecodeFrameAsync(item, frameIndex, displayBudget, ct).ConfigureAwait(false);
                    found = QrCodeScanner.ScanBgra(decoded.Pixels, decoded.Width, decoded.Height, decoded.Stride);
                }
                var values = new List<string>(found).ToArray();
                Post(() =>
                {
                    if (gen != _qrGen || ct.IsCancellationRequested) return;
                    if (ReferenceEquals(_qrCts, cts)) _qrCts = null;
                    try { cts.Dispose(); } catch { }
                    QrExtraction.Value = new QrExtractionState(
                        gen,
                        values.Length > 0 ? QrExtractionPhase.Found : QrExtractionPhase.NotFound,
                        item.Name,
                        values,
                        "");
                });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Post(() =>
                {
                    if (gen != _qrGen || ct.IsCancellationRequested) return;
                    if (ReferenceEquals(_qrCts, cts)) _qrCts = null;
                    try { cts.Dispose(); } catch { }
                    QrExtraction.Value = new QrExtractionState(gen, QrExtractionPhase.Error, item.Name, Array.Empty<string>(), FriendlyError(item, ex));
                });
            }
        }, ct);
    }

    public void CopyQrText(PlatformServices platform, string text)
    {
        var clipboard = platform.Clipboard;
        if (!clipboard.IsSupported || (clipboard.SupportedFormats & ClipboardFormats.Text) == 0)
        {
            Toast(Tr("toast.clipboardUnsupported"));
            return;
        }
        StartTextClipboardCopy(platform, text, Tr("toast.qrCopied"));
    }

    public static bool TryGetQrLink(string? text, out Uri uri)
    {
        uri = null!;
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var parsed)) return false;
        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return false;
        uri = parsed;
        return true;
    }

    public void OpenQrLink(PlatformServices platform, string text)
    {
        if (!TryGetQrLink(text, out var uri)) return;
        var launcher = platform.Launcher;
        bool canLaunch;
        try { canLaunch = launcher.IsSupported && launcher.CanLaunchUri(uri); }
        catch { canLaunch = false; }
        if (!canLaunch)
        {
            Toast(Tr("toast.qrLinkUnavailable"));
            return;
        }
        Task<bool> task;
        try { task = launcher.LaunchUriAsync(uri); }
        catch { task = Task.FromResult(false); }
        _ = CompleteQrLinkAsync(task);
    }

    private async Task CompleteQrLinkAsync(Task<bool> task)
    {
        bool ok;
        try { ok = await task.ConfigureAwait(false); }
        catch { ok = false; }
        if (!ok) Post(() => Toast(Tr("toast.qrLinkFailed")));
    }

    private void ForgetStoredItem(MediaItem item)
    {
        if (OperatingSystem.IsBrowser() && string.IsNullOrEmpty(item.FilePath)) _sessionItems.Remove(item.Id);
        var key = StorageKeyOf(item);
        if (key is null) return;
        var fav = Favorites.Peek().ToList();
        var rec = Recents.Peek().ToList();
        int removedFav = fav.RemoveAll(p => string.Equals(p, key, StringComparison.OrdinalIgnoreCase));
        int removedRec = rec.RemoveAll(p => string.Equals(p, key, StringComparison.OrdinalIgnoreCase));
        if (removedFav > 0) Favorites.Value = fav.ToArray();
        if (removedRec > 0) Recents.Value = rec.ToArray();
        if (removedFav > 0 || removedRec > 0) SaveSettings();
    }

    public void DeleteItem(MediaItem item)
    {
        CloseContextMenu();
        int index = FindEntryIndex(item.Id);
        if (index < 0) return;
        string? path = item.FilePath;
        bool desktopPath = RecycleBin.IsDesktopFileSystem && !string.IsNullOrWhiteSpace(path);
        bool recycled = false;
        if (desktopPath && File.Exists(path))
        {
            if (!RecycleBin.TryMoveToRecycleBin(path!, out var error, Localization))
            {
                Toast(Tr("toast.trashFailed", Short(error ?? "", 60)));
                return;
            }
            recycled = true;
        }

        ForgetStoredItem(item);
        var entries = Entries.Peek().ToList();
        entries.RemoveAt(index);
        Entries.Value = entries.ToArray();
        string message = recycled ? Tr("toast.movedToTrash") : desktopPath ? Tr("toast.fileMissingRemoved") : Tr("toast.removedFromList");

        if (Screen.Peek() == AppScreen.Viewer)
        {
            int active = ActiveIndex.Peek();
            if (entries.Count == 0)
            {
                GoLibrary();
                Toast(message);
                return;
            }
            int newActive = index < active ? active - 1 : Math.Min(active, entries.Count - 1);
            if (index <= active)
            {
                ActiveIndex.Value = newActive;
                SelectedId.Value = entries[newActive].Item.Id;
                _slideshowDue = TimeSpan.MinValue;
                LoadActive();
            }
            else if (SelectedId.Peek() == item.Id)
            {
                SelectedId.Value = entries[Math.Clamp(active, 0, entries.Count - 1)].Item.Id;
            }
        }
        else if (SelectedId.Peek() == item.Id)
        {
            SelectedId.Value = "";
        }
        Toast(message);
    }

    public void DeleteItemById(string id)
    {
        int idx = FindEntryIndex(id);
        if (idx >= 0) DeleteItem(Entries.Peek()[idx].Item);
    }

    public void DeleteCurrentOrSelected()
    {
        var item = Screen.Peek() == AppScreen.Viewer ? ActiveItem() : SelectedItem();
        if (item is not null) DeleteItem(item);
    }

    // ------------------------------------------------------------------ slideshow

    public static IReadOnlyList<int> SlideshowIntervals { get; } = [2, 3, 5, 10];

    public void StartSlideshow() => StartSlideshowFrom(null);

    public void StartSlideshowFrom(MediaItem? item)
    {
        var entries = Entries.Peek();
        if (entries.Count == 0) { Toast(Tr("toast.noSlideshowImages")); return; }
        CloseContextMenu();
        int index = item is not null ? FindEntryIndex(item.Id) : -1;
        if (index < 0) index = Screen.Peek() == AppScreen.Viewer ? ActiveIndex.Peek() : FindEntryIndex(SelectedId.Peek());
        if (index < 0 || index >= entries.Count) index = 0;
        if (Screen.Peek() != AppScreen.Viewer) EnterViewer(index);
        else if (index != ActiveIndex.Peek()) _ = SelectIndexAsync(index, force: true);
        IsSlideshowPaused.Value = false;
        IsSlideshowActive.Value = true;
        _slideshowDue = TimeSpan.MinValue;
    }

    public void StopSlideshow()
    {
        if (IsSlideshowActive.Peek()) IsSlideshowActive.Value = false;
        if (IsSlideshowPaused.Peek()) IsSlideshowPaused.Value = false;
        _slideshowDue = TimeSpan.MinValue;
    }

    public void ToggleSlideshowPause()
    {
        if (!IsSlideshowActive.Peek()) return;
        IsSlideshowPaused.Value = !IsSlideshowPaused.Peek();
        _slideshowDue = TimeSpan.MinValue;
    }

    public void SetSlideshowInterval(int seconds)
    {
        int next = Math.Clamp(seconds, 1, 60);
        if (SlideshowIntervalSeconds.Peek() == next) return;
        SlideshowIntervalSeconds.Value = next;
        _slideshowDue = TimeSpan.MinValue;
    }

    public void CycleSlideshowInterval()
    {
        int cur = SlideshowIntervalSeconds.Peek();
        int next = cur < 2 ? 2 : cur < 3 ? 3 : cur < 5 ? 5 : cur < 10 ? 10 : 2;
        SetSlideshowInterval(next);
    }

    /// <summary>Driven by PicasaShell's UI clock so slideshow playback pauses correctly in headless tests.</summary>
    public void TickSlideshow(TimeSpan now)
    {
        if (!IsSlideshowActive.Peek()) return;
        if (Screen.Peek() != AppScreen.Viewer) { StopSlideshow(); return; }
        if (IsSlideshowPaused.Peek()) { _slideshowDue = TimeSpan.MinValue; return; }
        if (Phase.Peek() == DocumentPhase.Loading) { _slideshowDue = TimeSpan.MinValue; return; }
        int interval = Math.Max(1, SlideshowIntervalSeconds.Peek());
        if (_slideshowDue == TimeSpan.MinValue) { _slideshowDue = now + TimeSpan.FromSeconds(interval); return; }
        if (now < _slideshowDue) return;
        _slideshowDue = now + TimeSpan.FromSeconds(interval);
        var entries = Entries.Peek();
        if (entries.Count == 0) { StopSlideshow(); return; }
        if (entries.Count == 1) return;
        int next = ActiveIndex.Peek() + 1;
        if (next < 0 || next >= entries.Count) next = 0;
        _ = SelectIndexAsync(next, force: true);
    }

    // ------------------------------------------------------------------ drag and drop

    public void SetDragOver(bool over)
    {
        if (IsDragOver.Peek() == over) return;
        IsDragOver.Value = over;
    }

    public static bool CanAcceptDrop(DataTransfer data)
    {
        if (data.Files.Count > 0 || data.Uris.Count > 0) return true;
        if (data.Custom.ContainsKey("Files") || data.Custom.ContainsKey("text/uri-list")) return true;
        if (!string.IsNullOrWhiteSpace(data.Text) && LooksLikeLocalPaths(data.Text!)) return true;
        // Some desktop platforms may not expose data on dragenter; allow if there is no payload at all.
        if (data.Files.Count == 0 && data.Uris.Count == 0 && data.Custom.Count == 0 && string.IsNullOrEmpty(data.Text) && data.Html is null) return true;
        return false;
    }

    private static bool LooksLikeLocalPaths(string text)
    {
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim().Trim('"');
            if (line.Length == 0) continue;
            if (Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.IsFile) return true;
            if (Path.IsPathRooted(line)) return true;
        }
        return false;
    }

    public void HandleDrop(DataTransfer data)
    {
        SetDragOver(false);
        if (OperatingSystem.IsBrowser() && BrowserFileBridge.TakeDroppedAsync is { } take)
        {
            _ = HandleBrowserDropAsync(take, data);
            return;
        }
        HandleDropCore(data);
    }

    private async Task HandleBrowserDropAsync(Func<Task<BrowserFolderPick?>> take, DataTransfer data)
    {
        BrowserFolderPick? pick = null;
        try { pick = await take().ConfigureAwait(false); }
        catch { pick = null; }
        if (pick is not null)
        {
            Post(() => OpenBrowserDroppedPick(pick));
            return;
        }
        Post(() => HandleDropCore(data));
    }

    private void OpenBrowserDroppedPick(BrowserFolderPick pick)
    {
        string title = string.IsNullOrWhiteSpace(pick.FolderName) ? Tr("title.drop") : pick.FolderName;
        var items = BuildBrowserItems(pick, title);
        if (items.Count == 0) { Toast(Tr("toast.dropNoImages")); return; }
        _ = LoadItemsAsync(items, LibrarySource.Folder, title, null, enterFirst: true);
    }

    private void HandleDropCore(DataTransfer data)
    {
        var paths = new List<string>();
        foreach (var file in data.Files)
        {
            if (!string.IsNullOrWhiteSpace(file.Path)) AddUniquePath(paths, file.Path);
        }
        foreach (var uri in data.Uris)
        {
            if (uri.IsFile) AddUniquePath(paths, uri.LocalPath);
        }
        if (!string.IsNullOrWhiteSpace(data.Text))
        {
            foreach (var raw in data.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.Trim().Trim('"');
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                if (Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.IsFile) AddUniquePath(paths, uri.LocalPath);
                else if (Path.IsPathRooted(line)) AddUniquePath(paths, line);
            }
        }

        var folders = new List<string>();
        var files = new List<string>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path)) folders.Add(path);
            else if (File.Exists(path)) files.Add(path);
        }
        if (folders.Count > 0)
        {
            _ = LoadFolderAsync(folders[0], enterFirst: true);
            return;
        }
        if (files.Count > 0)
        {
            if (files.Count == 1 && IsDesktopHost())
            {
                _ = OpenSingleFileAsync(files[0]);
                return;
            }
            string folder = Path.GetDirectoryName(files[0]) ?? "";
            string folderName = Tr("title.dropOpen");
            if (folder.Length > 0)
            {
                string name = Path.GetFileName(folder);
                if (name.Length > 0) folderName = name;
            }
            var items = new List<MediaItem>();
            foreach (var file in files)
            {
                try { items.Add(MediaItem.FromPath(file, folderName)); }
                catch { }
            }
            if (items.Count == 0) { Toast(Tr("toast.dropNoImages")); return; }
            _ = LoadItemsAsync(items, LibrarySource.Picked, items.Count == 1 ? Tr("title.openedOne") : Localization.Plural("library.openedCount", items.Count), folder, enterFirst: items.Count == 1);
            return;
        }
        if (data.Files.Count > 0)
        {
            _ = HandlePickedStorageFilesAsync(data);
            return;
        }
        if (data.Uris.Count > 0) Toast(Tr("toast.dropUriUnsupported"));
        else Toast(Tr("toast.dropNoImages"));
    }

    private async Task HandlePickedStorageFilesAsync(DataTransfer data)
    {
        var items = new List<MediaItem>();
        try
        {
            foreach (var file in data.Files) items.Add(await CreatePickedItemAsync(file).ConfigureAwait(false));
        }
        catch { }
        Post(() =>
        {
            if (items.Count == 0) { Toast(Tr("toast.dropNoImages")); return; }
            _ = LoadItemsAsync(items, LibrarySource.Picked, items.Count == 1 ? Tr("title.openedOne") : Localization.Plural("library.openedCount", items.Count), null, enterFirst: items.Count == 1);
        });
    }

    private static void AddUniquePath(List<string> paths, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        foreach (var existing in paths)
            if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)) return;
        paths.Add(path);
    }

    public void Shutdown()
    {
        CancelScan();
        CancelFolderFill();
        CancelLazyInspection();
        CancelQrExtraction();
        _docGen++;
        _animGen++;
        StopDocumentWork();
        StopSlideshow();
        CloseContextMenu();
        if (IsDragOver.Peek()) IsDragOver.Value = false;
        Stage.DetachImmediate();
        _thumbnails.Dispose();
        _sessionItems.Clear();
    }

    private static string Short(string s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s[..max] + "…";
}
