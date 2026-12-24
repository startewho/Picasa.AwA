using System;
using System.Collections.Generic;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class ViewerBody : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        bool slideshow = store.IsSlideshowActive.Value;
        bool showStrip = store.FilmstripOpen.Value && !slideshow;
        return new Fragment(
        [
            new ViewerTopBar(),
            new Div
            {
                Class = "viewer-body",
                Children =
                [
                    new Div
                    {
                        Class = "viewer-main",
                        Children =
                        [
                            new ViewerStage(),
                            new InfoPanel(),
                        ],
                    },
                    showStrip ? new Filmstrip() : null,
                    new ViewerStatusBar(),
                    new SlideshowOverlay(),
                ],
            },
        ]);
    }
}

internal sealed class ViewerStatusBar : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (store.IsSlideshowActive.Value) return new Fragment();
        var entries = store.Entries.Value;
        int index = store.ActiveIndex.Value;
        var header = store.ActiveHeader.Value;
        var phase = store.Phase.Value;
        var note = store.FrameNote.Value;
        bool playing = store.IsAnimationPlaying.Value;

        var children = new NodeList();
        if (index >= 0 && index < entries.Count)
        {
            var item = entries[index].Item;
            children.Add(new Text(item.Name) { Class = "status-file" });
            children.Add(new Text(FormatCatalog.NameOf(header?.FormatId ?? FormatCatalog.IdFromExtension(item.Extension))) { Class = "status-meta" });
            if (item.SizeBytes > 0) children.Add(new Text(DisplayFormatting.FileSize(item.SizeBytes)) { Class = "status-meta hide-mobile" });
        }
        if (header is not null)
        {
            children.Add(new Text($"{header.Width}×{header.Height}") { Class = "status-meta hide-mobile" });
            if (header.IsHdr) children.Add(new Text("HDR") { Class = "status-accent" });
            if (header.FrameKind == FrameKind.Animation && header.FrameCount > 1)
                children.Add(new Text(playing ? "动画播放中" : "动画已暂停") { Class = "status-meta" });
        }
        children.Add(new Div { Class = "status-spacer" });
        if (phase == DocumentPhase.Loading)
        {
            children.Add(new Text("正在解码…") { Class = "status-accent" });
        }
        else if (!string.IsNullOrEmpty(note))
        {
            children.Add(new Text(note) { Class = "status-accent" });
        }
        else
        {
            children.Add(new Text("滚轮/双指缩放 · 拖拽/惯性平移 · 右键菜单 · 双击适应/1:1") { Class = "status-meta desktop-only" });
        }

        return new Div { Class = "viewer-status", Children = children };
    }
}
