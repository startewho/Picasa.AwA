using System;
using AwA.Arc;
using AwAUI.Localization;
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

        string name = this.T("viewer.untitled");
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
        right.Add(Ui.IconButton(ArcIcons.ZoomOut, this.T("viewer.zoomOut"), _ => store.Stage.ZoomBy(0.8), size: "17px", extraClass: "zoom-step"));
        right.Add(new ZoomIndicator());
        right.Add(Ui.IconButton(ArcIcons.ZoomIn, this.T("viewer.zoomIn"), _ => store.Stage.ZoomBy(1.25), size: "17px", extraClass: "zoom-step"));
        right.Add(Ui.TextButton(this.T("viewer.fit"), null, _ => store.Stage.Fit(), "ghost small", extraClass: "desktop-only", tooltip: this.T("viewer.fitTooltip")));
        right.Add(Ui.TextButton("1:1", null, _ => store.Stage.ActualSize(), "ghost small", extraClass: "desktop-only", tooltip: this.T("viewer.actualTooltip")));
        if (isAnimation)
        {
            right.Add(Ui.IconButton(playing ? ArcIcons.Pause : ArcIcons.Play, playing ? this.T("viewer.pauseAnimation") : this.T("viewer.playAnimation"), _ => store.ToggleAnimationPlayback(), active: playing, size: "17px", tooltip: playing ? this.T("viewer.pauseAnimationTooltip") : this.T("viewer.playAnimationTooltip")));
        }
        right.Add(Ui.IconButton(ArcIcons.Heart, fav ? this.T("viewer.unfavorite") : this.T("viewer.favorite"), _ => store.ToggleFavoriteCurrent(), favorited: fav, size: "18px"));
        right.Add(Ui.IconButton(ArcIcons.Play, this.T("viewer.slideshow"), _ => store.StartSlideshow(), size: "18px", tooltip: this.T("viewer.slideshowTooltip")));
        right.Add(Ui.IconButton(ArcIcons.ScanText, this.T("viewer.extractQr"), _ => store.ExtractQrCode(), size: "18px", extraClass: "extract-qr-btn", tooltip: this.T("viewer.extractQrTooltip")));
        right.Add(Ui.IconButton(ArcIcons.Info, infoOpen ? this.T("viewer.hideInfo") : this.T("viewer.showInfo"), _ => store.ToggleInfo(), active: infoOpen, size: "18px", tooltip: this.T("viewer.infoTooltip")));
        right.Add(Ui.IconButton(ArcIcons.Rows2, stripOpen ? this.T("viewer.hideFilmstrip") : this.T("viewer.showFilmstrip"), _ => store.FilmstripOpen.Value = !store.FilmstripOpen.Value, active: stripOpen, size: "18px", tooltip: this.T("viewer.filmstripTooltip")));
        right.Add(Ui.IconButton(ArcIcons.Settings, this.T("common.settings"), _ => store.OpenSettings(), size: "18px", extraClass: "desktop-only"));
        right.Add(Ui.IconButton(light ? ArcIcons.Moon : ArcIcons.Sun, light ? this.T("common.toDarkTheme") : this.T("common.toLightTheme"), _ => store.ToggleTheme(), size: "18px"));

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
                    AriaLabel = this.T("viewer.backLibraryAria"),
                    OnClick = _ => store.GoLibrary(),
                    Children =
                    [
                        new Icon(ArcIcons.ArrowLeft) { Size = "18px" },
                        new Text(this.T("viewer.backLibrary")) { Class = "back-label" },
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
