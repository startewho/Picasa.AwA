using System;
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

    public event Action<double, bool>? ZoomChanged;

    /// <summary>Raised when the current preview bitmap is upscaled beyond its native resolution and a higher tier is available.</summary>
    public event Action? DetailRequested;

    public bool HasImage => _bitmap is not null && _imageWidth > 0 && _imageHeight > 0;
    public bool IsPlaceholder => _isPlaceholder;
    public bool IsFitMode => _fitMode;
    public double ZoomPercent => ViewportMath.ZoomPercent(_transform.Scale, _dpr);
    public Bitmap? Bitmap => _bitmap;
    public int ImageWidth => _imageWidth;
    public int ImageHeight => _imageHeight;
    public double ViewportWidth => _viewportWidth;
    public double ViewportHeight => _viewportHeight;
    public double Scale => _transform.Scale;
    public double Tx => _transform.Tx;
    public double Ty => _transform.Ty;

    public void Attach(DrawingSurfaceElement surface, UIRoot? root)
    {
        _surface = surface;
        _root = root;
        Invalidate();
    }

    public void Detach()
    {
        _drag.End();
        var old = _ownsBitmap ? _bitmap : null;
        _bitmap = null;
        _imageWidth = 0;
        _imageHeight = 0;
        _ownsBitmap = false;
        _isPlaceholder = false;
        _canUpgradeDetail = false;
        Retire(old);
        _surface = null;
        _root = null;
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
        if (old is null) return;
        if (_root?.Clock is { } clock)
        {
            clock.Schedule(TimeSpan.FromMilliseconds(80), () =>
            {
                try { old.Dispose(); } catch { }
            });
        }
        else
        {
            try { old.Dispose(); } catch { }
        }
    }

    public void SetEmpty(Bitmap? placeholder = null)
    {
        if (_ownsBitmap && !ReferenceEquals(_bitmap, placeholder)) Retire(_bitmap);
        _bitmap = placeholder;
        _imageWidth = placeholder?.Width ?? 0;
        _imageHeight = placeholder?.Height ?? 0;
        _ownsBitmap = false;
        _isPlaceholder = placeholder is not null;
        _canUpgradeDetail = false;
        _detailRequested = false;
        _decodedFraction = 1.0;
        _fitMode = true;
        _needsFit = true;
        _drag.End();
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
        double decodedFraction = 1.0)
    {
        if (_ownsBitmap && !ReferenceEquals(_bitmap, bitmap)) Retire(_bitmap);
        _bitmap = bitmap;
        _imageWidth = width;
        _imageHeight = height;
        _ownsBitmap = ownsBitmap;
        _isPlaceholder = placeholder;
        _canUpgradeDetail = canUpgradeDetail;
        _decodedFraction = decodedFraction > 0 ? decodedFraction : 1.0;
        if (!preserveView) _detailRequested = false;
        _drag.End();
        if (!preserveView)
        {
            _fitMode = true;
            _needsFit = true;
        }
        RecalculateScales();
        if (_hasViewport)
        {
            if (_fitMode) _transform = ViewportMath.FitTransform(_viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _dpr);
            else _transform = ViewportMath.Constrain(_transform with { Scale = Math.Clamp(_transform.Scale, _minScale, _maxScale) }, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
            _needsFit = false;
        }
        Invalidate();
        if (!preserveView) NotifyZoom(force: true);
        else RequestDetailIfNeeded();
    }

    /// <summary>Swap the bitmap for an animation frame while keeping the current transform.</summary>
    public void SetAnimationFrame(Bitmap bitmap, int width, int height, bool ownsBitmap = true)
    {
        if (_ownsBitmap && !ReferenceEquals(_bitmap, bitmap)) Retire(_bitmap);
        _bitmap = bitmap;
        _imageWidth = width;
        _imageHeight = height;
        _ownsBitmap = ownsBitmap;
        _isPlaceholder = false;
        _canUpgradeDetail = false;
        _detailRequested = true;
        _decodedFraction = 1.0;
        Invalidate();
    }

    public void Fit()
    {
        if (!HasImage) return;
        _fitMode = true;
        _needsFit = true;
        if (_hasViewport)
        {
            _transform = ViewportMath.FitTransform(_viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _dpr);
            _needsFit = false;
        }
        Invalidate();
        NotifyZoom(force: true);
    }

    public void ActualSize()
    {
        if (!HasImage) return;
        EnsureViewport();
        var target = ViewportMath.ScaleAt100Percent(_dpr);
        _transform = ViewportMath.CenterAtScale(_transform, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight, target);
        _transform = ViewportMath.Constrain(_transform, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        _fitMode = false;
        _needsFit = false;
        Invalidate();
        NotifyZoom(force: true);
    }

    public void ZoomBy(double factor)
    {
        if (!HasImage) return;
        EnsureViewport();
        _transform = ViewportMath.ZoomAt(_transform, _viewportWidth / 2.0, _viewportHeight / 2.0, factor, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _minScale, _maxScale);
        _fitMode = false;
        _needsFit = false;
        Invalidate();
        NotifyZoom();
    }

    public void ToggleFitActual(double anchorX, double anchorY)
    {
        if (!HasImage) return;
        EnsureViewport();
        var nearFit = _fitMode || Math.Abs(_transform.Scale - _fitScale) <= _fitScale * 0.015;
        if (nearFit)
        {
            var target = ViewportMath.ScaleAt100Percent(_dpr);
            _transform = ViewportMath.ZoomTo(_transform, target, anchorX, anchorY, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
            _fitMode = false;
        }
        else
        {
            _fitMode = true;
            _needsFit = true;
            _transform = ViewportMath.FitTransform(_viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _dpr);
            _needsFit = false;
        }
        Invalidate();
        NotifyZoom(force: true);
    }

    public bool WheelAt(double x, double y, double deltaY)
    {
        if (!HasImage) return false;
        EnsureViewport();
        var factor = ViewportMath.WheelFactor(deltaY);
        _transform = ViewportMath.ZoomAt(_transform, x, y, factor, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _minScale, _maxScale);
        _fitMode = false;
        _needsFit = false;
        Invalidate();
        NotifyZoom();
        return true;
    }

    public void PointerDown(Element captureTarget, PointerEvent e)
    {
        if (!HasImage) return;
        if ((e.Button & PointerButtons.Left) == 0 && (e.Button & PointerButtons.Middle) == 0) return;
        EnsureViewport();
        _drag.Begin(captureTarget, e, (_transform, e.Position.X, e.Position.Y));
    }

    public bool PointerMove(PointerEvent e)
    {
        if (!_drag.IsActiveFor(e)) return false;
        var start = _drag.State;
        var dx = e.Position.X - start.StartX;
        var dy = e.Position.Y - start.StartY;
        var next = start.Start with { Tx = start.Start.Tx + dx, Ty = start.Start.Ty + dy };
        _transform = ViewportMath.Constrain(next, _viewportWidth, _viewportHeight, _imageWidth, _imageHeight);
        _fitMode = false;
        _needsFit = false;
        Invalidate();
        return true;
    }

    public bool PointerUp(PointerEvent e)
    {
        if (!_drag.IsActiveFor(e)) return false;
        _drag.EndIfMatches(e);
        NotifyZoom();
        return true;
    }

    public void CancelDrag() => _drag.End();

    public void OnPaint(DrawingSurfacePaintContext ctx)
    {
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        dc.FillRect(box, _lightStage ? Color.FromRgb(232, 235, 240) : Color.FromRgb(14, 16, 19));
        if (_bitmap is null || _imageWidth <= 0 || _imageHeight <= 0) return;

        double vw = box.Width, vh = box.Height;
        double dpr = ctx.Scale > 0 ? ctx.Scale : 1.0;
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
                    _transform = ViewportMath.FitTransform(vw, vh, _imageWidth, _imageHeight, _dpr);
                    _needsFit = false;
                }
                else
                {
                    _transform = ViewportMath.Constrain(_transform, vw, vh, _imageWidth, _imageHeight);
                }
            }
            ScheduleZoomNotification();
        }

        var x = box.Left + _transform.Tx;
        var y = box.Top + _transform.Ty;
        double w = _imageWidth * _transform.Scale;
        double h = _imageHeight * _transform.Scale;
        if (w < 0.5 || h < 0.5) return;
        var dest = new Rect((float)x, (float)y, (float)w, (float)h);
        dc.FillRect(new Rect(dest.X - 1, dest.Y + 3, dest.Width + 2, dest.Height + 2), Color.FromRgba(0, 0, 0, _lightStage ? (byte)26 : (byte)70));
        dc.DrawImage(_bitmap, dest, ImageSampling.Linear);
    }

    private void EnsureViewport()
    {
        if (!_hasViewport) return;
        RecalculateScales();
    }

    private void RecalculateScales()
    {
        if (_imageWidth <= 0 || _imageHeight <= 0 || !_hasViewport) return;
        _fitScale = ViewportMath.FitScale(_viewportWidth, _viewportHeight, _imageWidth, _imageHeight, _dpr);
        _minScale = ViewportMath.MinScale(_fitScale, _dpr);
        _maxScale = ViewportMath.MaxScale(_dpr);
    }

    private void Invalidate() => _surface?.InvalidatePaint();

    private void NotifyZoom(bool force = false)
    {
        if (!HasImage) return;
        var percent = ZoomPercent;
        int rounded = (int)Math.Round(percent * 10);
        if (force || rounded != _lastZoomPercent || _fitMode != _lastFitMode)
        {
            _lastZoomPercent = rounded;
            _lastFitMode = _fitMode;
            ZoomChanged?.Invoke(percent, _fitMode);
        }
        RequestDetailIfNeeded();
    }

    private void RequestDetailIfNeeded()
    {
        if (!_canUpgradeDetail || _detailRequested || !HasImage || !_hasViewport || _decodedFraction <= 0) return;
        // Physical magnification of the decoded bitmap: > 1.15 means it is visibly upscaled on screen.
        double ratio = (_transform.Scale * _dpr) / _decodedFraction;
        if (ratio > 1.15)
        {
            _detailRequested = true;
            DetailRequested?.Invoke();
        }
    }

    private void ScheduleZoomNotification()
    {
        var root = _root;
        if (root?.Clock is null) return;
        root.Clock.Schedule(TimeSpan.Zero, () => NotifyZoom());
    }
}
