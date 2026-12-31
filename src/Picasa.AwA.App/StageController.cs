using System;
using System.Collections.Generic;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

/// <summary>
/// Owns the live pan/zoom transform of the main stage. High-frequency input mutates this controller and
/// invalidates the drawing surface directly; it never writes reactive State.
/// </summary>
public sealed class StageController
{
    private DrawingSurfaceElement? _surface;
    private UIRoot? _root;
    private Bitmap? _bitmap;
    private int _imageWidth;
    private int _imageHeight;
    private bool _isPlaceholder;
    private bool _ownsBitmap;
    private bool _canUpgradeDetail;
    private bool _detailRequested;
    private bool _levelsRequested;
    private double _decodedFraction = 1.0;
    private bool _lightStage;
    private ViewportTransform _transform = new(1, 0, 0);
    private bool _fitMode = true;
    private bool _needsFit = true;
    private bool _hasViewport;
    private double _viewportWidth;
    private double _viewportHeight;
    private double _dpr = 1.0;
    private double _fitScale = 1.0;
    private double _minScale = 0.01;
    private double _maxScale = 32.0;
    private int _lastZoomPercent = int.MinValue;
    private bool _lastFitMode;
    private PointerDragSession<(ViewportTransform Start, double StartX, double StartY)> _drag = new();
    private readonly List<Bitmap> _levels = new();
    private readonly HashSet<Bitmap> _pendingRetire = new();
    private ViewportTransform _zoomTarget = new(1, 0, 0);
    private bool _zoomAnimating;
    private IDisposable? _zoomFrame;
    private int _zoomAnimGen;
    private TimeSpan _lastZoomTick = TimeSpan.MinValue;
    private TimeSpan _lastZoomNotify = TimeSpan.MinValue;

    // Multi-touch / inertia tracking.
    private readonly HashSet<long> _activePointers = new();
    private bool _multiTouch;
    private bool _pinchActive;
    private double _pinchLastX;
    private double _pinchLastY;
    private double _pinchLastScale = 1.0;
    private readonly List<DragSample> _dragSamples = new();
    private struct DragSample
    {
        public TimeSpan Time;
        public double X;
        public double Y;
        public DragSample(TimeSpan time, double x, double y) { Time = time; X = x; Y = y; }
    }
    private bool _inertiaAnimating;
    private IDisposable? _inertiaFrame;
    private int _inertiaGen;
    private TimeSpan _lastInertiaTick = TimeSpan.MinValue;
    private double _inertiaVx;
    private double _inertiaVy;

    // Image switch transition (directional slide + crossfade).
    private Bitmap? _outgoingBitmap;
    private readonly List<Bitmap> _outgoingLevels = new();
    private bool _outgoingOwns;
    private int _outgoingWidth;
    private int _outgoingHeight;
    private double _outgoingFraction = 1.0;
    private ViewportTransform _outgoingTransform = new(1, 0, 0);
    private bool _transitionActive;
    private bool _transitionPrepared;
    private bool _pendingImageTransition;
    private int _transitionDirection;
    private double _transitionProgress = 1.0;
    private TimeSpan _transitionStart = TimeSpan.MinValue;
    private IDisposable? _transitionFrame;
    private int _transitionGen;
    private const double TransitionSeconds = 0.26;

    public event Action<double, bool>? ZoomChanged;

    /// <summary>Raised when the current preview bitmap is upscaled beyond its native resolution and a higher tier is available.</summary>
    public event Action? DetailRequested;

    /// <summary>Raised once per displayed bitmap when it is zoomed out far enough to need downscaled display levels.</summary>
    public event Action? PyramidRequested;

    public bool HasImage => _bitmap is not null && _imageWidth > 0 && _imageHeight > 0;
    public bool IsPlaceholder => _isPlaceholder;
    public bool IsFitMode => _fitMode;
    /// <summary>True only when the scaled image is larger than the stage on at least one axis (so dragging can pan).</summary>
    public bool IsZoomedBeyondViewport =>
        HasImage && _hasViewport && (_imageWidth * _transform.Scale > _viewportWidth + 0.5 || _imageHeight * _transform.Scale > _viewportHeight + 0.5);
    // Zoom is reported relative to full source pixels, so it stays stable when a lower-res preview is replaced by detail.
    public double ZoomPercent => _transform.Scale * Math.Max(0.01, _dpr) * _decodedFraction * 100.0;
    public Bitmap? Bitmap => _bitmap;
    public int ImageWidth => _imageWidth;
    public int ImageHeight => _imageHeight;
    public double ViewportWidth => _viewportWidth;
    public double ViewportHeight => _viewportHeight;
    public double Scale => _transform.Scale;
    public double Tx => _transform.Tx;
    public double Ty => _transform.Ty;

    internal bool IsTransitionActive => _transitionActive;
    internal double TransitionProgress => _transitionProgress;
    internal int TransitionDirection => _transitionDirection;
    internal bool HasOutgoingFrame => _outgoingBitmap is not null;
    internal int DisplayLevelCount => _levels.Count;

    public void Attach(DrawingSurfaceElement surface, UIRoot? root)
    {
        _surface = surface;
        _root = root;
        Invalidate();
    }

    public void Detach() => DetachCore(immediate: false);

    /// <summary>
    /// Detach and synchronously dispose every owned bitmap/pyramid level without waiting for a UI frame.
    /// Used when the host Activity/window is shutting down, where the frame clock may never tick again.
    /// </summary>
    public void DetachImmediate() => DetachCore(immediate: true);

    /// <summary>
    /// Begin an animated switch to a new image. Captures the currently displayed image as the outgoing slide/fade
    /// layer and returns ownership of the current visual to the transition. <paramref name="direction"/> is +1 for
    /// next (slide left), -1 for previous (slide right), or 0 for an appear/crossfade transition.
    /// </summary>
    public void BeginSwitch(int direction)
    {
        CancelMotion();
        _drag.End();
        _dragSamples.Clear();
        _multiTouch = false;
        _pinchActive = false;
        StopTransitionTimer();
        _transitionActive = false;
        bool hasCurrent = _bitmap is not null && _imageWidth > 0 && _imageHeight > 0;
        if (hasCurrent)
        {
            // A previous transition may still own an older outgoing layer; retire it before capturing the current visual.
            ReleaseOutgoing(immediate: false);
            _outgoingBitmap = _bitmap;
            _outgoingOwns = _ownsBitmap;
            _outgoingLevels.Clear();
            _outgoingLevels.AddRange(_levels);
            _outgoingTransform = _transform;
            _outgoingWidth = _imageWidth;
            _outgoingHeight = _imageHeight;
            _outgoingFraction = _decodedFraction;
            _bitmap = null;
            _levels.Clear();
            _ownsBitmap = false;
            _imageWidth = 0;
            _imageHeight = 0;
            _isPlaceholder = false;
            _canUpgradeDetail = false;
            _detailRequested = false;
        }
        _transitionDirection = Math.Sign(direction);
        _pendingImageTransition = true;
        _transitionPrepared = true;
        _transitionProgress = 0;
        Invalidate();
    }

    private void StartTransitionTimer()
    {
        StopTransitionTimer();
        _pendingImageTransition = false;
        _transitionPrepared = false;
        if (_root?.Clock is not { } clock)
        {
            _transitionActive = false;
            _transitionProgress = 1;
            ReleaseOutgoing(immediate: false);
            return;
        }
        _transitionActive = true;
        _transitionProgress = 0;
        _transitionStart = clock.Now;
        int gen = ++_transitionGen;
        _transitionFrame = clock.ScheduleFrame(() => OnTransitionFrame(gen));
    }

    private void OnTransitionFrame(int gen)
    {
        _transitionFrame = null;
        if (gen != _transitionGen || !_transitionActive) return;
        if (_root?.Clock is not { } clock)
        {
            FinishTransition();
            return;
        }
        double elapsed = (clock.Now - _transitionStart).TotalSeconds;
        double raw = Math.Clamp(elapsed / TransitionSeconds, 0.0, 1.0);
        // Cubic ease-out: immediate response, soft landing.
        _transitionProgress = 1.0 - Math.Pow(1.0 - raw, 3.0);
        Invalidate();
        if (raw >= 1.0)
        {
            FinishTransition();
            return;
        }
        _transitionFrame = clock.ScheduleFrame(() => OnTransitionFrame(gen));
    }

    private void FinishTransition()
    {
        StopTransitionTimer();
        _transitionActive = false;
        _transitionProgress = 1.0;
        ReleaseOutgoing(immediate: false);
        Invalidate();
    }

    private void StopTransitionTimer()
    {
        _transitionGen++;
        _transitionFrame?.Dispose();
        _transitionFrame = null;
        _transitionStart = TimeSpan.MinValue;
    }

    private void CancelTransition(bool immediate)
    {
        StopTransitionTimer();
        _transitionActive = false;
        _transitionProgress = 1.0;
        _pendingImageTransition = false;
        _transitionPrepared = false;
        ReleaseOutgoing(immediate);
    }

    private void ReleaseOutgoing(bool immediate)
    {
        if (_outgoingBitmap is not null)
        {
            if (_outgoingOwns)
            {
                if (immediate) TryDispose(_outgoingBitmap);
                else Retire(_outgoingBitmap);
            }
            _outgoingBitmap = null;
            _outgoingOwns = false;
        }
        foreach (var level in _outgoingLevels)
        {
            if (immediate) TryDispose(level);
            else Retire(level);
        }
        _outgoingLevels.Clear();
        _outgoingWidth = 0;
        _outgoingHeight = 0;
        _outgoingFraction = 1.0;
    }

    private void DetachCore(bool immediate)
    {
        CancelTransition(immediate);
        CancelMotion();
        _drag.End();
        _dragSamples.Clear();
        _activePointers.Clear();
        _multiTouch = false;
        _pinchActive = false;
        if (immediate)
        {
            FlushPendingRetires();
            DisposeCurrentOwned();
        }
        else
        {
            RetireCurrentOwned();
        }
        _bitmap = null;
        _imageWidth = 0;
        _imageHeight = 0;
        _ownsBitmap = false;
        _isPlaceholder = false;
        _canUpgradeDetail = false;
        _surface = null;
        _root = null;
    }

    private void RetireCurrentOwned()
    {
        if (_ownsBitmap) Retire(_bitmap);
        foreach (var level in _levels) Retire(level);
        _levels.Clear();
    }

    private void DisposeCurrentOwned()
    {
        if (_ownsBitmap && _bitmap is not null) TryDispose(_bitmap);
        foreach (var level in _levels) TryDispose(level);
        _levels.Clear();
        _ownsBitmap = false;
    }

    private void FlushPendingRetires()
    {
        if (_pendingRetire.Count == 0) return;
        foreach (var bitmap in _pendingRetire) TryDispose(bitmap);
        _pendingRetire.Clear();
    }

    private static void TryDispose(Bitmap? bitmap)
    {
        if (bitmap is null) return;
        try { bitmap.Dispose(); } catch { }
    }

    private void CancelZoomAnimation()
    {
        _zoomAnimGen++;
        _zoomFrame?.Dispose();
        _zoomFrame = null;
        _zoomAnimating = false;
        _zoomTarget = _transform;
        _lastZoomTick = TimeSpan.MinValue;
        _lastZoomNotify = TimeSpan.MinValue;
    }

    private void CancelMotion()
    {
        CancelZoomAnimation();
        CancelInertia();
    }

    private void CancelInertia()
    {
        _inertiaAnimating = false;
        _inertiaGen++;
        _inertiaFrame?.Dispose();
        _inertiaFrame = null;
        _lastInertiaTick = TimeSpan.MinValue;
        _inertiaVx = 0;
        _inertiaVy = 0;
    }

    public void SetStageTheme(bool light)
    {
        if (_lightStage == light) return;
        _lightStage = light;
        Invalidate();
    }

    /// <summary>Disposes a superseded owned bitmap after the next frame has replaced the display list that referenced it.</summary>
    private void Retire(Bitmap? old)
    {
        if (old is null || !_pendingRetire.Add(old)) return;
        if (_root?.Clock is { } clock)
        {
            clock.Schedule(TimeSpan.FromMilliseconds(80), () =>
            {
                if (_pendingRetire.Remove(old)) TryDispose(old);
            });
        }
        else
        {
            _pendingRetire.Remove(old);
            TryDispose(old);
        }
    }

    public void SetEmpty(Bitmap? placeholder = null)
    {
        bool fromSwitch = _transitionPrepared;
        _transitionPrepared = false;
        if (!fromSwitch) CancelTransition(immediate: false);
        CancelMotion();
        _activePointers.Clear();
        _multiTouch = false;
        _pinchActive = false;
        RetireCurrentOwned();
        // While switching images the outgoing layer keeps the stage populated; a cached placeholder would only flash.
        bool holdOutgoing = fromSwitch && _outgoingBitmap is not null;
        _bitmap = holdOutgoing ? null : placeholder;
        _imageWidth = holdOutgoing ? 0 : placeholder?.Width ?? 0;
        _imageHeight = holdOutgoing ? 0 : placeholder?.Height ?? 0;
        _ownsBitmap = false;
        _isPlaceholder = !holdOutgoing && placeholder is not null;
        _canUpgradeDetail = false;
        _detailRequested = false;
        _levelsRequested = false;
        _decodedFraction = 1.0;
        _fitMode = true;
        _needsFit = true;
        _drag.End();
        _zoomTarget = _transform;
        Invalidate();
    }

    /// <summary>
    /// Replace the displayed bitmap. Owned decoded bitmaps are retired safely after the next frame;
    /// shared thumbnail placeholders are never disposed here.
    /// </summary>
    public void SetImage(
        Bitmap bitmap,
        int width,
        int height,
        bool placeholder,
        bool preserveView = false,
        bool ownsBitmap = false,
        bool canUpgradeDetail = false,
        double decodedFraction = 1.0,
        IReadOnlyList<Bitmap>? levels = null,
        bool reusePreviousAsLevels = false)
    {
        double oldWidth = _imageWidth;
        double oldFraction = _decodedFraction;
        bool inherit = preserveView && reusePreviousAsLevels && _ownsBitmap && _bitmap is not null && !ReferenceEquals(_bitmap, bitmap);
        List<Bitmap>? inherited = null;
        if (inherit)
        {
            inherited = new List<Bitmap>();
            if (_bitmap is not null) inherited.Add(_bitmap);
            inherited.AddRange(_levels);
            _levels.Clear();
        }
        else
        {
            RetireCurrentOwned();
        }

        _bitmap = bitmap;
        _imageWidth = width;
        _imageHeight = height;
        _ownsBitmap = ownsBitmap;
        _isPlaceholder = placeholder;
        _canUpgradeDetail = canUpgradeDetail;
        _decodedFraction = decodedFraction > 0 ? decodedFraction : 1.0;
        if (!preserveView) _detailRequested = false;
        _levelsRequested = false;
        _drag.End();

        if (ownsBitmap)
        {
            var nextLevels = new List<Bitmap>();
            if (inherited is not null)
            {
                foreach (var lv in inherited)
                {
                    if (lv.Width < bitmap.Width && lv.Height < bitmap.Height) nextLevels.Add(lv);
                    else Retire(lv);
                }
            }
            if (levels is not null)
            {
                foreach (var lv in levels)
                {
                    if (!ReferenceEquals(lv, bitmap) && lv.Width < bitmap.Width && lv.Height < bitmap.Height) nextLevels.Add(lv);
                    else Retire(lv);
                }
            }
            nextLevels.Sort(static (a, b) => b.Width != a.Width ? b.Width.CompareTo(a.Width) : b.Height.CompareTo(a.Height));
            for (int i = nextLevels.Count - 1; i > 0; i--)
            {
                if (nextLevels[i].Width == nextLevels[i - 1].Width && nextLevels[i].Height == nextLevels[i - 1].Height)
                {
                    Retire(nextLevels[i]);
                    nextLevels.RemoveAt(i);
                }
            }
            _levels.AddRange(nextLevels);
        }
        else
        {
            if (inherited is not null) { foreach (var lv in inherited) Retire(lv); }
            if (levels is not null) { foreach (var lv in levels) Retire(lv); }
        }

        if (!preserveView)
        {
            CancelMotion();
            _fitMode = true;
            _needsFit = true;
        }
        else if (!reusePreviousAsLevels)
        {
            CancelMotion();
        }
        if (preserveView && oldWidth > 0 && bitmap.Width > 0)
        {
            // Keep the on-screen image rect stable when switching between preview/detail or pages of a
            // different decoded resolution: zoom percent is source-relative, so scale compensates by fractions.
            double factor = oldFraction > 0 && _decodedFraction > 0 ? oldFraction / _decodedFraction : oldWidth / bitmap.Width;
            if (Math.Abs(factor - 1.0) > 1e-9)
            {
                _transform = _transform with { Scale = _transform.Scale * factor };
                if (_zoomAnimating) _zoomTarget = _zoomTarget with { Scale = _zoomTarget.Scale * factor };
            }
        }
        RecalculateScales();
        if (_hasViewport)
        {
            if (_fitMode) _transform = ComputeFitTransform();
            else _transform = ViewportMath.Constrain(_transform with { Scale = Math.Clamp(_transform.Scale, _minScale, _maxScale) }, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
            _needsFit = false;
        }
        if (!_zoomAnimating)
        {
            _zoomTarget = _transform;
        }
        else
        {
            _zoomTarget = ViewportMath.Constrain(_zoomTarget with { Scale = Math.Clamp(_zoomTarget.Scale, _minScale, _maxScale) }, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        }
        if (!preserveView)
        {
            if (_transitionActive)
            {
                _pendingImageTransition = false;
                _transitionPrepared = false;
            }
            else if (_pendingImageTransition)
            {
                StartTransitionTimer();
            }
        }
        Invalidate();
        if (!preserveView)
        {
            // Before the first viewport measurement the fit transform is applied on the next paint; avoid reporting
            // a stale zoom percentage for one frame.
            if (_hasViewport) NotifyZoom(force: true);
        }
        else RequestDetailIfNeeded();
    }

    /// <summary>Swap the bitmap for an animation frame while keeping the current transform.</summary>
    public void SetAnimationFrame(Bitmap bitmap, int width, int height, bool ownsBitmap = true)
    {
        RetireCurrentOwned();
        _bitmap = bitmap;
        _imageWidth = width;
        _imageHeight = height;
        _ownsBitmap = ownsBitmap;
        _isPlaceholder = false;
        _canUpgradeDetail = false;
        _detailRequested = true;
        _levelsRequested = false;
        _decodedFraction = 1.0;
        Invalidate();
    }

    public void Fit()
    {
        if (!HasImage) return;
        if (_transitionActive) FinishTransition();
        CancelMotion();
        _fitMode = true;
        _needsFit = true;
        if (_hasViewport)
        {
            _transform = ComputeFitTransform();
            _needsFit = false;
        }
        _zoomTarget = _transform;
        Invalidate();
        NotifyZoom(force: true);
    }

    public void ActualSize()
    {
        if (!HasImage) return;
        if (_transitionActive) FinishTransition();
        CancelMotion();
        EnsureViewport();
        var target = ViewportMath.ScaleAt100Percent(_dpr) / Math.Max(1e-6, _decodedFraction);
        _transform = ViewportMath.CenterAtScale(_transform, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight, target);
        _transform = ViewportMath.Constrain(_transform, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        _fitMode = false;
        _needsFit = false;
        _zoomTarget = _transform;
        Invalidate();
        NotifyZoom(force: true);
    }

    public void ZoomBy(double factor)
    {
        if (!HasImage) return;
        if (_transitionActive) FinishTransition();
        CancelMotion();
        EnsureViewport();
        _transform = ViewportMath.ZoomAt(_transform, _viewportWidth / 2.0, _viewportHeight / 2.0, factor, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _minScale, _maxScale);
        _fitMode = false;
        _needsFit = false;
        _zoomTarget = _transform;
        Invalidate();
        NotifyZoom(force: true);
    }

    public void ToggleFitActual(double anchorX, double anchorY)
    {
        if (!HasImage) return;
        if (_transitionActive) FinishTransition();
        CancelMotion();
        EnsureViewport();
        var nearFit = _fitMode || Math.Abs(_transform.Scale - _fitScale) <= _fitScale * 0.015;
        if (nearFit)
        {
            var target = ViewportMath.ScaleAt100Percent(_dpr) / Math.Max(1e-6, _decodedFraction);
            _transform = ViewportMath.ZoomTo(_transform, target, anchorX, anchorY, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
            _fitMode = false;
        }
        else
        {
            _fitMode = true;
            _needsFit = true;
            _transform = ComputeFitTransform();
            _needsFit = false;
        }
        _zoomTarget = _transform;
        Invalidate();
        NotifyZoom(force: true);
    }

    /// <summary>
    /// Accumulates wheel input into a target transform and eases toward it once per frame so discrete wheel
    /// notches (and high-rate touchpad/precision wheels) produce smooth, coalesced zoom motion.
    /// </summary>
    public bool WheelAt(double x, double y, double deltaY)
    {
        if (!HasImage) return false;
        if (_transitionActive) FinishTransition();
        EnsureViewport();
        CancelInertia();
        var factor = ViewportMath.WheelFactor(deltaY);
        if (Math.Abs(factor - 1.0) < 1e-9) return true;
        if (!_zoomAnimating)
        {
            _zoomTarget = _transform;
            _zoomAnimating = true;
            _lastZoomTick = TimeSpan.MinValue;
            _lastZoomNotify = TimeSpan.MinValue;
        }
        else
        {
            _zoomTarget = ViewportMath.Constrain(_zoomTarget, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        }
        _zoomTarget = ViewportMath.ZoomAt(_zoomTarget, x, y, factor, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _minScale, _maxScale);
        _fitMode = false;
        _needsFit = false;
        NotifyZoom();
        ScheduleZoomTick();
        return true;
    }

    private void ScheduleZoomTick()
    {
        if (!_zoomAnimating) return;
        if (_zoomFrame is not null) return;
        if (_root?.Clock is not { } clock)
        {
            _transform = _zoomTarget;
            _zoomAnimating = false;
            Invalidate();
            NotifyZoom(force: true);
            return;
        }
        int gen = _zoomAnimGen;
        _zoomFrame = clock.ScheduleFrame(() => OnZoomFrame(gen));
    }

    private void OnZoomFrame(int gen)
    {
        _zoomFrame = null;
        if (gen != _zoomAnimGen || !_zoomAnimating) return;
        if (_root?.Clock is not { } clock)
        {
            _transform = _zoomTarget;
            _zoomAnimating = false;
            Invalidate();
            NotifyZoom(force: true);
            return;
        }
        var now = clock.Now;
        double dt = _lastZoomTick == TimeSpan.MinValue ? 1.0 / 60.0 : Math.Clamp((now - _lastZoomTick).TotalSeconds, 0.001, 0.05);
        _lastZoomTick = now;
        // Exponential ease-out with a 60 ms time constant: responsive start, settles in ~150-200 ms.
        const double tau = 0.06;
        double k = 1.0 - Math.Exp(-dt / tau);
        var cur = _transform;
        var target = _zoomTarget;
        double curLog = Math.Log(Math.Max(1e-9, cur.Scale));
        double targetLog = Math.Log(Math.Max(1e-9, target.Scale));
        double logScale = curLog + (targetLog - curLog) * k;
        double tx = cur.Tx + (target.Tx - cur.Tx) * k;
        double ty = cur.Ty + (target.Ty - cur.Ty) * k;
        bool done = Math.Abs(targetLog - logScale) < 0.0015 && Math.Abs(target.Tx - tx) < 0.35 && Math.Abs(target.Ty - ty) < 0.35;
        if (done)
        {
            _transform = target;
            _zoomAnimating = false;
            Invalidate();
            NotifyZoom(force: true);
            return;
        }
        _transform = ViewportMath.Constrain(new ViewportTransform(Math.Exp(logScale), tx, ty), _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        Invalidate();
        NotifyZoom();
        ScheduleZoomTick();
    }

    public void PointerDown(Element captureTarget, PointerEvent e)
    {
        if (!HasImage) return;
        if ((e.Button & PointerButtons.Left) == 0 && (e.Button & PointerButtons.Middle) == 0) return;
        if (_transitionActive) FinishTransition();
        _activePointers.Add(e.PointerId);
        CancelMotion();
        if (_activePointers.Count > 1 || _multiTouch)
        {
            _multiTouch = true;
            _drag.End();
            _dragSamples.Clear();
            return;
        }
        EnsureViewport();
        _drag.Begin(captureTarget, e, (_transform, e.Position.X, e.Position.Y));
        _dragSamples.Clear();
        AddDragSample(e.Timestamp, e.Position.X, e.Position.Y);
    }

    public bool PointerMove(PointerEvent e)
    {
        if (!_drag.IsActiveFor(e)) return false;
        var start = _drag.State;
        var dx = e.Position.X - start.StartX;
        var dy = e.Position.Y - start.StartY;
        var next = start.Start with { Tx = start.Start.Tx + dx, Ty = start.Start.Ty + dy };
        _transform = ViewportMath.Constrain(next, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        bool wasFit = _fitMode;
        _fitMode = false;
        _needsFit = false;
        AddDragSample(e.Timestamp, e.Position.X, e.Position.Y);
        Invalidate();
        if (wasFit) NotifyZoom();
        return true;
    }

    public bool PointerUp(PointerEvent e)
    {
        _activePointers.Remove(e.PointerId);
        if (_activePointers.Count == 0 && !_pinchActive) _multiTouch = false;
        if (!_drag.IsActiveFor(e)) return false;
        var (vx, vy) = ComputeDragVelocity(e.Timestamp);
        _drag.EndIfMatches(e);
        if (!_multiTouch) StartInertia(vx, vy);
        NotifyZoom();
        return true;
    }

    public void PointerCancel(PointerEvent e)
    {
        _activePointers.Remove(e.PointerId);
        if (_activePointers.Count == 0 && !_pinchActive) _multiTouch = false;
        if (_drag.IsActiveFor(e)) _drag.End();
        _dragSamples.Clear();
    }

    public void CancelDrag()
    {
        _drag.End();
        _dragSamples.Clear();
        _activePointers.Clear();
        _multiTouch = false;
        _pinchActive = false;
        CancelInertia();
    }

    /// <summary>
    /// Two-finger pinch zoom (and two-finger pan from focus movement) around a stage-local anchor.
    /// <paramref name="scale"/> is the cumulative gesture scale relative to the start of the gesture
    /// (1.0 at start); AwAUI's DeltaScale is an additive difference of cumulative scale, so ratios are
    /// derived from the cumulative value to keep multi-step pinch zoom exact.
    /// </summary>
    public void Pinch(double focusX, double focusY, double scale, GesturePhase phase)
    {
        if (!HasImage) return;
        EnsureViewport();
        if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0.001) scale = _pinchLastScale;
        if (phase == GesturePhase.Started)
        {
            if (_transitionActive) FinishTransition();
            CancelMotion();
            _drag.End();
            _dragSamples.Clear();
            _multiTouch = true;
            _pinchActive = true;
            _pinchLastX = focusX;
            _pinchLastY = focusY;
            _pinchLastScale = 1.0;
            ApplyPinchScale(focusX, focusY, scale);
            _pinchLastScale = scale;
            _fitMode = false;
            _needsFit = false;
            Invalidate();
            NotifyZoom();
        }
        else if (phase == GesturePhase.Changed)
        {
            double dx = focusX - _pinchLastX;
            double dy = focusY - _pinchLastY;
            _pinchLastX = focusX;
            _pinchLastY = focusY;
            if (Math.Abs(dx) > 0.001 || Math.Abs(dy) > 0.001)
                _transform = _transform with { Tx = _transform.Tx + dx, Ty = _transform.Ty + dy };
            ApplyPinchScale(focusX, focusY, scale);
            _pinchLastScale = scale;
            _transform = ViewportMath.Constrain(_transform, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
            _fitMode = false;
            _needsFit = false;
            Invalidate();
            NotifyZoom();
        }
        else
        {
            _pinchActive = false;
            _pinchLastScale = 1.0;
            if (_activePointers.Count == 0) _multiTouch = false;
            NotifyZoom(force: true);
        }
    }

    private void ApplyPinchScale(double x, double y, double scale)
    {
        if (_pinchLastScale <= 0.0001) return;
        double factor = scale / _pinchLastScale;
        if (factor <= 0.05 || Math.Abs(factor - 1.0) < 1e-9) return;
        _transform = ViewportMath.ZoomAt(_transform, x, y, factor, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _minScale, _maxScale);
    }

    private void AddDragSample(TimeSpan time, double x, double y)
    {
        if (time == TimeSpan.Zero) time = _root?.Clock?.Now ?? TimeSpan.Zero;
        _dragSamples.Add(new DragSample(time, x, y));
        var cutoff = time - TimeSpan.FromMilliseconds(120);
        int remove = 0;
        while (remove < _dragSamples.Count - 2 && _dragSamples[remove].Time < cutoff) remove++;
        if (remove > 0) _dragSamples.RemoveRange(0, remove);
        while (_dragSamples.Count > 24) _dragSamples.RemoveAt(0);
    }

    private (double Vx, double Vy) ComputeDragVelocity(TimeSpan upTime)
    {
        if (_dragSamples.Count < 2) return (0, 0);
        var last = _dragSamples[^1];
        var first = _dragSamples[0];
        if (upTime == TimeSpan.Zero) upTime = last.Time;
        if (upTime - last.Time > TimeSpan.FromMilliseconds(90)) return (0, 0);
        double dt = (last.Time - first.Time).TotalSeconds;
        if (dt < 0.008) return (0, 0);
        return ((last.X - first.X) / dt, (last.Y - first.Y) / dt);
    }

    private void StartInertia(double vx, double vy)
    {
        if (!_hasViewport) return;
        double speed = Math.Sqrt(vx * vx + vy * vy);
        if (double.IsNaN(speed) || double.IsInfinity(speed) || speed < 140) return;
        if (speed > 6000)
        {
            vx *= 6000 / speed;
            vy *= 6000 / speed;
        }
        CancelInertia();
        if (_root?.Clock is not { } clock) return;
        _inertiaVx = vx;
        _inertiaVy = vy;
        _inertiaAnimating = true;
        _lastInertiaTick = TimeSpan.MinValue;
        int gen = ++_inertiaGen;
        _inertiaFrame = clock.ScheduleFrame(() => OnInertiaFrame(gen));
    }

    private void OnInertiaFrame(int gen)
    {
        _inertiaFrame = null;
        if (gen != _inertiaGen || !_inertiaAnimating) return;
        if (_root?.Clock is not { } clock)
        {
            _inertiaAnimating = false;
            return;
        }
        var now = clock.Now;
        double dt = _lastInertiaTick == TimeSpan.MinValue ? 1.0 / 60.0 : Math.Clamp((now - _lastInertiaTick).TotalSeconds, 0.001, 0.05);
        _lastInertiaTick = now;
        double nextTx = _transform.Tx + _inertiaVx * dt;
        double nextTy = _transform.Ty + _inertiaVy * dt;
        var constrained = ViewportMath.Constrain(_transform with { Tx = nextTx, Ty = nextTy }, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        if (Math.Abs(constrained.Tx - nextTx) > 0.01) _inertiaVx = 0;
        else _inertiaVx *= Math.Exp(-dt / 0.28);
        if (Math.Abs(constrained.Ty - nextTy) > 0.01) _inertiaVy = 0;
        else _inertiaVy *= Math.Exp(-dt / 0.28);
        _transform = constrained;
        _fitMode = false;
        _needsFit = false;
        Invalidate();
        double speed = Math.Sqrt(_inertiaVx * _inertiaVx + _inertiaVy * _inertiaVy);
        if (speed < 24)
        {
            _inertiaAnimating = false;
            return;
        }
        int nextGen = _inertiaGen;
        _inertiaFrame = clock.ScheduleFrame(() => OnInertiaFrame(nextGen));
    }

    public void OnPaint(DrawingSurfacePaintContext ctx)
    {
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        dc.FillRect(box, _lightStage ? Color.FromRgb(232, 235, 240) : Color.FromRgb(14, 16, 19));
        double vw = box.Width, vh = box.Height;
        double dpr = ctx.Scale > 0 ? ctx.Scale : 1.0;
        bool hasIncoming = _bitmap is not null && _imageWidth > 0 && _imageHeight > 0;

        if (hasIncoming)
        {
            bool viewportChanged = !_hasViewport || Math.Abs(vw - _viewportWidth) > 0.1 || Math.Abs(vh - _viewportHeight) > 0.1 || Math.Abs(dpr - _dpr) > 0.001;
            if (viewportChanged)
            {
                _viewportWidth = vw;
                _viewportHeight = vh;
                _dpr = dpr;
                _hasViewport = vw > 0 && vh > 0;
                RecalculateScales();
                if (_hasViewport)
                {
                    if (_fitMode || _needsFit)
                    {
                        _transform = ComputeFitTransform();
                        _needsFit = false;
                    }
                    else
                    {
                        _transform = ViewportMath.Constrain(_transform, vw, vh, _imageWidth, _imageHeight);
                    }
                }
                if (_zoomAnimating)
                {
                    _zoomTarget = ViewportMath.Constrain(_zoomTarget with { Scale = Math.Clamp(_zoomTarget.Scale, _minScale, _maxScale) }, vw, vh, _imageWidth, _imageHeight);
                }
                else
                {
                    _zoomTarget = _transform;
                }
                ScheduleZoomNotification();
            }
        }
        else if (_hasViewport && _needsFit)
        {
            // Fit was requested while the viewport stayed the same (e.g. placeholder replaced by SetEmpty):
            // apply it before the first paint so the image never appears at a stale transform.
            RecalculateScales();
            _transform = _fitMode
                ? ComputeFitTransform()
                : ViewportMath.Constrain(_transform, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
            _needsFit = false;
            if (!_zoomAnimating) _zoomTarget = _transform;
            ScheduleZoomNotification();
        }

        // While the next image decodes, keep the previous image on screen instead of flashing the background.
        if (!hasIncoming)
        {
            if (_outgoingBitmap is not null && _outgoingWidth > 0 && _outgoingHeight > 0)
                DrawImageLayer(dc, box, _outgoingBitmap, _outgoingLevels, _outgoingWidth, _outgoingHeight, _outgoingTransform, 0, 0, 1f, dpr, shadow: true);
            return;
        }

        if (_transitionActive && _transitionProgress < 1.0)
        {
            double p = Math.Clamp(_transitionProgress, 0.0, 1.0);
            double dir = _transitionDirection;
            double span = vw * 0.30;
            double inDx = dir * span * (1.0 - p);
            float inAlpha = (float)Math.Clamp(p * 2.1, 0.0, 1.0);
            // Opening an image fades it in with a subtle settle; navigating slides horizontally.
            double inScale = dir == 0 ? 0.985 + 0.015 * p : 1.0;
            if (_outgoingBitmap is not null && _outgoingWidth > 0 && _outgoingHeight > 0)
            {
                double outDx = -dir * span * p;
                float outAlpha = (float)Math.Clamp(1.0 - p * 1.3, 0.0, 1.0);
                if (outAlpha > 0.001)
                    DrawImageLayer(dc, box, _outgoingBitmap, _outgoingLevels, _outgoingWidth, _outgoingHeight, _outgoingTransform, outDx, 0, outAlpha, dpr, shadow: false);
            }
            DrawImageLayer(dc, box, _bitmap!, _levels, _imageWidth, _imageHeight, _transform, inDx, 0, inAlpha, dpr, shadow: true, scaleOverride: inScale);
            return;
        }

        DrawImageLayer(dc, box, _bitmap!, _levels, _imageWidth, _imageHeight, _transform, 0, 0, 1f, dpr, shadow: true);
    }

    private void DrawImageLayer(
        DrawingContext dc,
        Rect box,
        Bitmap baseBitmap,
        IReadOnlyList<Bitmap> levels,
        int width,
        int height,
        ViewportTransform transform,
        double dx,
        double dy,
        float opacity,
        double dpr,
        bool shadow,
        double scaleOverride = 1.0)
    {
        double fullW = width * transform.Scale;
        double fullH = height * transform.Scale;
        if (fullW < 0.5 || fullH < 0.5) return;
        double cx = box.Left + transform.Tx + fullW / 2.0 + dx;
        double cy = box.Top + transform.Ty + fullH / 2.0 + dy;
        double w = fullW * scaleOverride;
        double h = fullH * scaleOverride;
        var dest = new Rect((float)(cx - w / 2.0), (float)(cy - h / 2.0), (float)w, (float)h);
        if (shadow)
        {
            byte alpha = (byte)Math.Round((_lightStage ? 26 : 70) * opacity);
            if (alpha > 0)
                dc.FillRect(new Rect(dest.X - 1, dest.Y + 3, dest.Width + 2, dest.Height + 4), Color.FromRgba(0, 0, 0, alpha));
        }
        var bitmap = SelectDisplayBitmap(baseBitmap, levels, w, dpr);
        if (opacity >= 0.999f) dc.DrawImage(bitmap, dest, ImageSampling.Linear);
        else dc.DrawImage(bitmap, dest, ImageSampling.Linear, opacity);
    }

    /// <summary>
    /// Picks the smallest available bitmap that is still at least as wide as the device target, so the stage
    /// always downsamples (never upscales a half-size mip) and stays below AwAUI's sqrt(2) mip threshold.
    /// </summary>
    internal static Bitmap SelectDisplayBitmap(Bitmap baseBitmap, IReadOnlyList<Bitmap> levels, double displayLogicalWidth, double dpr)
    {
        if (displayLogicalWidth <= 0 || dpr <= 0) return baseBitmap;
        double targetWidth = displayLogicalWidth * dpr;
        Bitmap? best = null;
        double bestWidth = double.MaxValue;
        if (baseBitmap.Width >= targetWidth)
        {
            best = baseBitmap;
            bestWidth = baseBitmap.Width;
        }
        foreach (var level in levels)
        {
            if (level.Width >= targetWidth && level.Width < bestWidth)
            {
                best = level;
                bestWidth = level.Width;
            }
        }
        return best ?? baseBitmap;
    }

    /// <summary>Replaces display pyramid levels for a still-current owned bitmap (UI thread). Stale levels are disposed.</summary>
    public void AttachDisplayLevels(Bitmap owner, IReadOnlyList<Bitmap> levels)
    {
        bool matches = _ownsBitmap && ReferenceEquals(_bitmap, owner);
        if (!matches)
        {
            foreach (var level in levels) Retire(level);
            return;
        }
        var next = new List<Bitmap>();
        foreach (var level in levels)
        {
            if (!ReferenceEquals(level, owner) && level.Width < owner.Width && level.Height < owner.Height) next.Add(level);
            else Retire(level);
        }
        next.Sort(static (a, b) => b.Width != a.Width ? b.Width.CompareTo(a.Width) : b.Height.CompareTo(a.Height));
        for (int i = next.Count - 1; i > 0; i--)
        {
            if (next[i].Width == next[i - 1].Width && next[i].Height == next[i - 1].Height)
            {
                Retire(next[i]);
                next.RemoveAt(i);
            }
        }
        foreach (var old in _levels) Retire(old);
        _levels.Clear();
        _levels.AddRange(next);
        Invalidate();
    }

    /// <summary>
    /// Initial decode budget sized to the current stage viewport (device pixels × oversampling) instead of a
    /// fixed 8 MP / 3 MP budget; zooming later upgrades to DisplayPixels detail on demand.
    /// </summary>
    public long PreviewDecodeBudget() => PreviewDecodeBudget(AppLimits.PreviewPixels);

    public long PreviewDecodeBudget(long maximumPixels)
    {
        double width = _hasViewport && _viewportWidth > 0 ? _viewportWidth : 1600;
        double height = _hasViewport && _viewportHeight > 0 ? _viewportHeight : 1000;
        double dpr = _dpr > 0 ? _dpr : 1.0;
        double physical = width * height * dpr * dpr * 1.75;
        bool mobile = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser();
        long minimum = mobile ? 1_000_000 : 1_500_000;
        long maximum = Math.Max(minimum, maximumPixels);
        return Math.Clamp((long)Math.Ceiling(physical), minimum, maximum);
    }

    private void EnsureViewport()
    {
        if (!_hasViewport) return;
        RecalculateScales();
    }

    private ViewportTransform ComputeFitTransform()
    {
        if (_imageWidth <= 0 || _imageHeight <= 0 || _viewportWidth <= 0 || _viewportHeight <= 0) return _transform;
        double sourceW = _imageWidth / Math.Max(1e-6, _decodedFraction);
        double sourceH = _imageHeight / Math.Max(1e-6, _decodedFraction);
        double sourceScale = ViewportMath.FitScale(_viewportWidth, _viewportHeight, sourceW, sourceH, _dpr);
        double bitmapScale = sourceScale / Math.Max(1e-6, _decodedFraction);
        return ViewportMath.Center(_viewportWidth, _viewportHeight, _imageWidth, _imageHeight, bitmapScale);
    }

    private void RecalculateScales()
    {
        if (_imageWidth <= 0 || _imageHeight <= 0 || !_hasViewport) return;
        double fraction = Math.Max(1e-6, _decodedFraction);
        double sourceW = _imageWidth / fraction;
        double sourceH = _imageHeight / fraction;
        double fitSource = ViewportMath.FitScale(_viewportWidth, _viewportHeight, sourceW, sourceH, _dpr);
        _fitScale = fitSource / fraction;
        double scale100 = ViewportMath.ScaleAt100Percent(_dpr) / fraction;
        _minScale = Math.Min(_fitScale, scale100 * ViewportMath.MinZoomFactor);
        _maxScale = scale100 * ViewportMath.MaxZoomFactor;
    }

    private void Invalidate() => _surface?.InvalidatePaint();

    private void NotifyZoom(bool force = false)
    {
        if (!HasImage) return;
        RequestDetailIfNeeded();
        RequestDisplayLevelsIfNeeded();
        var percent = ZoomPercent;
        int rounded = (int)Math.Round(percent * 10);
        if (!force && rounded == _lastZoomPercent && _fitMode == _lastFitMode) return;
        if (!force && _zoomAnimating && _root?.Clock is { } clock)
        {
            var now = clock.Now;
            if (_lastZoomNotify != TimeSpan.MinValue && now - _lastZoomNotify < TimeSpan.FromMilliseconds(45)) return;
            _lastZoomNotify = now;
        }
        _lastZoomPercent = rounded;
        _lastFitMode = _fitMode;
        ZoomChanged?.Invoke(percent, _fitMode);
    }

    private void RequestDetailIfNeeded()
    {
        if (!_canUpgradeDetail || _detailRequested || !HasImage || !_hasViewport || _decodedFraction <= 0) return;
        // Physical magnification of the decoded preview bitmap: > 1.15 means it is visibly upscaled on screen.
        double ratio = _transform.Scale * _dpr;
        if (ratio > 1.15)
        {
            _detailRequested = true;
            DetailRequested?.Invoke();
        }
    }

    /// <summary>
    /// Fit and 100% viewing keep only the base bitmap; mild downsampling (1.4–2×) is handled by the renderer's
    /// bounded mip cache. Build a dense pyramid only after deep zoom-out (&gt;2×) where repeated mip construction
    /// would otherwise become expensive.
    /// </summary>
    private void RequestDisplayLevelsIfNeeded()
    {
        if (_levelsRequested || !_ownsBitmap || _bitmap is null || _levels.Count > 0 || !_hasViewport) return;
        double physicalWidth = _imageWidth * _transform.Scale * Math.Max(0.01, _dpr);
        if (physicalWidth <= 0) return;
        if (_bitmap.Width <= physicalWidth * 2.0) return;
        _levelsRequested = true;
        PyramidRequested?.Invoke();
    }

    private void ScheduleZoomNotification()
    {
        var root = _root;
        if (root?.Clock is null) return;
        root.Clock.Schedule(TimeSpan.Zero, () => NotifyZoom());
    }
}
