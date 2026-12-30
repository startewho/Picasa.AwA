using System;
using System.Collections.Generic;
using System.Globalization;
using AwA.Arc;
using AwAUI;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class ContextMenuOverlay : Component
{
    private sealed record MenuSpec(
        string Label,
        SvgDocument? Icon,
        string? Shortcut,
        string ActionKey,
        Action? Invoke,
        bool Enabled = true,
        bool Danger = false)
    {
        public bool IsSeparator => ActionKey == "-";
    }

    private static MenuSpec Separator() => new("", null, null, "-", null);

    private void AppendExternalAppItems(
        List<MenuSpec> items,
        AppStore store,
        MediaItem item,
        IReadOnlyList<ExternalApp> apps)
    {
        items.Add(Separator());
        if (apps.Count == 0)
        {
            items.Add(new(this.T("context.openWithSettings"), ArcIcons.ExternalLink, null, "open-with-settings", store.OpenSettings));
            return;
        }
        for (int i = 0; i < apps.Count; i++)
        {
            var app = apps[i];
            items.Add(new(
                this.T("context.openWithApp", ("name", app.Name)),
                ArcIcons.ExternalLink,
                null,
                "open-with-" + i.ToString(CultureInfo.InvariantCulture),
                () => store.OpenWithExternalApp(app, item)));
        }
    }

    protected override Node Build()
    {
        var store = Use<AppStore>();
        var request = store.ContextMenu.Value;
        if (request is null) return new Fragment();

        var platform = Platform;
        var items = new List<MenuSpec>();
        bool viewer = store.Screen.Value == AppScreen.Viewer;
        bool slideshow = store.IsSlideshowActive.Value;
        var item = request.Item;
        var externalApps = store.ExternalApps.Value;

        if (request.Kind == ContextMenuKind.Item && item is not null)
        {
            int index = store.FindEntryIndex(item.Id);
            bool active = viewer && store.ActiveIndex.Value == index;
            if (slideshow && active)
                items.Add(new(this.T("context.exitSlideshow"), ArcIcons.X, "Esc", "exit-slideshow", store.StopSlideshow));
            else if (!viewer && index >= 0)
                items.Add(new(this.T("context.view"), ArcIcons.Expand, "Enter", "view", () => store.EnterViewer(index)));
            else if (viewer && !active && index >= 0)
                items.Add(new(this.T("context.viewThis"), ArcIcons.Expand, null, "view", () => _ = store.SelectIndexAsync(index, force: true)));

            if (!(slideshow && active))
                items.Add(new(this.T("context.slideshow"), ArcIcons.Play, "F5", "slideshow", () => store.StartSlideshowFrom(item)));

            items.Add(Separator());
            items.Add(new(this.T("context.copyImage"), ArcIcons.Copy, "Ctrl+C", "copy-image", () => store.CopyImageAsync(platform, item)));
            items.Add(new(this.T("context.extractQr"), ArcIcons.ScanText, null, "extract-qr", () => store.ExtractQrCode(item)));
            if (!string.IsNullOrWhiteSpace(item.FilePath))
            {
                bool canFiles = RecycleBin.IsDesktopFileSystem && (platform.Clipboard.SupportedFormats & ClipboardFormats.Files) != 0;
                items.Add(new(canFiles ? this.T("context.copyFile") : this.T("context.copyFilePath"), ArcIcons.Copy, null, "copy-file", () => store.CopyFileAsync(platform, item)));
            }
            bool fav = store.IsFavorite(item);
            items.Add(new(fav ? this.T("context.unfavorite") : this.T("context.favorite"), ArcIcons.Heart, null, "favorite", () => store.ToggleFavorite(item)));
            if (!string.IsNullOrWhiteSpace(item.FilePath))
                AppendExternalAppItems(items, store, item, externalApps);
            items.Add(Separator());
            bool canRecycle = store.CanRecycleItem(item);
            items.Add(new(canRecycle ? this.T("context.moveToTrash") : this.T("context.removeFromList"), ArcIcons.Trash2, "Delete", "delete", () => store.DeleteItem(item), Danger: true));
        }
        else if (request.Kind == ContextMenuKind.ViewerBackground)
        {
            var entries = store.Entries.Value;
            int active = store.ActiveIndex.Value;
            if (slideshow)
                items.Add(new(this.T("context.exitSlideshow"), ArcIcons.X, "Esc", "exit-slideshow", store.StopSlideshow));
            if (entries.Count > 0)
            {
                items.Add(new(this.T("context.prev"), ArcIcons.ChevronLeft, "←", "previous", store.Previous, Enabled: active > 0));
                items.Add(new(this.T("context.next"), ArcIcons.ChevronRight, "→", "next", store.Next, Enabled: active < entries.Count - 1));
                items.Add(new(this.T("context.slideshow"), ArcIcons.Play, "F5", "slideshow", store.StartSlideshow, Enabled: !slideshow));
                items.Add(Separator());
            }
            items.Add(new(this.T("context.openFolder"), ArcIcons.FolderOpen, "Ctrl+O", "open-folder", () => _ = store.OpenFolderPickerAsync(platform)));
            items.Add(new(this.T("context.chooseImages"), ArcIcons.FileImage, null, "open-files", () => _ = store.OpenFilesPickerAsync(platform)));
            var activeItem = store.ActiveItem();
            if (activeItem is not null && !string.IsNullOrWhiteSpace(activeItem.FilePath))
                AppendExternalAppItems(items, store, activeItem, externalApps);
        }
        else
        {
            items.Add(new(this.T("context.openFolder"), ArcIcons.FolderOpen, "Ctrl+O", "open-folder", () => _ = store.OpenFolderPickerAsync(platform)));
            items.Add(new(this.T("context.chooseImages"), ArcIcons.FileImage, null, "open-files", () => _ = store.OpenFilesPickerAsync(platform)));
            if (store.Entries.Value.Count > 0)
            {
                items.Add(Separator());
                items.Add(new(this.T("context.slideshow"), ArcIcons.Play, "F5", "slideshow", store.StartSlideshow));
            }
        }

        const double menuWidth = 228;
        double height = 12;
        foreach (var spec in items) height += spec.IsSeparator ? 9 : 34;
        var size = HostWindow?.ClientSize ?? new Size(1200, 800);
        double left = Math.Clamp(request.X, 8, Math.Max(8, size.Width - menuWidth - 8));
        double top = Math.Clamp(request.Y, 8, Math.Max(8, size.Height - height - 8));

        var children = new NodeList();
        foreach (var spec in items)
        {
            if (spec.IsSeparator)
            {
                children.Add(new Div { Class = "ctx-sep" });
                continue;
            }
            var row = new NodeList();
            if (spec.Icon is not null)
                row.Add(new Div { Class = "ctx-icon", Children = [new Icon(spec.Icon) { Size = "15px" }] });
            else
                row.Add(new Div { Class = "ctx-icon" });
            row.Add(new Text(spec.Label) { Class = "ctx-label" });
            if (!string.IsNullOrEmpty(spec.Shortcut))
                row.Add(new Text(spec.Shortcut!) { Class = "ctx-shortcut" });
            var entry = new Div
            {
                Class = ClassValue.Cx("ctx-item", ("danger", spec.Danger), ("disabled", !spec.Enabled)),
                Role = Role.MenuItem,
                TabIndex = spec.Enabled ? 0 : -1,
                AriaLabel = spec.Label,
                Children = row,
            };
            entry.Attributes["data-action"] = spec.ActionKey;
            if (spec.Enabled && spec.Invoke is { } action)
            {
                entry.OnClick = e =>
                {
                    e.PreventDefault();
                    e.StopPropagation();
                    CloseAndRun(store, action);
                };
                entry.OnKeyDown = e =>
                {
                    if (e.Key is "Enter" or " ")
                    {
                        e.PreventDefault();
                        e.StopPropagation();
                        CloseAndRun(store, action);
                    }
                };
            }
            children.Add(entry);
        }

        return new Fragment(
        [
            new Div
            {
                Class = "context-menu-backdrop",
                OnPointerDown = e =>
                {
                    e.PreventDefault();
                    e.StopPropagation();
                    RestoreRootFocus();
                    store.CloseContextMenu();
                },
            },
            new Div
            {
                Class = "context-menu",
                Role = Role.Menu,
                Style = $"left:{F(left)}px; top:{F(top)}px;",
                Children = children,
            },
        ]);
    }

    private void CloseAndRun(AppStore store, Action action)
    {
        RestoreRootFocus();
        store.CloseContextMenu();
        action();
    }

    private void RestoreRootFocus()
    {
        // Menu items are transient; return keyboard focus to the app root so shortcuts keep working after the
        // popup element is removed from the tree.
        try
        {
            if (Root?.RootElement is { } root && FindAppRoot(root) is { } app) app.Focus();
        }
        catch { }
    }

    private static Element? FindAppRoot(Element element)
    {
        if (element.HasClass("picasa-app")) return element;
        foreach (var child in element.Children)
        {
            if (FindAppRoot(child) is { } found) return found;
        }
        return null;
    }

    private static string F(double value) => Math.Round(value, 1).ToString(CultureInfo.InvariantCulture);
}
