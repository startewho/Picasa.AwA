using System;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;

namespace Picasa.AwA.App;

internal sealed class LibraryTopBar : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var platform = Platform;
        bool mobile = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
        bool filesFirst = mobile || !AppStore.CanPickFolder(platform);
        bool light = store.IsLightTheme.Value;

        var searchBox = new Div
        {
            Class = "search-box",
            Children =
            [
                new Icon(ArcIcons.Search) { Size = "15px" },
                new AwAUI.UI.Input
                {
                    Class = "search-input",
                    Value = store.SearchQuery.Value,
                    Placeholder = this.T("library.search.placeholder"),
                    InputType = "search",
                    AutoCorrect = "off",
                    AutoCapitalize = "off",
                    OnInput = e => store.SetSearch(e.Value),
                },
            ],
        };
        searchBox.Attributes["data-window-region"] = "client";

        var bar = new Div
        {
            Class = "topbar",
            Children =
            [
                new TitleBarInset(),
                Ui.IconButton(ArcIcons.Menu, this.T("library.topbar.menu"), _ => store.SidebarOpen.Value = true, size: "20px", extraClass: "mobile-only"),
                new Div
                {
                    Class = "brand",
                    Children =
                    [
                        new Div { Class = "brand-mark", Children = [new Icon(ArcIcons.Image) { Size = "18px" }] },
                        new Div
                        {
                            Class = "brand-text",
                            Children =
                            [
                                new Text("Picasa.AwA") { Class = "brand-title" },
                                new Text(this.T("library.topbar.subtitle")) { Class = "brand-subtitle" },
                            ],
                        },
                    ],
                },
                new Div
                {
                    Class = "desktop-only",
                    Children =
                    [
                        Ui.TextButton(filesFirst ? this.T("library.topbar.chooseImages") : this.T("library.topbar.openFolder"), filesFirst ? ArcIcons.FileImage : ArcIcons.FolderOpen, e =>
                        {
                            if (filesFirst) _ = store.OpenFilesPickerAsync(platform);
                            else _ = store.OpenFolderPickerAsync(platform);
                        }, variant: "soft"),
                    ],
                },
                searchBox,
                new Div { Class = "topbar-spacer" },
                Ui.IconButton(light ? ArcIcons.Moon : ArcIcons.Sun, light ? this.T("common.toDarkTheme") : this.T("common.toLightTheme"), _ => store.ToggleTheme(), size: "18px"),
                new Div
                {
                    Class = "topbar-group desktop-only",
                    Children =
                    [
                        Ui.IconButton(ArcIcons.FileImage, this.T("library.topbar.chooseFiles"), e => { _ = store.OpenFilesPickerAsync(platform); }),
                        Ui.IconButton(ArcIcons.Settings, this.T("common.settings"), e => store.OpenSettings(), size: "18px"),
                    ],
                },
                new WindowControls(),
            ],
        };
        // The whole bar is the custom caption area; interactive children (buttons, input) resolve as client.
        bar.Attributes["data-window-region"] = "caption";
        return bar;
    }
}
