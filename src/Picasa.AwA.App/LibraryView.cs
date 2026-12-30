using System;
using System.Collections.Generic;
using System.Linq;
using AwA.Arc;
using AwAUI.Localization;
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

        string heading = query.Length > 0 ? this.T("library.subbar.searchHeading", ("query", query)) : store.FolderTitle.Value;
        string meta = busy
            ? this.T("library.subbar.reading")
            : count == 0
                ? this.T("library.subbar.noPhotos")
                : this.Plural("library.photoCountSize", count, DisplayFormatting.FileSize(bytes, store.Language.Value));

        return new Div
        {
            Class = "library-subbar",
            Children =
            [
                new Text(heading) { Class = "library-heading" },
                new Text(meta) { Class = "library-meta" },
                new Div { Class = "topbar-spacer" },
                Ui.ChipButton(store.SortLabel(store.Sort.Value), ArcIcons.ArrowDownWideNarrow, _ => store.CycleSort(), this.T("library.subbar.sortTooltip")),
                Ui.ChipButton(this.T("library.subbar.tiles"), ArcIcons.LayoutGrid, _ => store.ToggleTileSize(), this.T("library.subbar.tilesTooltip")),
            ],
        };
    }
}

