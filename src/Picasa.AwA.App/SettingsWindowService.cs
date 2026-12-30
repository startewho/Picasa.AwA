using System;
using AwA.Arc;
using AwAUI;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;

namespace Picasa.AwA.App;

/// <summary>
/// Opens the settings UI in a standalone desktop window owned by the main window. Single-instance per app:
/// requesting settings again activates the existing window. Hosts without multi-window support (single-view
/// headless/browser lifetimes) fall back to the embedded settings surface.
/// </summary>
internal static class SettingsWindowService
{
    public const string WindowKey = "picasa-awa-settings";

    public static bool TryOpen(AppStore store)
    {
        var app = Application.Current;
        var manager = app?.WindowManager;
        if (manager is null || !manager.SupportsMultipleWindows) return false;
        var owner = manager.MainWindow;
        if (owner is null || !owner.IsShown || owner.IsClosed) return false;
        try
        {
            var existing = manager.Find(WindowKey);
            if (existing is not null && !existing.IsClosed)
            {
                if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
                existing.Activate();
                existing.BringToFront();
                return true;
            }
            var window = CreateWindow(store);
            manager.OpenOrActivate(WindowKey, () => window, owner);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Window CreateWindow(AppStore store)
    {
        bool light = store.IsLightTheme.Peek();
        var options = new WindowOptions
        {
            Title = store.Localization.T("app.settingsWindowTitle"),
            Size = new Size(1060, 748),
            MinWidth = 760,
            MinHeight = 560,
            Decorations = WindowDecorations.ExtendClientArea,
            CornerPreference = WindowCornerPreference.Round,
            Theme = light ? WindowTheme.Light : WindowTheme.Dark,
            ShowInTaskbar = false,
            Icon = AppIcon.CreateWindowBitmap(64),
        };
        var window = new Window(options)
        {
            Key = WindowKey,
            Content = new SettingsWindowRoot(store),
        };
        window.Closed += _ => store.NotifySettingsClosed();
        return window;
    }
}

/// <summary>Root component of the standalone settings window. Provides the shared store and theme to its children.</summary>
internal sealed class SettingsWindowRoot : Component
{
    private readonly AppStore _store;

    public SettingsWindowRoot(AppStore store) => _store = store;

    protected override string? GlobalStyleSheet => AppStyles.Css;

    protected override void OnMount()
    {
        base.OnMount();
        _store.SettingsCloseRequested += OnCloseRequested;
        if (Root is { } root)
        {
            ArcTheme.Attach(root);
            root.RootElement?.Focus();
        }
    }

    protected override void OnUnmount()
    {
        _store.SettingsCloseRequested -= OnCloseRequested;
        _store.NotifySettingsClosed();
        base.OnUnmount();
    }

    private void OnCloseRequested() => HostWindow?.Close();

    protected override Node Build()
    {
        bool light = _store.IsLightTheme.Value;
        string title = this.T("app.settingsWindowTitle");
        UseEffect(() =>
        {
            if (HostWindow is { } window)
            {
                window.Theme = light ? WindowTheme.Light : WindowTheme.Dark;
                window.Title = title;
            }
            return (Action?)null;
        }, light, title);
        var content = new Div
        {
            Class = ClassValue.Cx("picasa-app settings-window-root", ("theme-light", light)),
            TabIndex = 0,
            OnKeyDown = OnRootKeyDown,
            Children =
            [
                new SettingsTitleBar(),
                new SettingsView(),
            ],
        };
        return Provide(_store, new LocalizationProvider { Manager = _store.Localization, Child = content });
    }

    private void OnRootKeyDown(KeyEvent e)
    {
        if (e.Key != "Escape") return;
        e.PreventDefault();
        e.StopPropagation();
        _store.CloseSettings();
    }
}

/// <summary>Custom draggable title bar for the standalone settings window (caption region + window controls).</summary>
internal sealed class SettingsTitleBar : Component
{
    protected override Node Build()
    {
        var bar = new Div
        {
            Class = "settings-titlebar",
            Children =
            [
                new Div { Class = "settings-titlebar-mark", Children = [new Icon(ArcIcons.Image) { Size = "13px" }] },
                new Div
                {
                    Class = "settings-titlebar-text",
                    Children =
                    [
                        new Text("Picasa.AwA") { Class = "settings-titlebar-brand" },
                        new Text(this.T("app.settingsTitlebarSub")) { Class = "settings-titlebar-sub" },
                    ],
                },
                new Div { Class = "topbar-spacer" },
                new WindowControls(),
            ],
        };
        bar.Attributes["data-window-region"] = "caption";
        return bar;
    }
}
