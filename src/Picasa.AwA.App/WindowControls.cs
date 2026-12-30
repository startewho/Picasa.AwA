using System;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;

namespace Picasa.AwA.App;

/// <summary>
/// Custom caption buttons for the frameless/extended-client-area window. Native hit testing is provided through
/// data-window-region so Snap Layouts, dragging, double-click maximize and edge resizing keep working.
/// </summary>
internal sealed class WindowControls : Component
{
    private readonly State<bool> _maximized = new(false);
    private Window? _window;

    protected override void OnMount()
    {
        base.OnMount();
        _window = HostWindow;
        if (_window is not null)
        {
            _maximized.Value = _window.WindowState == WindowState.Maximized;
            _window.StateChanged += OnStateChanged;
        }
    }

    protected override void OnUnmount()
    {
        if (_window is not null) _window.StateChanged -= OnStateChanged;
        _window = null;
        base.OnUnmount();
    }

    private void OnStateChanged(Window window)
    {
        bool max = window.WindowState == WindowState.Maximized;
        if (_maximized.Value != max) _maximized.Value = max;
    }

    protected override Node Build()
    {
        var window = HostWindow ?? _window;
        if (window is null || OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser() || OperatingSystem.IsMacOS())
            return new Fragment();
        bool max = _maximized.Value || window.WindowState == WindowState.Maximized;

        return new Div
        {
            Class = "window-controls",
            Children =
            [
                CaptionButton(ArcIcons.Minus, this.T("window.minimize"), "minimize", () => (HostWindow ?? _window)?.Minimize()),
                CaptionButton(max ? ArcIcons.Copy : ArcIcons.Square, max ? this.T("window.restore") : this.T("window.maximize"), "maximize", () => (HostWindow ?? _window)?.ToggleMaximize()),
                CaptionButton(ArcIcons.X, this.T("window.close"), "close", () => (HostWindow ?? _window)?.Close()),
            ],
        };
    }

    private static Div CaptionButton(SvgDocument icon, string label, string region, Action onClick)
    {
        var button = new Div
        {
            Class = ClassValue.Cx("caption-btn", ("close", region == "close")),
            Role = Role.Button,
            TabIndex = 0,
            AriaLabel = label,
            OnClick = _ => onClick(),
            Children = [new Icon(icon) { Size = "14px" }],
        };
        button.Attributes["data-window-region"] = region;
        button.Attributes["data-label"] = label;
        return button;
    }
}
