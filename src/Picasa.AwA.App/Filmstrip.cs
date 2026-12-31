using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

/// <summary>
/// Virtualized Picasa-style preview strip. Thumbnails and selection chrome are painted directly on a
/// DrawingSurface; scrolling, hit testing and thumbnail arrivals never rebuild the component tree.
/// </summary>
internal sealed class Filmstrip : Component
{
    private readonly Ref<Element> _surfaceRef = new();
    private readonly Action<DrawingSurfacePaintContext> _paint;
    private readonly Action<PointerEvent> _pointerDown;
    private readonly Action<PointerEvent> _pointerMove;
    private readonly Action<PointerEvent> _pointerUp;
    private readonly Action<PointerEvent> _pointerCancel;
    private readonly Action<WheelEvent> _wheel;
    private readonly Action<Rect, float> _boxChanged;

    private AppStore? _store;
    private DrawingSurfaceElement? _surface;
    private IReadOnlyList<MediaEntry> _entries = Array.Empty<MediaEntry>();
    private readonly Dictionary<string, Bitmap> _bitmaps = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loading = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);
    private readonly List<string> _entryIds = new();
    private CancellationTokenSource _loadCts = new();
    private bool _attached;
    private bool _lightTheme;
    private bool _hasLayout;
    private double _width;
    private double _height;
    private double _scrollX;
    private int _activeIndex = -1;
    private double _cellW = 90;
    private double _cellH = 104;
    private double _gap = 10;
    private double _padX = 14;
    private double _padY = 10;
    private long _dragPointer = -1;
    private double _downX;
    private double _downScrollX;
    private bool _moved;
    private int _downIndex = -1;
    private int _lastLoadFirst = -1;
    private int _lastLoadLast = -2;
    private double _wheelAccum;
    private TimeSpan _lastWheelTime = TimeSpan.MinValue;
    private const double WheelSwitchThreshold = 50;

    private struct ScrollSample
    {
        public TimeSpan Time;
        public double X;
        public ScrollSample(TimeSpan time, double x) { Time = time; X = x; }
    }
    private readonly List<ScrollSample> _samples = new();
    private bool _flinging;
    private IDisposable? _flingFrame;
    private int _flingGen;
    private TimeSpan _lastFlingTick = TimeSpan.MinValue;
    private double _flingVelocity;

    // Smooth scroll-to-active animation.
    private bool _centering;
    private IDisposable? _centerFrame;
    private int _centerGen;
    private double _centerFrom;
    private double _centerTo;
    private TimeSpan _centerStart = TimeSpan.MinValue;
    private const double CenterSeconds = 0.19;

    public Filmstrip()
    {
        _paint = OnPaint;
        _pointerDown = OnPointerDown;
        _pointerMove = OnPointerMove;
        _pointerUp = OnPointerUp;
        _pointerCancel = OnPointerCancel;
        _wheel = OnWheel;
        _boxChanged = OnContentBoxChanged;
    }

    private double Stride => _cellW + _gap;
    internal double ScrollPosition => _scrollX;

    protected override void OnMount()
    {
        base.OnMount();
        _attached = true;
        _surface = _surfaceRef.Current as DrawingSurfaceElement;
    }

    protected override void OnUnmount()
    {
        _attached = false;
        CancelFling();
        CancelCenter();
        try { _loadCts.Cancel(); } catch { }
        _loadCts.Dispose();
        if (_surface is not null && _dragPointer >= 0)
        {
            try { _surface.ReleasePointerCapture(_dragPointer); } catch { }
        }
        _dragPointer = -1;
        ReleaseAllBitmaps();
        _loading.Clear();
        _failed.Clear();
        base.OnUnmount();
    }

    private void ReleaseAllBitmaps()
    {
        if (_bitmaps.Count == 0) return;
        if (_store is not null)
        {
            foreach (var bitmap in _bitmaps.Values) _store.Thumbnails.Release(bitmap);
        }
        _bitmaps.Clear();
    }

    private void TrimBitmaps(int first, int last)
    {
        if (_bitmaps.Count <= 16) return;
        int keepFirst = Math.Max(0, first - 6);
        int keepLast = Math.Min(_entries.Count - 1, last + 6);
        var keep = new HashSet<string>(StringComparer.Ordinal);
        for (int i = keepFirst; i <= keepLast; i++) keep.Add(_entries[i].Item.Id);
        List<string>? remove = null;
        foreach (string id in _bitmaps.Keys)
        {
            if (!keep.Contains(id)) (remove ??= new List<string>()).Add(id);
        }
        if (remove is null) return;
        var store = _store;
        foreach (string id in remove)
        {
            if (_bitmaps.Remove(id, out var bitmap)) store?.Thumbnails.Release(bitmap);
        }
    }

    protected override Node Build()
    {
        var store = Use<AppStore>();
        _store = store;
        _entries = store.Entries.Value;
        _activeIndex = store.ActiveIndex.Value;
        _lightTheme = store.IsLightTheme.Value;
        UseEffect(() =>
        {
            bool sameOrder = _entries.Count == _entryIds.Count;
            if (sameOrder)
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (!string.Equals(_entries[i].Item.Id, _entryIds[i], StringComparison.Ordinal)) { sameOrder = false; break; }
                }
            }
            if (sameOrder) InvalidateStrip();
            else ResetForEntries();
            return (Action?)null;
        }, _entries);
        UseEffect(() =>
        {
            if (_hasLayout) CenterOnActive(animate: true);
            LoadVisible(force: true);
            InvalidateStrip();
            return (Action?)null;
        }, _activeIndex);
        return new Div
        {
            Class = "filmstrip",
            Children =
            [
                new DrawingSurface
                {
                    Ref = _surfaceRef,
                    Class = "filmstrip-canvas",
                    TabIndex = 0,
                    Draw = _paint,
                    AlwaysRepaint = true,
                    ClipToBounds = true,
                    OnPointerDown = _pointerDown,
                    OnPointerMove = _pointerMove,
                    OnPointerUp = _pointerUp,
                    OnPointerCancel = _pointerCancel,
                    OnWheel = _wheel,
                    OnContentBoxChanged = _boxChanged,
                },
            ],
        };
    }

    private void ResetForEntries()
    {
        CancelFling();
        CancelCenter();
        try { _loadCts.Cancel(); } catch { }
        _loadCts.Dispose();
        _loadCts = new CancellationTokenSource();
        ReleaseAllBitmaps();
        _loading.Clear();
        _failed.Clear();
        _entryIds.Clear();
        for (int i = 0; i < _entries.Count; i++) _entryIds.Add(_entries[i].Item.Id);
        _scrollX = 0;
        _lastLoadFirst = -1;
        _lastLoadLast = -2;
        _downIndex = -1;
        _dragPointer = -1;
        _moved = false;
        _wheelAccum = 0;
        _lastWheelTime = TimeSpan.MinValue;
        if (_hasLayout) CenterOnActive(animate: false);
        LoadVisible(force: true);
        InvalidateStrip();
    }

    private void OnContentBoxChanged(Rect box, float scale)
    {
        if (!_attached) return;
        double w = box.Width, h = box.Height;
        if (w <= 0 || h <= 0) return;
        bool changed = !_hasLayout || Math.Abs(w - _width) > 0.5 || Math.Abs(h - _height) > 0.5;
        if (!changed) return;
        CancelFling();
        CancelCenter();
        _width = w;
        _height = h;
        bool compact = w < 640;
        _padX = compact ? 10 : 14;
        _padY = compact ? 8 : 10;
        _gap = compact ? 7 : 10;
        _cellW = compact ? 68 : 90;
        _cellH = Math.Max(40, h - _padY * 2);
        _hasLayout = true;
        CenterOnActive(animate: false);
        LoadVisible(force: true);
        InvalidateStrip();
    }

    private double MaxScroll
    {
        get
        {
            int count = _entries.Count;
            if (count == 0) return 0;
            double content = _padX * 2 + count * _cellW + (count - 1) * _gap;
            return Math.Max(0, content - _width);
        }
    }

    private void CenterOnActive(bool animate)
    {
        if (!_hasLayout) return;
        double target;
        if (_activeIndex < 0 || _activeIndex >= _entries.Count)
        {
            target = Math.Clamp(_scrollX, 0, MaxScroll);
        }
        else
        {
            target = _padX + _activeIndex * Stride + _cellW / 2.0 - _width / 2.0;
            target = Math.Clamp(target, 0, MaxScroll);
        }
        var clock = Root?.Clock;
        if (!animate || !_attached || clock is null || Math.Abs(target - _scrollX) < 0.5)
        {
            CancelCenter();
            _scrollX = target;
            return;
        }
        CancelCenter();
        _centering = true;
        _centerFrom = _scrollX;
        _centerTo = target;
        _centerStart = clock.Now;
        int gen = ++_centerGen;
        _centerFrame = clock.ScheduleFrame(() => OnCenterFrame(gen));
    }

    private void OnCenterFrame(int gen)
    {
        _centerFrame = null;
        if (!_attached || !_centering || gen != _centerGen) return;
        var clock = Root?.Clock;
        if (clock is null)
        {
            _scrollX = _centerTo;
            _centering = false;
            InvalidateStrip();
            return;
        }
        double raw = Math.Clamp((clock.Now - _centerStart).TotalSeconds / CenterSeconds, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - raw, 3.0);
        _scrollX = _centerFrom + (_centerTo - _centerFrom) * eased;
        LoadVisible();
        InvalidateStrip();
        if (raw >= 1.0)
        {
            _scrollX = Math.Clamp(_centerTo, 0, MaxScroll);
            _centering = false;
            return;
        }
        int nextGen = _centerGen;
        _centerFrame = clock.ScheduleFrame(() => OnCenterFrame(nextGen));
    }

    private void CancelCenter()
    {
        _centering = false;
        _centerGen++;
        _centerFrame?.Dispose();
        _centerFrame = null;
        _centerStart = TimeSpan.MinValue;
    }

    private void ScrollTo(double x)
    {
        _scrollX = Math.Clamp(x, 0, MaxScroll);
    }

    private void InvalidateStrip() => _surface?.InvalidatePaint();

    private int HitTest(double localX)
    {
        if (!_hasLayout || _entries.Count == 0) return -1;
        double pos = localX + _scrollX - _padX;
        if (pos < 0) return -1;
        int index = (int)Math.Floor(pos / Stride);
        if (index < 0 || index >= _entries.Count) return -1;
        double within = pos - index * Stride;
        return within <= _cellW ? index : -1;
    }

    private void GetRange(int extra, out int first, out int last)
    {
        int count = _entries.Count;
        if (!_hasLayout || count == 0 || _width <= 0)
        {
            first = 1;
            last = 0;
            return;
        }
        first = Math.Max(0, (int)Math.Floor((_scrollX - _padX) / Stride) - extra);
        last = Math.Min(count - 1, (int)Math.Floor((_scrollX + _width - _padX) / Stride) + extra);
    }

    private void LoadVisible(bool force = false)
    {
        if (!_attached || !_hasLayout || _store is null) return;
        GetRange(2, out int first, out int last);
        if (!force && first == _lastLoadFirst && last == _lastLoadLast) return;
        _lastLoadFirst = first;
        _lastLoadLast = last;
        if (first > last) return;
        for (int i = first; i <= last; i++)
        {
            var entry = _entries[i];
            if (!entry.IsInspected && i != _activeIndex) _store.RequestInspect(entry.Item);
            var item = entry.Item;
            if (_bitmaps.ContainsKey(item.Id) || _loading.Contains(item.Id) || _failed.Contains(item.Id)) continue;
            if (entry.Error is not null && entry.Header is null)
            {
                if (item.FilePath is not null || item.OpenReadAsync is not null) { /* still try: scan error may be unrelated */ }
            }
            _loading.Add(item.Id);
            StartLoad(item.Id, item, _loadCts.Token);
        }
        TrimBitmaps(first, last);
    }

    private void StartLoad(string id, MediaItem item, CancellationToken ct)
    {
        var store = _store;
        if (store is null) return;
        _ = Task.Run(async () =>
        {
            Bitmap? bmp = null;
            try { bmp = await store.Thumbnails.AcquireAsync(item, AppLimits.StripThumbEdge, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            catch { bmp = null; }
            if (!_attached || ct.IsCancellationRequested)
            {
                store.Thumbnails.Release(bmp);
                return;
            }
            store.Post(() =>
            {
                if (!_attached || ct.IsCancellationRequested)
                {
                    store.Thumbnails.Release(bmp);
                    return;
                }
                _loading.Remove(id);
                if (bmp is null) _failed.Add(id);
                else if (_bitmaps.ContainsKey(id)) store.Thumbnails.Release(bmp);
                else _bitmaps[id] = bmp;
                InvalidateStrip();
            });
        }, ct);
    }

    // ------------------------------------------------------------------ input

    private void OnPointerDown(PointerEvent e)
    {
        if (_store is null || _surface is null) return;
        if ((e.Button & PointerButtons.Right) != 0)
        {
            var bounds = _surface.GetBoundingClientRect();
            int hit = HitTest(e.Position.X - bounds.Left);
            var item = hit >= 0 && hit < _entries.Count ? _entries[hit].Item : null;
            _store.OpenContextMenu(item is not null ? ContextMenuKind.Item : ContextMenuKind.ViewerBackground, item, e.Position.X, e.Position.Y);
            e.PreventDefault();
            e.StopPropagation();
            return;
        }
        if ((e.Button & PointerButtons.Left) == 0 && (e.Button & PointerButtons.Middle) == 0) return;
        CancelFling();
        CancelCenter();
        _surface.Focus();
        var rect = _surface.GetBoundingClientRect();
        _downIndex = HitTest(e.Position.X - rect.Left);
        _dragPointer = e.PointerId;
        _wheelAccum = 0;
        _downX = e.Position.X;
        _downScrollX = _scrollX;
        _moved = false;
        _samples.Clear();
        AddSample(e.Timestamp, e.Position.X);
        _surface.SetPointerCapture(e.PointerId);
    }

    private void OnPointerMove(PointerEvent e)
    {
        if (e.PointerId != _dragPointer || _dragPointer < 0) return;
        AddSample(e.Timestamp, e.Position.X);
        double dx = e.Position.X - _downX;
        if (!_moved && Math.Abs(dx) < 5) return;
        _moved = true;
        ScrollTo(_downScrollX - dx);
        LoadVisible();
        InvalidateStrip();
    }

    private void OnPointerUp(PointerEvent e)
    {
        if (e.PointerId != _dragPointer || _dragPointer < 0) return;
        if (_surface is not null)
        {
            try { _surface.ReleasePointerCapture(e.PointerId); } catch { }
        }
        bool moved = _moved;
        int index = _downIndex;
        double velocity = moved ? ComputeFlingVelocity(e.Timestamp) : 0;
        _dragPointer = -1;
        _moved = false;
        _downIndex = -1;
        _samples.Clear();
        if (!moved)
        {
            if (index >= 0 && index < _entries.Count && _store is not null)
                _ = _store.SelectIndexAsync(index, force: false);
        }
        else
        {
            StartFling(velocity);
        }
    }

    private void OnPointerCancel(PointerEvent e)
    {
        if (e.PointerId != _dragPointer) return;
        _dragPointer = -1;
        _moved = false;
        _downIndex = -1;
        _samples.Clear();
        CancelFling();
    }

    private void OnWheel(WheelEvent e)
    {
        if (_entries.Count == 0 || !_hasLayout || _store is null) return;
        e.PreventDefault();
        // Fling momentum would otherwise keep switching images after the fingers leave a trackpad.
        if (e.MomentumPhase != ScrollPhase.None) return;

        // Horizontal wheel/trackpad gestures still pan the strip itself.
        if (Math.Abs(e.DeltaX) > Math.Abs(e.DeltaY))
        {
            double horizontal = e.DeltaX;
            if (Math.Abs(horizontal) < 0.01) return;
            CancelFling();
            CancelCenter();
            _wheelAccum = 0;
            ScrollTo(_scrollX + horizontal);
            LoadVisible();
            InvalidateStrip();
            return;
        }

        double delta = e.DeltaY;
        if (Math.Abs(delta) < 0.01) return;
        CancelFling();
        if (_lastWheelTime != TimeSpan.MinValue && e.Timestamp > _lastWheelTime &&
            e.Timestamp - _lastWheelTime > TimeSpan.FromMilliseconds(450))
            _wheelAccum = 0;
        _lastWheelTime = e.Timestamp;
        if ((_wheelAccum > 0 && delta < 0) || (_wheelAccum < 0 && delta > 0)) _wheelAccum = 0;
        _wheelAccum += delta;
        if (Math.Abs(_wheelAccum) < WheelSwitchThreshold) return;
        bool forward = _wheelAccum > 0;
        _wheelAccum = 0;
        if (forward) _store.Next();
        else _store.Previous();
    }

    private void AddSample(TimeSpan time, double x)
    {
        if (time == TimeSpan.Zero) time = Root?.Clock?.Now ?? TimeSpan.Zero;
        _samples.Add(new ScrollSample(time, x));
        var cutoff = time - TimeSpan.FromMilliseconds(120);
        int remove = 0;
        while (remove < _samples.Count - 2 && _samples[remove].Time < cutoff) remove++;
        if (remove > 0) _samples.RemoveRange(0, remove);
        while (_samples.Count > 24) _samples.RemoveAt(0);
    }

    private double ComputeFlingVelocity(TimeSpan upTime)
    {
        if (_samples.Count < 2) return 0;
        var first = _samples[0];
        var last = _samples[^1];
        if (upTime == TimeSpan.Zero) upTime = last.Time;
        if (upTime - last.Time > TimeSpan.FromMilliseconds(90)) return 0;
        double dt = (last.Time - first.Time).TotalSeconds;
        if (dt < 0.008) return 0;
        // Finger moving left (negative dx) scrolls the strip forward (positive scroll velocity).
        return -(last.X - first.X) / dt;
    }

    private void StartFling(double velocity)
    {
        if (!_attached || !_hasLayout || MaxScroll <= 0) return;
        if (double.IsNaN(velocity) || double.IsInfinity(velocity)) return;
        if (Math.Abs(velocity) < 120) return;
        if (velocity > 6000) velocity = 6000;
        else if (velocity < -6000) velocity = -6000;
        CancelFling();
        CancelCenter();
        if (Root?.Clock is not { } clock) return;
        _flinging = true;
        _flingVelocity = velocity;
        _lastFlingTick = TimeSpan.MinValue;
        int gen = ++_flingGen;
        _flingFrame = clock.ScheduleFrame(() => OnFlingFrame(gen));
    }

    private void OnFlingFrame(int gen)
    {
        _flingFrame = null;
        if (!_attached || !_flinging || gen != _flingGen) return;
        if (Root?.Clock is not { } clock)
        {
            _flinging = false;
            return;
        }
        var now = clock.Now;
        double dt = _lastFlingTick == TimeSpan.MinValue ? 1.0 / 60.0 : Math.Clamp((now - _lastFlingTick).TotalSeconds, 0.001, 0.05);
        _lastFlingTick = now;
        double next = _scrollX + _flingVelocity * dt;
        double max = MaxScroll;
        double clamped = Math.Clamp(next, 0, max);
        if (Math.Abs(clamped - next) > 0.01) _flingVelocity = 0;
        bool changed = Math.Abs(clamped - _scrollX) > 0.001;
        _scrollX = clamped;
        _flingVelocity *= Math.Exp(-dt / 0.28);
        if (changed)
        {
            LoadVisible();
            InvalidateStrip();
        }
        if (Math.Abs(_flingVelocity) < 20)
        {
            _flinging = false;
            return;
        }
        int nextGen = _flingGen;
        _flingFrame = clock.ScheduleFrame(() => OnFlingFrame(nextGen));
    }

    private void CancelFling()
    {
        _flinging = false;
        _flingGen++;
        _flingFrame?.Dispose();
        _flingFrame = null;
        _lastFlingTick = TimeSpan.MinValue;
        _flingVelocity = 0;
    }

    // ------------------------------------------------------------------ painting

    private void OnPaint(DrawingSurfacePaintContext ctx)
    {
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        bool light = _lightTheme;
        var bgColor = light ? Color.FromRgb(244, 246, 249) : Color.FromRgb(13, 15, 19);
        var cellColor = light ? Color.FromRgb(255, 255, 255) : Color.FromRgb(21, 24, 30);
        var activeCellColor = light ? Color.FromRgb(214, 228, 252) : Color.FromRgb(27, 36, 51);
        var glyphColor = light ? Color.FromRgb(154, 165, 182) : Color.FromRgb(57, 65, 79);
        var failedGlyphColor = light ? Color.FromRgb(196, 84, 98) : Color.FromRgb(158, 82, 93);
        var cutoutColor = light ? Color.FromRgb(238, 241, 246) : Color.FromRgb(20, 23, 29);
        var accentColor = light ? Color.FromRgb(47, 111, 228) : Color.FromRgb(95, 156, 255);
        dc.FillRect(box, bgColor);
        if (!_hasLayout || _entries.Count == 0) return;

        float ox = box.Left, oy = box.Top;
        GetRange(1, out int first, out int last);
        for (int i = first; i <= last; i++)
        {
            double x = ox + _padX + i * Stride - _scrollX;
            double y = oy + _padY;
            double w = _cellW, h = _cellH;
            if (x + w < ox - 2 || x > ox + _width + 2) continue;
            bool active = i == _activeIndex;
            var entry = _entries[i];
            string id = entry.Item.Id;
            var cell = new Rect((float)x, (float)y, (float)w, (float)h);
            dc.FillRect(cell, active ? activeCellColor : cellColor);

            const float inset = 4f;
            var inner = new Rect((float)x + inset, (float)y + inset, (float)w - inset * 2, (float)h - inset * 2);
            if (_bitmaps.TryGetValue(id, out var bmp) && bmp.Width > 0 && bmp.Height > 0)
            {
                double s = Math.Min(inner.Width / bmp.Width, inner.Height / bmp.Height);
                double dw = bmp.Width * s, dh = bmp.Height * s;
                var dest = new Rect((float)(inner.X + (inner.Width - dw) / 2.0), (float)(inner.Y + (inner.Height - dh) / 2.0), (float)dw, (float)dh);
                dc.DrawImage(bmp, dest, ImageSampling.Linear);
            }
            else
            {
                bool failed = _failed.Contains(id) || entry.Error is not null;
                var glyph = failed ? failedGlyphColor : glyphColor;
                float cx = (float)(x + w / 2.0), cy = (float)(y + h / 2.0);
                dc.FillRect(new Rect(cx - 11, cy - 8, 22, 16), glyph);
                dc.FillRect(new Rect(cx - 7, cy - 4, 6, 6), cutoutColor);
                dc.FillRect(new Rect(cx + 2, cy + 1, 8, 5), cutoutColor);
            }

            // Status dot / corner badge.
            Color? dot = null;
            var hdr = entry.Header;
            if (_failed.Contains(id) || (entry.Error is not null && hdr is null)) dot = Color.FromRgb(232, 98, 112);
            else if (hdr is { FrameKind: FrameKind.Animation }) dot = Color.FromRgb(110, 168, 255);
            else if (hdr is { FrameCount: > 1 } && hdr.FrameKind != FrameKind.Animation) dot = Color.FromRgb(244, 183, 84);
            else if (hdr is { IsHdr: true }) dot = Color.FromRgb(179, 138, 255);
            if (dot is { } dotColor) dc.FillCircle(new Point((float)(x + w - 9), (float)(y + 9)), 3.2f, dotColor);

            if (active)
            {
                var accent = accentColor;
                const float t = 2f;
                dc.FillRect(new Rect((float)x, (float)y, (float)w, t), accent);
                dc.FillRect(new Rect((float)x, (float)(y + h - t), (float)w, t), accent);
                dc.FillRect(new Rect((float)x, (float)y, t, (float)h), accent);
                dc.FillRect(new Rect((float)(x + w - t), (float)y, t, (float)h), accent);
            }
        }
    }
}
