using System;
using System.Globalization;
using AwA.Arc;
using AwAUI.Localization;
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
        string name = index >= 0 && index < entries.Count ? entries[index].Item.Name : this.T("slideshow.untitled");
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
                                new Text(paused ? this.T("slideshow.paused") : this.T("slideshow.playing")) { Class = "slideshow-count" },
                                new Text(counter.Length > 0 ? counter + " · " + name : name) { Class = "slideshow-name" },
                            ],
                        },
                        Ui.IconButton(ArcIcons.ChevronLeft, this.T("slideshow.prev"), _ => store.Previous(), size: "17px", extraClass: "small slideshow-btn"),
                        Ui.IconButton(paused ? ArcIcons.Play : ArcIcons.Pause, paused ? this.T("slideshow.resume") : this.T("slideshow.pause"), _ => store.ToggleSlideshowPause(), size: "17px", extraClass: "small slideshow-btn"),
                        Ui.IconButton(ArcIcons.ChevronRight, this.T("slideshow.next"), _ => store.Next(), size: "17px", extraClass: "small slideshow-btn"),
                        Ui.ChipButton(this.T("slideshow.interval", interval.ToString(CultureInfo.InvariantCulture)), ArcIcons.Timer, _ => store.CycleSlideshowInterval(), this.T("slideshow.intervalTooltip"), "slideshow-interval"),
                        Ui.IconButton(ArcIcons.X, this.T("slideshow.exit"), _ => store.StopSlideshow(), size: "17px", extraClass: "small slideshow-btn slideshow-exit"),
                    ],
                },
            ],
        };
    }
}
