using System;
using System.Collections.Generic;
using AwA.Arc;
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
                title = "还没有收藏的照片";
                desc = "查看照片时点击右上角的爱心，喜欢的图片会集中出现在这里。";
                break;
            case LibrarySource.Recent:
                title = "还没有最近查看的照片";
                desc = "打开过的图片会自动记录在这里，方便你快速回到刚才看过的画面。";
                break;
            default:
                if (browser)
                {
                    title = "开始在线看图";
                    desc = "选择本地文件夹或图片，解码与查看全部在浏览器内完成，图片不会上传到服务器。";
                }
                else
                {
                    title = "开始浏览你的照片";
                    desc = "选择一个文件夹，像 Picasa 一样专注看图：中间是大图舞台，底部是缩略图预览带，左侧是文件夹与图库。";
                }
                break;
        }

        var quick = AppStore.GetQuickFolders();
        var quickNodes = new NodeList();
        foreach (var q in quick)
        {
            var path = q.Path;
            quickNodes.Add(Ui.ChipButton(q.Label, ArcIcons.FolderOpen, e => { _ = store.LoadFolderAsync(path, enterFirst: true); }, "打开 " + path));
        }

        var actions = new NodeList();
        bool filesFirst = mobile || !canPickFolder;
        if (filesFirst)
        {
            actions.Add(Ui.TextButton("选择图片", ArcIcons.FileImage, e => { _ = store.OpenFilesPickerAsync(platform); }, "accent", tooltip: "从文件选择器中选择一张或多张图片"));
            if (canPickFolder)
                actions.Add(Ui.TextButton("打开文件夹", ArcIcons.FolderOpen, e => { _ = store.OpenFolderPickerAsync(platform); }, "soft"));
        }
        else
        {
            actions.Add(Ui.TextButton("打开文件夹", ArcIcons.FolderOpen, e => { _ = store.OpenFolderPickerAsync(platform); }, "accent"));
            actions.Add(Ui.TextButton("选择图片文件", ArcIcons.FileImage, e => { _ = store.OpenFilesPickerAsync(platform); }, "soft"));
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
        children.Add(new Text("支持 JPEG、PNG / APNG、WebP、GIF、TIFF、BMP、ICO / CUR、QOI、Netpbm、JPEG 2000、JBIG2、HEIC 等格式。") { Class = "empty-hint" });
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
