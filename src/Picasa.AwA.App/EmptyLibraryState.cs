using System;
using System.Collections.Generic;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;

namespace Picasa.AwA.App;

internal sealed class EmptyLibraryState : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var platform = Platform;
        var source = store.Source.Value;
        bool mobile = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
        bool browser = OperatingSystem.IsBrowser();
        bool canPickFolder = AppStore.CanPickFolder(platform);

        string title;
        string desc;
        switch (source)
        {
            case LibrarySource.Favorites:
                title = this.T("library.empty.favoritesTitle");
                desc = this.T("library.empty.favoritesDesc");
                break;
            case LibrarySource.Recent:
                title = this.T("library.empty.recentTitle");
                desc = this.T("library.empty.recentDesc");
                break;
            default:
                if (browser)
                {
                    title = this.T("library.empty.browserTitle");
                    desc = this.T("library.empty.browserDesc");
                }
                else
                {
                    title = this.T("library.empty.startTitle");
                    desc = this.T("library.empty.startDesc");
                }
                break;
        }

        var quick = AppStore.GetQuickFolders();
        var quickNodes = new NodeList();
        foreach (var q in quick)
        {
            var path = q.Path;
            quickNodes.Add(Ui.ChipButton(this.T(q.LabelKey), ArcIcons.FolderOpen, e => { _ = store.LoadFolderAsync(path, enterFirst: true); }, this.T("library.openQuick", ("path", path))));
        }

        var actions = new NodeList();
        bool filesFirst = mobile || !canPickFolder;
        if (filesFirst)
        {
            actions.Add(Ui.TextButton(this.T("library.empty.chooseImages"), ArcIcons.FileImage, e => { _ = store.OpenFilesPickerAsync(platform); }, "accent", tooltip: this.T("library.empty.chooseImagesTooltip")));
            if (canPickFolder)
                actions.Add(Ui.TextButton(this.T("library.empty.openFolder"), ArcIcons.FolderOpen, e => { _ = store.OpenFolderPickerAsync(platform); }, "soft"));
        }
        else
        {
            actions.Add(Ui.TextButton(this.T("library.empty.openFolder"), ArcIcons.FolderOpen, e => { _ = store.OpenFolderPickerAsync(platform); }, "accent"));
            actions.Add(Ui.TextButton(this.T("library.empty.chooseFiles"), ArcIcons.FileImage, e => { _ = store.OpenFilesPickerAsync(platform); }, "soft"));
        }

        var children = new NodeList
        {
            new Div { Class = "empty-mark", Children = [new Icon(ArcIcons.Image) { Size = "34px" }] },
            new Text(title) { Class = "empty-title" },
            new Text(desc) { Class = "empty-desc" },
            new Div { Class = "empty-actions", Children = actions },
        };
        if (quickNodes.Count > 0)
        {
            var quickRow = new Div { Class = "empty-actions", Children = quickNodes };
            children.Add(quickRow);
        }
        children.Add(new Text(this.T("library.empty.formatsHint")) { Class = "empty-hint" });
        return new Div
        {
            Class = "empty-state",
            OnPointerDown = e =>
            {
                if ((e.Button & PointerButtons.Right) == 0) return;
                store.OpenContextMenu(ContextMenuKind.LibraryBackground, null, e.Position.X, e.Position.Y);
                e.PreventDefault();
                e.StopPropagation();
            },
            Children = children,
        };
    }
}
