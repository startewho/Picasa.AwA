using System;
using System.Collections.Generic;
using AwA.Arc;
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
            new Text("图库") { Class = "sidebar-title" },
            SideItem(ArcIcons.Clock3, "最近查看", recentCount > 0 ? recentCount.ToString() : "", source == LibrarySource.Recent, () => _ = store.ShowRecentAsync()),
            SideItem(ArcIcons.Heart, "收藏", favCount > 0 ? favCount.ToString() : "", source == LibrarySource.Favorites, () => _ = store.ShowFavoritesAsync()),
            SideItem(ArcIcons.Folder, "当前文件夹", source == LibrarySource.Folder && count > 0 ? count.ToString() : "", source == LibrarySource.Folder, () =>
            {
                if (folderPath is { Length: > 0 } p) _ = store.LoadFolderAsync(p);
            }),
        };

        if (quick.Count > 0)
        {
            children.Add(new Div { Class = "side-divider" });
            children.Add(new Text("常用位置") { Class = "sidebar-title" });
            foreach (var q in quick)
            {
                var path = q.Path;
                bool active = source == LibrarySource.Folder && folderPath is not null && string.Equals(folderPath, path, StringComparison.OrdinalIgnoreCase);
                children.Add(SideItem(ArcIcons.FolderOpen, q.Label, "", active, () => _ = store.LoadFolderAsync(path)));
            }
        }

        children.Add(new Div
        {
            Class = "sidebar-footer",
            Children =
            [
                new Div
                {
                    Class = "sidebar-open-btn",
                    Role = Role.Button,
                    TabIndex = 0,
                    OnClick = e => { _ = store.OpenFolderPickerAsync(platform); },
                    Children =
                    [
                        new Icon(ArcIcons.FolderOpen) { Size = "16px" },
                        new Text("打开文件夹"),
                    ],
                },
                Ui.TextButton("选择图片文件", ArcIcons.FileImage, e => { _ = store.OpenFilesPickerAsync(platform); }, "ghost small", extraClass: "sidebar-file-btn"),
                new Text("图片留在本机；缩略图缓存只保存在应用缓存目录。") { Class = "sidebar-hint" },
            ],
        });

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
