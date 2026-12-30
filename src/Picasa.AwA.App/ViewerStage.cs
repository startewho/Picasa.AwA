using System;
using System.Collections.Generic;
using AwA.Arc;
using AwAUI;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

/// <summary>Custom-painted image stage. Gestures mutate StageController and invalidate paint; no component rebuilds occur.</summary>
internal sealed class ViewerStage : Component
{
    private readonly Ref<Element> _surfaceRef = new();
    private readonly Action<DrawingSurfacePaintContext> _draw;
    private readonly Action<PointerEvent> _pointerDown;
    private readonly Action<PointerEvent> _pointerMove;
    private readonly Action<PointerEvent> _pointerUp;
    private readonly Action<PointerEvent> _pointerCancel;
    private readonly Action<PointerEvent> _doubleClick;
    private readonly Action<WheelEvent> _wheel;
    private readonly Action<PinchEvent> _pinch;
    private readonly Action<SmartMagnifyEvent> _smartMagnify;
    private readonly Action<PointerEvent> _stagePointerDown;
    private readonly PinchGestureRecognizer _pinchRecognizer = new();
    private readonly HashSet<long> _touchPointers = new();
    private long _swipePointer = -1;
    private double _swipeStartX;
    private double _swipeStartY;
    private TimeSpan _swipeStartTime;
    private bool _swipeBlocked;
    private long _mouseDownPointer = -1;
    private double _mouseDownX;
    private double _mouseDownY;
    private bool _mouseMoved;
    private bool _mouseDownLeft;
    private AppStore? _store;
    private DrawingSurfaceElement? _surface;

    public ViewerStage()
    {
        _draw = OnPaint;
        _pointerDown = OnPointerDown;
        _pointerMove = OnPointerMove;
        _pointerUp = OnPointerUp;
        _pointerCancel = OnPointerCancel;
        _doubleClick = OnDoubleClick;
        _wheel = OnWheel;
        _pinch = OnPinch;
        _smartMagnify = OnSmartMagnify;
        _stagePointerDown = OnStagePointerDown;
    }

    protected override void OnMount()
    {
        base.OnMount();
        _surface = _surfaceRef.Current as DrawingSurfaceElement;
        if (_surface is not null)
        {
            _surface.AddGestureRecognizer(_pinchRecognizer);
            _store?.Stage.Attach(_surface, Root);
        }
        _surface?.Focus();
    }

    protected override void OnUnmount()
    {
        if (_surface is not null) _surface.RemoveGestureRecognizer(_pinchRecognizer);
        _store?.Stage.Detach();
        _surface = null;
        base.OnUnmount();
    }

    protected override Node Build()
    {
        _store = Use<AppStore>();
        return new Div
        {
            Class = "stage",
            OnPointerDown = _stagePointerDown,
            Children =
            [
                new DrawingSurface
                {
                    Ref = _surfaceRef,
                    Class = "stage-surface",
                    TabIndex = 0,
                    Draw = _draw,
                    ClipToBounds = true,
                    OnPointerDown = _pointerDown,
                    OnPointerMove = _pointerMove,
                    OnPointerUp = _pointerUp,
                    OnPointerCancel = _pointerCancel,
                    OnDoubleClick = _doubleClick,
                    OnWheel = _wheel,
                    OnPinch = _pinch,
                    OnSmartMagnify = _smartMagnify,
                },
                new StageOverlay(),
            ],
        };
    }

    private void OnStagePointerDown(PointerEvent e)
    {
        if ((e.Button & PointerButtons.Right) == 0 || _store is null) return;
        var item = _store.ActiveItem();
        _store.OpenContextMenu(item is not null ? ContextMenuKind.Item : ContextMenuKind.ViewerBackground, item, e.Position.X, e.Position.Y);
        e.PreventDefault();
        e.StopPropagation();
    }

    private void OnPaint(DrawingSurfacePaintContext ctx) => _store?.Stage.OnPaint(ctx);

    private void OnPointerDown(PointerEvent e)
    {
        if (_store is null || _surface is null) return;
        if (e.PointerType == PointerType.Touch)
        {
            _mouseDownPointer = -1;
            _mouseDownLeft = false;
            _mouseMoved = false;
            if (_touchPointers.Count == 0)
            {
                _touchPointers.Add(e.PointerId);
                _swipePointer = e.PointerId;
                _swipeStartX = e.Position.X;
                _swipeStartY = e.Position.Y;
                _swipeStartTime = e.Timestamp;
                _swipeBlocked = false;
            }
            else
            {
                _touchPointers.Add(e.PointerId);
                _swipeBlocked = true;
            }
        }
        else
        {
            _touchPointers.Clear();
            _swipePointer = -1;
            _swipeBlocked = false;
            if ((e.Button & PointerButtons.Left) != 0)
            {
                _mouseDownPointer = e.PointerId;
                _mouseDownX = e.Position.X;
                _mouseDownY = e.Position.Y;
                _mouseMoved = false;
                _mouseDownLeft = true;
            }
            else
            {
                _mouseDownPointer = -1;
                _mouseDownLeft = false;
                _mouseMoved = false;
            }
        }
        _surface.Focus();
        _store.Stage.PointerDown(_surface, e);
    }

    private void OnPointerMove(PointerEvent e)
    {
        if (_mouseDownPointer == e.PointerId && !_mouseMoved)
        {
            if (Math.Abs(e.Position.X - _mouseDownX) > 5 || Math.Abs(e.Position.Y - _mouseDownY) > 5)
                _mouseMoved = true;
        }
        _store?.Stage.PointerMove(e);
    }

    private void OnPointerUp(PointerEvent e)
    {
        if (_store is null) return;
        _store.Stage.PointerUp(e);
        if (e.PointerType != PointerType.Touch)
        {
            if (_mouseDownPointer == e.PointerId)
            {
                bool moved = _mouseMoved || Math.Abs(e.Position.X - _mouseDownX) > 6 || Math.Abs(e.Position.Y - _mouseDownY) > 6;
                bool left = _mouseDownLeft;
                _mouseDownPointer = -1;
                _mouseDownLeft = false;
                _mouseMoved = false;
                if (left && !moved) TryNavigateBySideZone(e.Position);
            }
            return;
        }
        _touchPointers.Remove(e.PointerId);
        if (e.PointerId == _swipePointer)
        {
            bool canSwipe = !_swipeBlocked && _touchPointers.Count == 0 && _store.Stage.HasImage && !_store.Stage.IsZoomedBeyondViewport;
            double dx = e.Position.X - _swipeStartX;
            double dy = e.Position.Y - _swipeStartY;
            double dt = (e.Timestamp - _swipeStartTime).TotalMilliseconds;
            if (canSwipe && Math.Abs(dx) >= 64 && Math.Abs(dx) > Math.Abs(dy) * 1.4 && (dt <= 0 || dt <= 800))
            {
                _store.Stage.CancelDrag();
                if (dx < 0) _store.Next();
                else _store.Previous();
            }
            _swipePointer = -1;
        }
        if (_touchPointers.Count == 0) _swipeBlocked = false;
    }

    private void OnPointerCancel(PointerEvent e)
    {
        _store?.Stage.PointerCancel(e);
        if (e.PointerType != PointerType.Touch)
        {
            if (_mouseDownPointer == e.PointerId)
            {
                _mouseDownPointer = -1;
                _mouseDownLeft = false;
                _mouseMoved = false;
            }
            return;
        }
        _touchPointers.Remove(e.PointerId);
        if (e.PointerId == _swipePointer) _swipePointer = -1;
        if (_touchPointers.Count == 0) _swipeBlocked = false;
    }

    private void OnDoubleClick(PointerEvent e)
    {
        if (_store is null || _surface is null) return;
        // The full-height side strips switch images on single click; avoid also toggling fit for rapid double clicks there.
        if (TryGetSideZone(e.Position, out _)) return;
        var rect = _surface.GetBoundingClientRect();
        var x = e.Position.X - rect.Left;
        var y = e.Position.Y - rect.Top;
        _store.Stage.ToggleFitActual(x, y);
        e.PreventDefault();
    }

    /// <summary>
    /// Desktop/pen convenience: the whole vertical strip on each side of the stage navigates previous/next on click.
    /// Dragging from a strip still pans the image because only an unmoved click triggers navigation.
    /// </summary>
    private void TryNavigateBySideZone(Point position)
    {
        if (_store is null || !TryGetSideZone(position, out int side)) return;
        int index = _store.ActiveIndex.Peek();
        var entries = _store.Entries.Peek();
        if (side < 0)
        {
            if (index <= 0) return;
            _store.Stage.CancelDrag();
            _store.Previous();
        }
        else
        {
            if (index < 0 || index >= entries.Count - 1) return;
            _store.Stage.CancelDrag();
            _store.Next();
        }
    }

    private bool TryGetSideZone(Point position, out int side)
    {
        side = 0;
        if (_surface is null) return false;
        var rect = _surface.GetBoundingClientRect();
        if (rect.Width <= 0 || rect.Height <= 0) return false;
        double x = position.X - rect.Left;
        double y = position.Y - rect.Top;
        if (x < 0 || x > rect.Width || y < 0 || y > rect.Height) return false;
        double zone = Math.Clamp(rect.Width * 0.18, 72.0, 240.0);
        if (x <= zone) side = -1;
        else if (x >= rect.Width - zone) side = 1;
        return side != 0;
    }

    private void OnWheel(WheelEvent e)
    {
        if (_store is null || _surface is null) return;
        var rect = _surface.GetBoundingClientRect();
        var x = e.Position.X - rect.Left;
        var y = e.Position.Y - rect.Top;
        if (_store.Stage.WheelAt(x, y, e.DeltaY)) e.PreventDefault();
    }

    private void OnPinch(PinchEvent e)
    {
        if (_store is null || _surface is null) return;
        _swipeBlocked = true;
        var rect = _surface.GetBoundingClientRect();
        _store.Stage.Pinch(e.Focus.X - rect.Left, e.Focus.Y - rect.Top, e.Scale, e.Phase);
        e.PreventDefault();
    }

    private void OnSmartMagnify(SmartMagnifyEvent e)
    {
        if (_store is null || _surface is null) return;
        var rect = _surface.GetBoundingClientRect();
        _store.Stage.ToggleFitActual(e.Focus.X - rect.Left, e.Focus.Y - rect.Top);
        e.PreventDefault();
    }
}

internal sealed class StageOverlay : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var entries = store.Entries.Value;
        int index = store.ActiveIndex.Value;
        var header = store.ActiveHeader.Value;
        var phase = store.Phase.Value;
        var error = store.DocumentError.Value;
        var note = store.FrameNote.Value;
        int frame = store.CurrentFrameIndex.Value;
        var children = new NodeList();

        if (index > 0)
        {
            children.Add(new Div
            {
                Class = "stage-nav left",
                Role = Role.Button,
                TabIndex = 0,
                AriaLabel = this.T("viewer.stage.prev"),
                OnClick = _ => store.Previous(),
                Children = [new Icon(ArcIcons.ChevronLeft) { Size = "26px" }],
            });
        }
        if (index >= 0 && index < entries.Count - 1)
        {
            children.Add(new Div
            {
                Class = "stage-nav right",
                Role = Role.Button,
                TabIndex = 0,
                AriaLabel = this.T("viewer.stage.next"),
                OnClick = _ => store.Next(),
                Children = [new Icon(ArcIcons.ChevronRight) { Size = "26px" }],
            });
        }

        var badges = new NodeList();
        if (header is not null)
        {
            badges.Add(new Div { Class = "stage-pill", Children = [new Text(header.FormatId == "unknown" ? this.T("format.unknown") : header.FormatName)] });
            if (header.IsHdr) badges.Add(new Div { Class = "stage-pill hdr", Children = [new Text(this.T("viewer.stage.hdrBadge"))] });
        }
        if (badges.Count > 0) children.Add(new Div { Class = "stage-badges", Children = badges });

        if (phase == DocumentPhase.Loading)
        {
            children.Add(new Div
            {
                Class = "stage-loading",
                Children =
                [
                    new Icon(ArcIcons.LoaderCircle) { Size = "15px" },
                    new Text(header is { FrameKind: FrameKind.Animation } ? this.T("viewer.stage.preparingAnimation") : this.T("viewer.stage.decoding")),
                ],
            });
        }

        if (phase == DocumentPhase.Error)
        {
            string name = index >= 0 && index < entries.Count ? entries[index].Item.Name : "";
            var actions = new NodeList
            {
                Ui.TextButton(this.T("viewer.stage.retry"), ArcIcons.RefreshCw, _ => store.RetryActive(), "accent small"),
            };
            if (index >= 0 && index < entries.Count - 1)
                actions.Add(Ui.TextButton(this.T("viewer.stage.nextImage"), ArcIcons.ArrowRight, _ => store.Next(), "soft small"));
            children.Add(new Div
            {
                Class = "stage-error-card",
                Children =
                [
                    new Div { Class = "stage-error-icon", Children = [new Icon(ArcIcons.CircleAlert) { Size = "24px" }] },
                    new Text(this.T("viewer.stage.errorTitle")) { Class = "stage-error-title" },
                    new Text(name) { Class = "library-meta" },
                    new Text(error) { Class = "stage-error-msg" },
                    new Div { Class = "stage-error-actions", Children = actions },
                ],
            });
        }

        if (header is not null && header.FrameCount > 1 && header.FrameKind != FrameKind.Animation && phase != DocumentPhase.Error)
        {
            int count = header.FrameCount;
            int current = Math.Clamp(frame, 0, count - 1);
            string label = header.FrameKind == FrameKind.IconSizes
                ? this.T("viewer.stage.sizePager", ("current", current + 1), ("count", count))
                : this.T("viewer.stage.pagePager", ("current", current + 1), ("count", count));
            var left = new Div
            {
                Class = ClassValue.Cx("pager-btn", ("disabled", current <= 0)),
                Role = Role.Button,
                AriaLabel = this.T("viewer.stage.prevPage"),
                OnClick = current > 0 ? _ => store.ChangeFrame(-1) : null,
                Children = [new Icon(ArcIcons.ChevronLeft) { Size = "16px" }],
            };
            var right = new Div
            {
                Class = ClassValue.Cx("pager-btn", ("disabled", current >= count - 1)),
                Role = Role.Button,
                AriaLabel = this.T("viewer.stage.nextPage"),
                OnClick = current < count - 1 ? _ => store.ChangeFrame(1) : null,
                Children = [new Icon(ArcIcons.ChevronRight) { Size = "16px" }],
            };
            children.Add(new Div
            {
                Class = "frame-pager",
                Children = [left, new Text(label) { Class = "pager-label" }, right],
            });
        }

        if (!string.IsNullOrEmpty(note) && phase == DocumentPhase.Ready)
        {
            children.Add(new Div { Class = "stage-note", Children = [new Text(note)] });
        }

        return new Fragment(children);
    }
}
