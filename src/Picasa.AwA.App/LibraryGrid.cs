using System;
using System.Collections.Generic;
using System.Globalization;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

/// <summary>Row-virtualized, date-grouped thumbnail grid. Only visible rows are realized as elements.</summary>
internal sealed class LibraryGrid : Component
{
    private sealed class Group
    {
        public string Title = "";
        public List<MediaEntry> Items { get; } = new();
    }

    private readonly ScrollController _scroll = new();
    private readonly Ref<Element> _scrollRef = new();
    private readonly State<int> _layoutRev = new(0);
    private readonly State<int> _scrollBucket = new(0);
    private AppStore? _store;
    private int _width;
    private int _height;
    private double _scrollY;
    private int _lastBucket;
    private bool _attached;

    protected override void OnMount()
    {
        base.OnMount();
        _attached = true;
        _scroll.Scrolled += OnScrolled;
        if (Root is { } root) root.LayoutCompleted += OnLayoutCompleted;
    }

    protected override void OnUnmount()
    {
        _attached = false;
        _scroll.Scrolled -= OnScrolled;
        if (Root is { } root) root.LayoutCompleted -= OnLayoutCompleted;
        base.OnUnmount();
    }

    private void OnScrolled(ScrollEvent e)
    {
        _scrollY = Math.Max(0, e.Offset.Y);
        int bucket = (int)Math.Floor(_scrollY / 140.0);
        if (bucket != _lastBucket)
        {
            _lastBucket = bucket;
            _scrollBucket.Value = bucket;
        }
    }

    private void OnLayoutCompleted(UIRoot root)
    {
        if (!_attached) return;
        var el = _scrollRef.Current;
        if (el is null) return;
        var rect = el.GetBoundingClientRect();
        int w = (int)Math.Round(rect.Width);
        int h = (int)Math.Round(rect.Height);
        if (w <= 0 || h <= 0) return;
        if (Math.Abs(w - _width) >= 2 || Math.Abs(h - _height) >= 2)
        {
            _width = w;
            _height = h;
            _layoutRev.Value++;
        }
    }

    protected override Node Build()
    {
        _ = _layoutRev.Value;
        _ = _scrollBucket.Value;
        var store = Use<AppStore>();
        _store = store;
        var entries = store.Entries.Value;
        var query = store.SearchQuery.Value.Trim();
        var sort = store.Sort.Value;
        var tileSetting = store.TileSize.Value;
        var selectedId = store.SelectedId.Value;

        var filtered = Filter(entries, query);

        if (_width <= 0)
        {
            return new Div
            {
                Ref = _scrollRef,
                ScrollController = _scroll,
                Class = "grid-scroll",
                OnPointerDown = OnGridPointerDown,
                Children = [new Div { Class = "grid-content" }],
            };
        }

        if (filtered.Count == 0)
        {
            return new Div
            {
                Ref = _scrollRef,
                ScrollController = _scroll,
                Class = "grid-scroll",
                OnPointerDown = OnGridPointerDown,
                Children =
                [
                    new Div
                    {
                        Class = "grid-search-empty",
                        Children =
                        [
                            new Icon(ArcIcons.Search) { Size = "28px" },
                            new Text(query.Length > 0 ? this.T("library.grid.noMatch") : this.T("library.grid.empty")),
                            new Text(query.Length > 0 ? this.T("library.grid.searchHint") : "") { Class = "library-meta" },
                        ],
                    },
                ],
            };
        }

        int outerPad = _width < 520 ? 12 : 20;
        int gap = _width < 520 ? 10 : 14;
        int target = Math.Clamp(tileSetting, 130, 280);
        if (_width < 520) target = Math.Min(target, 168);
        int usable = Math.Max(120, _width - outerPad * 2);
        int minCols = usable < 260 ? 1 : 2;
        int cols = Math.Clamp((int)Math.Floor((usable + gap) / (double)(target + gap)), minCols, 8);
        int tileW = (int)Math.Floor((usable - (cols - 1) * gap) / (double)cols);
        int frameW = Math.Max(32, tileW - 12);
        int frameH = Math.Max(32, (int)Math.Round(frameW * 0.74));
        tileW = frameW + 12;
        int tileH = frameH + 40;
        int rowGap = 10;
        int rowStep = tileH + rowGap;
        int rowWidth = cols * tileW + (cols - 1) * gap;
        int rowLeft = outerPad + Math.Max(0, (usable - rowWidth) / 2);

        var groups = BuildGroups(filtered, sort, query);
        var nodes = new NodeList();
        double y = 4;
        double bandTop = Math.Max(0, _scrollY - 380);
        double bandBottom = _scrollY + Math.Max(_height, 480) + 380;

        for (int gi = 0; gi < groups.Count; gi++)
        {
            var g = groups[gi];
            double headerY = y;
            y += 36;
            int rows = (g.Items.Count + cols - 1) / cols;
            int firstRow = Math.Max(0, (int)Math.Floor((bandTop - y) / rowStep));
            int lastRow = Math.Min(rows - 1, (int)Math.Floor((bandBottom - y) / rowStep));
            if (rows > 0 && firstRow <= lastRow)
            {
                nodes.Add(new Div
                {
                    Key = "h:" + g.Title,
                    Class = "grid-group-title",
                    Style = $"top:{F(headerY)}px; left:{outerPad + 6}px;",
                    Children =
                    [
                        new Text(g.Title),
                        new Text(this.Plural("library.grid.photoCount", g.Items.Count)) { Class = "grid-group-count" },
                    ],
                });
                for (int r = firstRow; r <= lastRow; r++)
                {
                    double rowTop = y + r * rowStep;
                    var cells = new NodeList();
                    int baseIndex = r * cols;
                    for (int c = 0; c < cols; c++)
                    {
                        int index = baseIndex + c;
                        if (index >= g.Items.Count) break;
                        var entry = g.Items[index];
                        cells.Add(new GridCell
                        {
                            Key = entry.Item.Id,
                            Entry = entry,
                            Width = tileW,
                            FrameWidth = frameW,
                            FrameHeight = frameH,
                            Selected = entry.Item.Id == selectedId,
                            OnSelect = OnCellSelect,
                            OnOpen = OnCellOpen,
                        });
                    }
                    nodes.Add(new Div
                    {
                        Key = "r:" + g.Items[baseIndex].Item.Id,
                        Class = "grid-row",
                        Style = $"top:{F(rowTop)}px; left:{rowLeft}px; gap:{gap}px;",
                        Children = cells,
                    });
                }
            }
            y += rows * rowStep - rowGap + 6;
        }

        double totalHeight = y + 14;
        return new Div
        {
            Ref = _scrollRef,
            ScrollController = _scroll,
            Class = "grid-scroll",
            OnPointerDown = OnGridPointerDown,
            Children =
            [
                new Div
                {
                    Class = "grid-content",
                    Style = $"height:{F(totalHeight)}px;",
                    Children = nodes,
                },
            ],
        };
    }

    private void OnGridPointerDown(PointerEvent e)
    {
        if ((e.Button & PointerButtons.Right) == 0) return;
        if (_store is null) return;
        _store.OpenContextMenu(ContextMenuKind.LibraryBackground, null, e.Position.X, e.Position.Y);
        e.PreventDefault();
        e.StopPropagation();
    }

    private static List<MediaEntry> Filter(IReadOnlyList<MediaEntry> entries, string query)
    {
        if (query.Length == 0) return entries as List<MediaEntry> ?? new List<MediaEntry>(entries);
        var list = new List<MediaEntry>();
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) list.Add(entries[i]);
        }
        return list;
    }

    private List<Group> BuildGroups(List<MediaEntry> entries, FolderSort sort, string query)
    {
        var groups = new List<Group>();
        if (entries.Count == 0) return groups;
        string language = _store?.Language.Value ?? AppLocalization.DefaultLanguage;
        if (sort == FolderSort.DateNewest)
        {
            Group? current = null;
            DateOnly currentDate = default;
            bool hasDate = false;
            foreach (var e in entries)
            {
                var local = e.Item.ModifiedUtc.Year < 2000 ? DateTime.MinValue : e.Item.ModifiedUtc.ToLocalTime();
                if (!hasDate || local.Date != currentDate.ToDateTime(TimeOnly.MinValue))
                {
                    current = new Group { Title = local == DateTime.MinValue ? this.T("library.grid.earlier") : DisplayFormatting.DateGroupTitle(local, language) };
                    groups.Add(current);
                    currentDate = local == DateTime.MinValue ? DateOnly.MinValue : DateOnly.FromDateTime(local);
                    hasDate = true;
                }
                current!.Items.Add(e);
            }
        }
        else
        {
            var g = new Group
            {
                Title = query.Length > 0 ? this.T("library.grid.searchResults") : sort switch
                {
                    FolderSort.Name => this.T("library.grid.byName"),
                    FolderSort.SizeLargest => this.T("library.grid.bySize"),
                    _ => this.T("library.grid.byType"),
                },
            };
            g.Items.AddRange(entries);
            groups.Add(g);
        }
        return groups;
    }

    private void OnCellSelect(MediaEntry entry) => _store?.SelectFromGrid(entry.Item.Id);

    private void OnCellOpen(MediaEntry entry)
    {
        if (_store is null) return;
        var entries = _store.Entries.Peek();
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Item.Id == entry.Item.Id)
            {
                _store.EnterViewer(i);
                return;
            }
        }
    }

    private static string F(double value) => Math.Round(value, 2).ToString(CultureInfo.InvariantCulture);
}
