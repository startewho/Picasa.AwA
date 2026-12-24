using System;
using AwA.Arc;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class ViewerTopBar : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (store.IsSlideshowActive.Value) return new Fragment();
        var entries = store.Entries.Value;
        int index = store.ActiveIndex.Value;
        var header = store.ActiveHeader.Value;
        _ = store.Favorites.Value;
        bool infoOpen = store.InfoOpen.Value;
        bool stripOpen = store.FilmstripOpen.Value;
        bool playing = store.IsAnimationPlaying.Value;
        bool light = store.IsLightTheme.Value;

        string name = "图片";
        string sub = "";
        bool fav = false;
        if (index >= 0 && index < entries.Count)
        {
            var item = entries[index].Item;
            name = item.Name;
            sub = $"{index + 1} / {entries.Count}";
            fav = store.IsFavorite(item);
            if (!string.IsNullOrEmpty(item.FolderName)) sub += "  ·  " + item.FolderName;
        }

        bool isAnimation = header is { FrameKind: FrameKind.Animation, FrameCount: > 1 };

        var right = new NodeList();
        right.Add(Ui.IconButton(ArcIcons.ZoomOut, "缩小", _ => store.Stage.ZoomBy(0.8), size: "17px", extraClass: "zoom-step"));
        right.Add(new ZoomIndicator());
        right.Add(Ui.IconButton(ArcIcons.ZoomIn, "放大", _ => store.Stage.ZoomBy(1.25), size: "17px", extraClass: "zoom-step"));
        right.Add(Ui.TextButton("适应", null, _ => store.Stage.Fit(), "ghost small", extraClass: "desktop-only", tooltip: "适应窗口（0）"));
        right.Add(Ui.TextButton("1:1", null, _ => store.Stage.ActualSize(), "ghost small", extraClass: "desktop-only", tooltip: "实际像素（1）"));
        if (isAnimation)
        {
            right.Add(Ui.IconButton(playing ? ArcIcons.Pause : ArcIcons.Play, playing ? "暂停动画" : "播放动画", _ => store.ToggleAnimationPlayback(), active: playing, size: "17px", tooltip: playing ? "暂停动画（空格）" : "播放动画（空格）"));
        }
        right.Add(Ui.IconButton(ArcIcons.Heart, fav ? "取消收藏" : "收藏", _ => store.ToggleFavoriteCurrent(), favorited: fav, size: "18px"));
        right.Add(Ui.IconButton(ArcIcons.Play, "幻灯片播放", _ => store.StartSlideshow(), size: "18px", tooltip: "幻灯片播放（F5）"));
        right.Add(Ui.IconButton(ArcIcons.Info, infoOpen ? "隐藏信息" : "图片信息", _ => store.InfoOpen.Value = !store.InfoOpen.Value, active: infoOpen, size: "18px", tooltip: "图片信息（I）"));
        right.Add(Ui.IconButton(ArcIcons.Rows2, stripOpen ? "隐藏预览带" : "显示预览带", _ => store.FilmstripOpen.Value = !store.FilmstripOpen.Value, active: stripOpen, size: "18px", tooltip: "底部缩略图预览带（F）"));
        right.Add(Ui.IconButton(ArcIcons.Settings, "设置", _ => store.OpenSettings(), size: "18px", extraClass: "desktop-only"));
        right.Add(Ui.IconButton(light ? ArcIcons.Moon : ArcIcons.Sun, light ? "切换到暗色主题" : "切换到亮色主题", _ => store.ToggleTheme(), size: "18px"));

        var bar = new Div
        {
            Class = "topbar viewer-topbar",
            Children =
            [
                new TitleBarInset(),
                new Div
                {
                    Class = "back-btn",
                    Role = Role.Button,
                    TabIndex = 0,
                    AriaLabel = "返回图库",
                    OnClick = _ => store.GoLibrary(),
                    Children =
                    [
                        new Icon(ArcIcons.ArrowLeft) { Size = "18px" },
                        new Text("图库") { Class = "back-label" },
                    ],
                },
                new Div
                {
                    Class = "file-title-wrap",
                    Children =
                    [
                        new Text(name) { Class = "file-title" },
                        new Text(sub) { Class = "file-sub" },
                    ],
                },
                new Div { Class = "topbar-spacer" },
                new Div { Class = "topbar-group zoom-group", Children = right },
                new WindowControls(),
            ],
        };
        bar.Attributes["data-window-region"] = "caption";
        return bar;
    }
}
