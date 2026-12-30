using System;
using System.Collections.Generic;
using System.Globalization;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;

namespace Picasa.AwA.App;

internal sealed class LibrarySidebar : Component
{
    private IReadOnlyList<QuickFolder>? _quickFolders;

    protected override Node Build()
    {
        var store = Use<AppStore>();
        var platform = Platform;
        var source = store.Source.Value;
        var folderPath = store.FolderPath.Value;
        var favCount = store.Favorites.Value.Count;
        var recentCount = store.Recents.Value.Count;
        var folderTitle = store.FolderTitle.Value;
        var count = store.Entries.Value.Count;
        var quick = _quickFolders ??= AppStore.GetQuickFolders();

        var children = new NodeList
        {
            new Text(this.T("library.sidebar.title")) { Class = "sidebar-title" },
            SideItem(ArcIcons.Clock3, this.T("library.sidebar.recent"), recentCount > 0 ? recentCount.ToString(CultureInfo.InvariantCulture) : "", source == LibrarySource.Recent, () => _ = store.ShowRecentAsync()),
            SideItem(ArcIcons.Heart, this.T("library.sidebar.favorites"), favCount > 0 ? favCount.ToString(CultureInfo.InvariantCulture) : "", source == LibrarySource.Favorites, () => _ = store.ShowFavoritesAsync()),
            SideItem(ArcIcons.Folder, this.T("library.sidebar.currentFolder"), source == LibrarySource.Folder && count > 0 ? count.ToString(CultureInfo.InvariantCulture) : "", source == LibrarySource.Folder, () =>
            {
                if (folderPath is { Length: > 0 } p) _ = store.LoadFolderAsync(p, enterFirst: true);
            }),
        };

        if (quick.Count > 0)
        {
            children.Add(new Div { Class = "side-divider" });
            children.Add(new Text(this.T("library.sidebar.quickLocations")) { Class = "sidebar-title" });
            foreach (var q in quick)
            {
                var path = q.Path;
                bool active = source == LibrarySource.Folder && folderPath is not null && string.Equals(folderPath, path, StringComparison.OrdinalIgnoreCase);
                children.Add(SideItem(ArcIcons.FolderOpen, this.T(q.LabelKey), "", active, () => _ = store.LoadFolderAsync(path, enterFirst: true)));
            }
        }

        bool canPickFolder = AppStore.CanPickFolder(platform);
        var footer = new NodeList();
        if (canPickFolder)
        {
            footer.Add(new Div
            {
                Class = "sidebar-open-btn",
                Role = Role.Button,
                TabIndex = 0,
                OnClick = e => { _ = store.OpenFolderPickerAsync(platform); },
                Children =
                [
                    new Icon(ArcIcons.FolderOpen) { Size = "16px" },
                    new Text(this.T("library.sidebar.openFolder")),
                ],
            });
            footer.Add(Ui.TextButton(this.T("library.sidebar.chooseFiles"), ArcIcons.FileImage, e => { _ = store.OpenFilesPickerAsync(platform); }, "ghost small", extraClass: "sidebar-file-btn"));
        }
        else
        {
            footer.Add(new Div
            {
                Class = "sidebar-open-btn",
                Role = Role.Button,
                TabIndex = 0,
                OnClick = e => { _ = store.OpenFilesPickerAsync(platform); },
                Children =
                [
                    new Icon(ArcIcons.FileImage) { Size = "16px" },
                    new Text(this.T("library.sidebar.chooseImages")),
                ],
            });
        }
        footer.Add(new Text(OperatingSystem.IsBrowser()
            ? this.T("library.sidebar.browserHint")
            : this.T("library.sidebar.localHint")) { Class = "sidebar-hint" });
        children.Add(new Div { Class = "sidebar-footer", Children = footer });

        return new Div
        {
            Class = ClassValue.Cx("sidebar", ("open", store.SidebarOpen.Value)),
            Children = children,
        };
    }

    private static Node SideItem(SvgDocument icon, string label, string count, bool active, Action onClick)
    {
        var row = new Div
        {
            Class = ClassValue.Cx("side-item", ("active", active)),
            Role = Role.Button,
            TabIndex = 0,
            OnClick = _ => onClick(),
            Children =
            [
                new Icon(icon) { Size = "17px" },
                new Text(label) { Class = "side-item-label" },
            ],
        };
        if (count.Length > 0) row.Children.Add(new Text(count) { Class = "side-count" });
        return row;
    }
}
