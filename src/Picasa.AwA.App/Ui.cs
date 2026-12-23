using System;
using AwA.Arc;
using AwAUI.Svg;
using AwAUI.UI;

namespace Picasa.AwA.App;

internal static class Ui
{
    public static Node IconNode(SvgDocument document, string size = "18px") => new Icon(document) { Size = size };

    public static Node IconButton(
        SvgDocument icon,
        string label,
        Action<PointerEvent>? onClick,
        bool active = false,
        bool disabled = false,
        bool favorited = false,
        string size = "18px",
        string extraClass = "",
        string? tooltip = null)
    {
        var button = new Div
        {
            Class = ClassValue.Cx("icon-btn", ("active", active), ("favorited", favorited), ("disabled", disabled), (extraClass, extraClass.Length > 0)),
            Role = Role.Button,
            TabIndex = 0,
            AriaLabel = label,
            OnClick = disabled ? null : onClick,
            Children = [new Icon(icon) { Size = size }],
        };
        button.Attributes["data-label"] = label;
        if (disabled) return button;
        return new Tooltip
        {
            Content = tooltip ?? label,
            Children = [button],
        };
    }

    public static Node TextButton(string label, SvgDocument? icon, Action<PointerEvent> onClick, string variant = "soft", string extraClass = "", string? tooltip = null)
    {
        var children = new NodeList();
        if (icon is not null) children.Add(new Icon(icon) { Size = "16px" });
        children.Add(new Text(label));
        var button = new Div
        {
            Class = ClassValue.Cx("btn " + variant, (extraClass, extraClass.Length > 0)),
            Role = Role.Button,
            TabIndex = 0,
            AriaLabel = label,
            OnClick = onClick,
            Children = children,
        };
        if (tooltip is null) return button;
        return new Tooltip { Content = tooltip, Children = [button] };
    }

    public static Node ChipButton(string label, SvgDocument icon, Action<PointerEvent> onClick, string? tooltip = null, string extraClass = "")
    {
        var button = new Div
        {
            Class = ClassValue.Cx("chip-btn", (extraClass, extraClass.Length > 0)),
            Role = Role.Button,
            TabIndex = 0,
            OnClick = onClick,
            Children =
            [
                new Icon(icon) { Size = "15px" },
                new Text(label) { Class = "chip-text" },
            ],
        };
        return tooltip is null ? button : new Tooltip { Content = tooltip, Children = [button] };
    }

    public static Node VerticalDivider() => new Div { Class = "topbar-divider" };
}
