using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AwA.Arc;
using AwAUI;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using Picasa.AwA.Core;
using ArcButton = AwA.Arc.Button;
using ArcInput = AwA.Arc.Input;

namespace Picasa.AwA.App;

/// <summary>
/// Full-window settings page built from AwA.Arc primitives (Card, Button, ActionButton, Input, Field, Switch,
/// Badge, Alert, EmptyState, ScrollArea). Rendered as an overlay so opening settings from the viewer never
/// detaches/unloads the active image.
/// </summary>
internal sealed class SettingsOverlay : Component
{
    private const string AssociationSection = "associations";
    private const string ExternalAppsSection = "external";

    private readonly State<string> _section = new(AssociationSection);
    private readonly State<string> _name = new("");
    private readonly State<string> _path = new("");
    private readonly State<string> _args = new("");
    private AppStore? _store;
    private PlatformServices? _platform;

    protected override Node Build()
    {
        var store = Use<AppStore>();
        _store = store;
        if (!store.SettingsOpen.Value) return new Fragment();
        _platform = Platform;

        var apps = store.ExternalApps.Value;
        var associated = store.AssociatedExtensions.Value;
        bool associationSupported = FileAssociationBridge.IsSupported;
        string section = _section.Value;
        int totalExtensions = FormatCatalog.AllExtensions
            .Select(e => e.Trim().TrimStart('.').ToLowerInvariant())
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        int associatedCount = associated.Count(e => ContainsAssociation(associated, e));

        return new Div
        {
            Class = "settings-overlay",
            Children =
            [
                BuildNavigation(store, section, apps, associationSupported, associatedCount),
                BuildMain(store, section, apps, associated, associationSupported, associatedCount, totalExtensions),
            ],
        };
    }

    private Div BuildNavigation(
        AppStore store,
        string section,
        IReadOnlyList<ExternalApp> apps,
        bool associationSupported,
        int associatedCount)
    {
        var items = new NodeList
        {
            NavButton(AssociationSection, "文件关联", ArcIcons.FileImage, associationSupported ? associatedCount.ToString(CultureInfo.InvariantCulture) : "", section == AssociationSection),
            NavButton(ExternalAppsSection, "用其他软件打开", ArcIcons.ExternalLink, apps.Count > 0 ? apps.Count.ToString(CultureInfo.InvariantCulture) : "", section == ExternalAppsSection),
        };
        var back = new ArcButton
        {
            Variant = ButtonVariant.Ghost,
            Size = ControlSize.Medium,
            Class = "settings-nav-btn settings-back-btn",
            OnClick = _ => store.CloseSettings(),
            Children =
            [
                new Icon(ArcIcons.ArrowLeft) { Size = "17px" },
                new Text("返回") { Class = "settings-nav-label" },
            ],
        };
        return new Div
        {
            Class = "settings-nav",
            Children =
            [
                new Div
                {
                    Class = "settings-nav-brand",
                    Children =
                    [
                        new Div { Class = "settings-brand-mark", Children = [new Icon(ArcIcons.Settings) { Size = "17px" }] },
                        new Div
                        {
                            Class = "settings-brand-text",
                            Children =
                            [
                                new Text("设置") { Class = "settings-brand-title" },
                                new Text("Picasa.AwA") { Class = "settings-brand-sub" },
                            ],
                        },
                    ],
                },
                new Div { Class = "settings-nav-items", Children = items },
                new Div
                {
                    Class = "settings-nav-footer",
                    Children =
                    [
                        back,
                        new Text("设置即时生效并保存在本机") { Class = "settings-nav-hint" },
                    ],
                },
            ],
        };
    }

    private ArcButton NavButton(string id, string label, SvgDocument icon, string count, bool active)
    {
        var children = new NodeList
        {
            new Icon(icon) { Size = "17px" },
            new Text(label) { Class = "settings-nav-label" },
        };
        if (count.Length > 0)
        {
            children.Add(new Badge
            {
                Variant = active ? BadgeVariant.Accent : BadgeVariant.Secondary,
                Children = [count],
            });
        }
        return new ArcButton
        {
            Variant = active ? ButtonVariant.Secondary : ButtonVariant.Ghost,
            Size = ControlSize.Medium,
            OnClick = _ => _section.Value = id,
            Class = "settings-nav-btn settings-nav-" + id + (active ? " active" : ""),
            Children = children,
        };
    }

    private Div BuildMain(
        AppStore store,
        string section,
        IReadOnlyList<ExternalApp> apps,
        IReadOnlyList<string> associated,
        bool associationSupported,
        int associatedCount,
        int totalExtensions)
    {
        bool association = section == AssociationSection;
        string title = association ? "文件关联" : "用其他软件打开";
        string subtitle = association
            ? "选择哪些图片格式使用 Picasa.AwA 打开"
            : "配置多个外部程序，并从图片右键菜单快速调用";
        var head = new Div
        {
            Class = "settings-main-head",
            Children =
            [
                new Div
                {
                    Class = "settings-title-wrap",
                    Children =
                    [
                        new Text(title) { Class = "settings-title" },
                        new Text(subtitle) { Class = "settings-subtitle" },
                    ],
                },
                new Div { Class = "topbar-spacer" },
                new WindowControls(),
            ],
        };
        head.Attributes["data-window-region"] = "caption";
        Node content = association
            ? BuildAssociationsSection(store, associated, associationSupported, associatedCount, totalExtensions)
            : BuildExternalAppsSection(store, apps);
        return new Div
        {
            Class = "settings-main",
            Children =
            [
                head,
                new ScrollArea
                {
                    Class = "settings-scroll-area",
                    ShowFadeMask = false,
                    FadeSizePx = 0,
                    Children = [content],
                },
            ],
        };
    }

    private static Node BuildAssociationsSection(
        AppStore store,
        IReadOnlyList<string> associated,
        bool supported,
        int associatedCount,
        int totalExtensions)
    {
        if (!supported)
        {
            return new Div
            {
                Class = "settings-section",
                Children =
                [
                    new EmptyState
                    {
                        Class = "settings-empty",
                        Icon = ArcIcons.FileImage,
                        Title = "文件关联仅支持 Windows 桌面版",
                        Description = "当前系统请在系统设置中手动将图片默认打开方式配置为 Picasa.AwA。",
                    },
                ],
            };
        }

        var cards = new NodeList();
        foreach (var format in FormatCatalog.Formats)
        {
            string[] exts = NormalizeExtensions(format.Extensions);
            if (exts.Length == 0) continue;
            int on = 0;
            foreach (string ext in exts)
                if (ContainsAssociation(associated, ext)) on++;
            bool all = on == exts.Length;
            bool partial = on > 0 && !all;
            string[] captured = exts;
            string formatName = format.Name;
            bool active = all;
            var card = new Card
            {
                Interactive = true,
                OnClick = _ => store.ToggleFormatAssociation(formatName, captured),
                Class = "assoc-card assoc-format-" + format.Id + (all ? " active" : "") + (partial ? " partial" : ""),
                Children =
                [
                    new Div { Class = "assoc-badge", Children = [new Icon(ArcIcons.FileImage) { Size = "18px" }] },
                    new Div
                    {
                        Class = "assoc-main",
                        Children =
                        [
                            new Text(formatName) { Class = "assoc-name" },
                            new Text(string.Join("  ", captured.Select(e => "." + e))) { Class = "assoc-exts" },
                        ],
                    },
                    new Div
                    {
                        Class = "assoc-side",
                        Children =
                        [
                            new Badge
                            {
                                Variant = active ? BadgeVariant.Accent : partial ? BadgeVariant.Warning : BadgeVariant.Outline,
                                Children = [active ? "已关联" : partial ? "部分" : "未关联"],
                            },
                            new Switch { Checked = all, Class = "assoc-switch" },
                        ],
                    },
                ],
            };
            cards.Add(card);
        }

        return new Div
        {
            Class = "settings-section",
            Children =
            [
                new Card
                {
                    Class = "settings-card",
                    Children =
                    [
                        new CardHeader
                        {
                            Children =
                            [
                                new CardTitle { Children = [new Text("文件打开关联")] },
                                new CardDescription { Children = [new Text("写入当前用户注册表，无需管理员权限；点击格式卡片即可切换关联。")] },
                            ],
                        },
                        new CardContent
                        {
                            Children =
                            [
                                new Div
                                {
                                    Class = "settings-summary-row",
                                    Children =
                                    [
                                        new Badge
                                        {
                                            Variant = BadgeVariant.Accent,
                                            Children = [$"已关联 {associatedCount} / {totalExtensions} 种扩展名"],
                                        },
                                        new Div { Class = "topbar-spacer" },
                                        SettingsAction("全部关联", ArcIcons.Check, ButtonVariant.Primary, () => store.SetAllFileAssociations(true), "settings-action-assoc-all"),
                                        SettingsAction("取消全部", ArcIcons.X, ButtonVariant.Secondary, () => store.SetAllFileAssociations(false), "settings-action-assoc-clear"),
                                        SettingsAction("系统默认应用", ArcIcons.ExternalLink, ButtonVariant.Ghost, () => store.OpenDefaultAppsSettings(), "settings-action-default-apps"),
                                    ],
                                },
                                new Div { Class = "assoc-grid", Children = cards },
                            ],
                        },
                    ],
                },
                new Alert
                {
                    Class = "settings-alert",
                    Tone = AlertTone.Warning,
                    Icon = ArcIcons.Info,
                    Title = "关于 Windows 默认应用",
                    Description = "Windows 10/11 可能由“设置 → 默认应用”中的用户选择覆盖本机关联；若双击图片仍由其他程序打开，请点“系统默认应用”确认。",
                },
            ],
        };
    }

    private Node BuildExternalAppsSection(AppStore store, IReadOnlyList<ExternalApp> apps)
    {
        var addCard = new Card
        {
            Class = "settings-card",
            Children =
            [
                new CardHeader
                {
                    Children =
                    [
                        new CardTitle { Children = [new Text("添加外部程序")] },
                        new CardDescription { Children = [new Text("配置常用图片软件（如 Photoshop、GIMP、VS Code）；添加后按名称出现在图片右键菜单中。")] },
                    ],
                },
                new CardContent
                {
                    Children =
                    [
                        new Div
                        {
                            Class = "settings-form-fields",
                            Children =
                            [
                                new Field
                                {
                                    Label = "名称",
                                    Children = [ArcInput(_name, "例如 Photoshop", "settings-name-input")],
                                },
                                new Field
                                {
                                    Label = "程序",
                                    Children =
                                    [
                                        new Div
                                        {
                                            Class = "settings-path-row",
                                            Children =
                                            [
                                                ArcInput(_path, "程序路径，例如 C:\\Program Files\\...\\app.exe", "settings-path-input"),
                                                new ArcButton
                                                {
                                                    Variant = ButtonVariant.Secondary,
                                                    Size = ControlSize.Medium,
                                                    Class = "settings-browse-btn",
                                                    OnClick = e => { _ = BrowseExecutableAsync(); },
                                                    Children =
                                                    [
                                                        new Icon(ArcIcons.FolderOpen) { Size = "15px" },
                                                        new Text("浏览…"),
                                                    ],
                                                },
                                            ],
                                        },
                                    ],
                                },
                                new Field
                                {
                                    Label = "参数",
                                    Description = "可选，例如 --new-window {file}；{file} 会替换为带引号的图片路径，留空或未包含占位符时自动在末尾追加图片路径。",
                                    Children = [ArcInput(_args, "可选，例如 --new-window {file}", "settings-args-input")],
                                },
                            ],
                        },
                    ],
                },
                new CardFooter
                {
                    Children =
                    [
                        SettingsAction("添加外部程序", ArcIcons.Plus, ButtonVariant.Primary, () =>
                        {
                            if (store.AddExternalApp(_name.Value, _path.Value, _args.Value))
                            {
                                _name.Value = "";
                                _path.Value = "";
                                _args.Value = "";
                            }
                        }, "settings-action-add-app"),
                    ],
                },
            ],
        };

        var listChildren = new NodeList
        {
            new CardHeader
            {
                Children =
                [
                    new CardTitle { Children = [new Text($"已配置的外部程序（{apps.Count}）")] },
                    new CardDescription { Children = [new Text("右键点击图片或查看器画面，选择对应程序即可打开当前图片。")] },
                ],
            },
        };
        if (apps.Count == 0)
        {
            listChildren.Add(new CardContent
            {
                Children =
                [
                    new EmptyState
                    {
                        Class = "settings-app-empty",
                        Icon = ArcIcons.ExternalLink,
                        Title = "尚未配置外部程序",
                        Description = "添加后会显示在图片右键菜单中；未配置时右键菜单会提供“用其他软件打开…”入口直达本页。",
                    },
                ],
            });
        }
        else
        {
            var rows = new NodeList();
            for (int i = 0; i < apps.Count; i++)
            {
                var app = apps[i];
                int index = i;
                string detail = app.ExecutablePath;
                if (!string.IsNullOrWhiteSpace(app.Arguments)) detail += "    " + app.Arguments;
                var remove = new ArcButton
                {
                    Variant = ButtonVariant.Ghost,
                    Size = ControlSize.Small,
                    Class = "settings-remove-btn",
                    OnClick = _ => store.RemoveExternalApp(index),
                    Children = [new Icon(ArcIcons.Trash2) { Size = "16px" }],
                };
                rows.Add(new Card
                {
                    Class = "app-row-card",
                    Children =
                    [
                        new Div { Class = "app-icon", Children = [new Icon(ArcIcons.ExternalLink) { Size = "16px" }] },
                        new Div
                        {
                            Class = "app-main",
                            Children =
                            [
                                new Text(app.Name) { Class = "app-name" },
                                new Text(detail) { Class = "app-path" },
                            ],
                        },
                        remove,
                    ],
                });
            }
            listChildren.Add(new CardContent { Children = [new Div { Class = "app-list", Children = rows }] });
        }
        return new Div
        {
            Class = "settings-section",
            Children =
            [
                addCard,
                new Card { Class = "settings-card", Children = listChildren },
                new Alert
                {
                    Class = "settings-alert",
                    Tone = AlertTone.Neutral,
                    Icon = ArcIcons.Info,
                    Title = "提示",
                    Description = "仅桌面版支持调用外部程序；参数模板中的 {file} 会替换为带引号的图片路径，模板不含 {file} 时图片路径自动追加在参数末尾。",
                },
            ],
        };
    }

    private static ActionButton SettingsAction(string label, SvgDocument icon, ButtonVariant variant, Action action, string extraClass)
    {
        var button = new ActionButton
        {
            Label = label,
            Icon = icon,
            Variant = variant,
            Size = ControlSize.Small,
            Class = extraClass,
            OnAction = action,
        };
        return button;
    }

    private static Node ArcInput(State<string> state, string placeholder, string extraClass) => new ArcInput
    {
        Class = extraClass,
        Value = state.Value,
        Placeholder = placeholder,
        Variant = FieldVariant.Outline,
        Size = ControlSize.Medium,
        OnInput = e => state.Value = e.Value,
    };

    private static string[] NormalizeExtensions(IReadOnlyList<string> extensions)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (string raw in extensions)
        {
            string ext = raw.Trim().TrimStart('.').ToLowerInvariant();
            if (ext.Length == 0 || !seen.Add(ext)) continue;
            result.Add(ext);
        }
        return result.ToArray();
    }

    private static bool ContainsAssociation(IReadOnlyList<string> associated, string ext)
    {
        foreach (string item in associated)
            if (string.Equals(item.TrimStart('.'), ext, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private async Task BrowseExecutableAsync()
    {
        var platform = _platform;
        var store = _store;
        if (platform is null || store is null) return;
        try
        {
            var options = new FilePickerOptions { Title = "选择外部程序" };
            var filter = new FilePickerFileType(OperatingSystem.IsWindows() ? "可执行程序" : "程序");
            if (OperatingSystem.IsWindows())
            {
                filter.Patterns.Add("*.exe");
                filter.Patterns.Add("*.bat");
                filter.Patterns.Add("*.cmd");
            }
            else
            {
                filter.Patterns.Add("*");
            }
            options.FileTypes.Add(filter);
            var result = await platform.Files.PickFilesAsync(options).ConfigureAwait(false);
            if (result.Status == PickerStatus.Cancelled) return;
            if (!result.IsOk || result.Value is null || result.Value.Count == 0)
            {
                if (result.Status == PickerStatus.Unsupported) store.Post(() => store.Toast("当前平台不支持文件选择器"));
                return;
            }
            string path = result.Value[0].Path ?? "";
            if (string.IsNullOrWhiteSpace(path)) path = result.Value[0].Name;
            string defaultName = "";
            try { defaultName = Path.GetFileNameWithoutExtension(path); } catch { }
            store.Post(() =>
            {
                _path.Value = path;
                if (string.IsNullOrWhiteSpace(_name.Value)) _name.Value = defaultName;
            });
        }
        catch (Exception ex)
        {
            store.Post(() => store.Toast("选择外部程序失败：" + ex.Message));
        }
    }
}
