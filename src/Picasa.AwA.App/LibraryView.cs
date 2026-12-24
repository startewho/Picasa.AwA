using System;
using System.Collections.Generic;
using System.Linq;
using AwA.Arc;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class LibraryView : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var entries = store.Entries.Value;
        var busy = store.IsBusy.Value;
        Node main = entries.Count == 0 && !busy
            ? new EmptyLibraryState()
            : new Fragment(
            [
                new LibrarySubBar(),
                new LibraryGrid(),
                new SelectionBar(),
            ]);

        return new Fragment(
        [
            new LibraryTopBar(),
            new Div
            {
                Class = "library-root",
                Children =
                [
                    new LibrarySidebar(),
                    new SidebarScrim(),
                    new Div
                    {
                        Class = "library-main",
                        Children = [main],
                    },
                ],
            },
        ]);
    }
}

internal sealed class SidebarScrim : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (!store.SidebarOpen.Value) return new Fragment();
        return new Div { Class = "sidebar-scrim", OnClick = _ => store.SidebarOpen.Value = false };
    }
}

internal sealed class LibrarySubBar : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var entries = store.Entries.Value;
        var query = store.SearchQuery.Value.Trim();
        var busy = store.IsBusy.Value;
        int count = 0;
        long bytes = 0;
        if (query.Length == 0)
        {
            count = entries.Count;
            for (int i = 0; i < entries.Count; i++) bytes += Math.Max(0, entries[i].Item.SizeBytes);
        }
        else
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) { count++; bytes += Math.Max(0, entries[i].Item.SizeBytes); }
            }
        }

        string heading = query.Length > 0 ? $"“{query}” 的搜索结果" : store.FolderTitle.Value;
        string meta = busy ? "正在读取…" : count == 0 ? "没有图片" : $"{count} 张 · {DisplayFormatting.FileSize(bytes)}";

        return new Div
        {
            Class = "library-subbar",
            Children =
            [
                new Text(heading) { Class = "library-heading" },
                new Text(meta) { Class = "library-meta" },
                new Div { Class = "topbar-spacer" },
                Ui.ChipButton(AppStore.SortLabel(store.Sort.Value), ArcIcons.ArrowDownWideNarrow, _ => store.CycleSort(), "切换排序方式"),
                Ui.ChipButton("缩略图", ArcIcons.LayoutGrid, _ => store.ToggleTileSize(), "切换缩略图大小"),
            ],
        };
    }
}

internal sealed class SelectionBar : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var id = store.SelectedId.Value;
        var entries = store.Entries.Value;
        int index = -1;
        MediaEntry? selected = null;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Item.Id == id) { index = i; selected = entries[i]; break; }
        }
        if (selected is null || index < 0) return new Fragment();

        return new Div
        {
            Class = "selection-bar",
            Children =
            [
                new Text("已选择：" + selected.Item.Name) { Class = "selection-name" },
                Ui.TextButton("幻灯片", ArcIcons.Play, _ => store.StartSlideshowFrom(selected.Item), "soft small", tooltip: "从这张图片开始播放幻灯片（F5）"),
                Ui.TextButton("查看", ArcIcons.Expand, _ => store.EnterViewer(index), "accent small"),
                Ui.TextButton("取消", ArcIcons.X, _ => store.SelectedId.Value = "", "ghost small", extraClass: "desktop-only"),
            ],
        };
    }
}
