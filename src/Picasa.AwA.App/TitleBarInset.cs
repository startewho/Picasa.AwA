using System;
using AwAUI;
using AwAUI.UI;

namespace Picasa.AwA.App;

/// <summary>
/// Reserves horizontal space for macOS native window traffic lights when using ExtendClientArea.
/// Returns an empty fragment on platforms without native title bar insets (Windows/Linux/Android/iOS).
/// </summary>
internal sealed class TitleBarInset : Component
{
    private readonly State<double> _left = new(0);
    private Window? _window;

    protected override void OnMount()
    {
        base.OnMount();
        _window = HostWindow;
        if (_window is not null)
        {
            _left.Value = _window.TitleBarInsets.Left;
            _window.TitleBarInsetsChanged += OnTitleBarInsetsChanged;
        }
    }

    protected override void OnUnmount()
    {
        if (_window is not null) _window.TitleBarInsetsChanged -= OnTitleBarInsetsChanged;
        _window = null;
        base.OnUnmount();
    }

    private void OnTitleBarInsetsChanged(Window window)
    {
        double left = window.TitleBarInsets.Left;
        if (Math.Abs(left - _left.Value) > 0.5) _left.Value = left;
    }

    protected override Node Build()
    {
        // Topbar already has 16px left padding; only add the extra width needed to clear native insets.
        double extra = Math.Max(0, _left.Value - 16);
        if (extra <= 0.5) return new Fragment();
        return new Div
        {
            Class = "titlebar-leading-inset",
            Style = $"width:{extra.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}px;flex-shrink:0",
        };
    }
}
