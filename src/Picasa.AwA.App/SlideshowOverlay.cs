using System;
using System.Globalization;
using AwA.Arc;
using AwAUI.UI;

namespace Picasa.AwA.App;

internal sealed class SlideshowOverlay : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (!store.IsSlideshowActive.Value) return new Fragment();
        var entries = store.Entries.Value;
        int index = store.ActiveIndex.Value;
        bool paused = store.IsSlideshowPaused.Value;
        int interval = store.SlideshowIntervalSeconds.Value;
        string name = index >= 0 && index < entries.Count ? entries[index].Item.Name : "图片";
        string counter = entries.Count > 0 ? $"{Math.Clamp(index, 0, entries.Count - 1) + 1} / {entries.Count}" : "";

        return new Div
        {
            Class = "slideshow-overlay",
            Children =
            [
                new Div
                {
                    Class = "slideshow-bar",
                    Children =
                    [
                        new Div
                        {
                            Class = "slideshow-info",
                            Children =
                            [
                                new Text(paused ? "幻灯片已暂停" : "幻灯片播放") { Class = "slideshow-count" },
                                new Text(counter.Length > 0 ? counter + " · " + name : name) { Class = "slideshow-name" },
                            ],
                        },
                        Ui.IconButton(ArcIcons.ChevronLeft, "上一张", _ => store.Previous(), size: "17px", extraClass: "small slideshow-btn"),
                        Ui.IconButton(paused ? ArcIcons.Play : ArcIcons.Pause, paused ? "继续播放" : "暂停幻灯片", _ => store.ToggleSlideshowPause(), size: "17px", extraClass: "small slideshow-btn"),
                        Ui.IconButton(ArcIcons.ChevronRight, "下一张", _ => store.Next(), size: "17px", extraClass: "small slideshow-btn"),
                        Ui.ChipButton(interval.ToString(CultureInfo.InvariantCulture) + " 秒", ArcIcons.Timer, _ => store.CycleSlideshowInterval(), "切换幻灯片切换间隔", "slideshow-interval"),
                        Ui.IconButton(ArcIcons.X, "退出幻灯片", _ => store.StopSlideshow(), size: "17px", extraClass: "small slideshow-btn slideshow-exit"),
                    ],
                },
            ],
        };
    }
}
