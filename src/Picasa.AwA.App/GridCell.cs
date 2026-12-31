using System;
using System.Threading;
using System.Threading.Tasks;
using AwA.Arc;
using AwAUI.Graphics;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class GridCell : Component
{
    public MediaEntry Entry { get; set; } = null!;
    public int Width { get; set; } = 180;
    public int FrameWidth { get; set; } = 168;
    public int FrameHeight { get; set; } = 126;
    public bool Selected { get; set; }
    public Action<MediaEntry>? OnSelect { get; set; }
    public Action<MediaEntry>? OnOpen { get; set; }

    private readonly State<Bitmap?> _bitmap = new((Bitmap?)null);
    private readonly State<bool> _failed = new(false);
    private AppStore? _store;
    private CancellationTokenSource? _cts;
    private bool _alive;
    private string? _loadedId;
    private Bitmap? _heldBitmap;

    protected override bool PropsEqual(Component other) =>
        other is GridCell c
        && ReferenceEquals(c.Entry, Entry)
        && c.Width == Width && c.FrameWidth == FrameWidth && c.FrameHeight == FrameHeight
        && c.Selected == Selected
        && Equals(c.OnSelect, OnSelect) && Equals(c.OnOpen, OnOpen);

    protected override void AdoptProps(Component other)
    {
        var c = (GridCell)other;
        Entry = c.Entry;
        Width = c.Width;
        FrameWidth = c.FrameWidth;
        FrameHeight = c.FrameHeight;
        Selected = c.Selected;
        OnSelect = c.OnSelect;
        OnOpen = c.OnOpen;
    }

    protected override void OnMount()
    {
        base.OnMount();
        _alive = true;
        StartLoad();
    }

    protected override void OnUnmount()
    {
        _alive = false;
        try { _cts?.Cancel(); } catch { }
        _cts?.Dispose();
        _cts = null;
        ReleaseHeldBitmap();
        base.OnUnmount();
    }

    private void SetBitmap(Bitmap bitmap)
    {
        var previous = _heldBitmap;
        if (ReferenceEquals(previous, bitmap)) return;
        _heldBitmap = bitmap;
        _bitmap.Value = bitmap;
        if (previous is not null) _store?.Thumbnails.Release(previous);
    }

    private void ReleaseHeldBitmap()
    {
        var previous = _heldBitmap;
        _heldBitmap = null;
        if (previous is not null) _store?.Thumbnails.Release(previous);
    }

    private void StartLoad()
    {
        if (Entry is null || _store is null) return;
        _loadedId = Entry.Item.Id;
        if (!Entry.IsInspected) _store.RequestInspect(Entry.Item);
        if (Entry.Error is not null)
        {
            _failed.Value = true;
            return;
        }
        var cached = _store.Thumbnails.TryAcquireCached(Entry.Item, AppLimits.GridThumbEdge);
        if (cached is not null)
        {
            SetBitmap(cached);
            return;
        }
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var item = Entry.Item;
        var store = _store;
        _ = Task.Run(async () =>
        {
            Bitmap? bmp = null;
            try { bmp = await store.Thumbnails.AcquireAsync(item, AppLimits.GridThumbEdge, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            catch { bmp = null; }
            if (!_alive || ct.IsCancellationRequested)
            {
                store.Thumbnails.Release(bmp);
                return;
            }
            store.Post(() =>
            {
                if (!_alive || ct.IsCancellationRequested)
                {
                    store.Thumbnails.Release(bmp);
                    return;
                }
                if (bmp is null) _failed.Value = true;
                else SetBitmap(bmp);
            });
        }, ct);
    }

    protected override Node Build()
    {
        var store = Use<AppStore>();
        _store = store;
        var bmp = _bitmap.Value;
        var failed = _failed.Value;
        var entry = Entry;
        var header = entry.Header;
        var error = entry.Error;

        Node media;
        if (bmp is not null)
        {
            media = new Image
            {
                Source = ImageSource.FromBitmap(bmp),
                Alt = entry.Item.Name,
                Class = "tile-image",
                Width = FrameWidth,
                Height = FrameHeight,
            };
        }
        else
        {
            bool isError = failed || error is not null;
            media = new Div
            {
                Class = ClassValue.Cx("tile-placeholder", ("error", isError)),
                Children = [new Icon(isError ? ArcIcons.CircleAlert : ArcIcons.Image) { Size = "24px" }],
            };
        }

        var frameChildren = new NodeList { media };
        var badge = BadgeFor(entry, failed, this, store);
        if (badge is not null)
        {
            frameChildren.Add(new Div
            {
                Class = badge.Value.Class,
                Children = [new Text(badge.Value.Text)],
            });
        }

        var tile = new Div
        {
            Class = ClassValue.Cx("tile", ("selected", Selected)),
            Role = Role.Button,
            TabIndex = 0,
            AriaLabel = entry.Item.Name,
            Style = $"width:{Width}px;",
            OnClick = e =>
            {
                // Single click/tap opens the image directly; double click is no longer required.
                OnSelect?.Invoke(entry);
                OnOpen?.Invoke(entry);
            },
            OnPointerDown = e =>
            {
                if ((e.Button & PointerButtons.Right) == 0) return;
                _store?.OpenContextMenu(ContextMenuKind.Item, entry.Item, e.Position.X, e.Position.Y);
                e.PreventDefault();
                e.StopPropagation();
            },
            Children =
            [
                new Div
                {
                    Class = "tile-frame",
                    Style = $"width:{FrameWidth}px; height:{FrameHeight}px;",
                    Children = frameChildren,
                },
                new Text(entry.Item.Name) { Class = "tile-caption" },
            ],
        };
        tile.Attributes["data-id"] = entry.Item.Id;
        return tile;
    }

    private static (string Text, string Class)? BadgeFor(MediaEntry entry, bool failed, GridCell cell, AppStore store)
    {
        if (entry.Error is not null || (failed && entry.Header is null)) return (cell.T("library.badge.broken"), "tile-badge error");
        var h = entry.Header;
        if (h is null) return null;
        if (h.FrameKind == FrameKind.Animation) return (cell.T("library.badge.animation"), "tile-badge");
        if (h.FrameKind == FrameKind.Pages) return (store.Localization.Plural("library.badge.pages", h.FrameCount), "tile-badge");
        if (h.FrameKind == FrameKind.IconSizes) return (store.Localization.Plural("library.badge.sizes", h.FrameCount), "tile-badge");
        if (h.IsHdr) return ("HDR", "tile-badge hdr");
        return null;
    }
}
