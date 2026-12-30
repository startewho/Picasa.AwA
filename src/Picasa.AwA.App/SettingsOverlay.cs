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
/// Embedded fallback shown only on hosts without multi-window support (single-view headless/browser lifetimes).
/// On desktop the same <see cref="SettingsView"/> is hosted in a standalone <see cref="Window"/>.
/// </summary>
internal sealed class SettingsOverlay : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (!store.SettingsOpen.Value || store.SettingsInSeparateWindow.Value) return new Fragment();
        return new Div
        {
            Class = "settings-overlay",
            Children =
            [
                new Div
                {
                    Class = "settings-embedded-root",
                    Children = [new SettingsView { Embedded = true }],
                },
            ],
        };
    }
}

/// <summary>
/// Settings UI (left navigation + right content) built from AwA.Arc primitives.
/// Shared between the standalone settings window and the embedded fallback.
/// </summary>
internal sealed class SettingsView : Component
{
    private const string AssociationSection = "associations";
    private const string ExternalAppsSection = "external";
    private const string BrowsingSection = "browsing";

    private readonly State<string> _section = new(AssociationSection);
    private readonly State<string> _filter = new("all");
    private readonly State<string> _name = new("");
    private readonly State<string> _path = new("");
    private readonly State<string> _args = new("");
    private readonly State<bool> _dialogOpen = new(false);
    private readonly State<int> _editIndex = new(-1);
    private AppStore? _store;
    private PlatformServices? _platform;

    public bool Embedded { get; init; }

    protected override Node Build()
    {
        var store = Use<AppStore>();
        _store = store;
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

        var layout = new Div
        {
            Class = "settings-layout",
            OnKeyDown = OnLayoutKeyDown,
            Children =
            [
                BuildNavigation(store, section, apps, associationSupported, associatedCount),
                BuildMain(store, section, apps, associated, associationSupported, associatedCount, totalExtensions),
            ],
        };
        if (!_dialogOpen.Value) return layout;
        return new Fragment([layout, BuildDialog(store, apps)]);
    }

    private void OnLayoutKeyDown(KeyEvent e)
    {
        if (e.Key != "Escape" || _store is null) return;
        if (_dialogOpen.Peek())
        {
            _dialogOpen.Value = false;
            _editIndex.Value = -1;
            e.PreventDefault();
            e.StopPropagation();
            return;
        }
        if (Embedded)
        {
            _store.CloseSettings();
            e.PreventDefault();
            e.StopPropagation();
        }
    }

    private Div BuildNavigation(
        AppStore store,
        string section,
        IReadOnlyList<ExternalApp> apps,
        bool associationSupported,
        int associatedCount)
    {
        var children = new NodeList
        {
            new Text("偏好设置") { Class = "settings-kicker" },
            NavButton(AssociationSection, "文件关联", ArcIcons.FileImage, associationSupported ? associatedCount.ToString(CultureInfo.InvariantCulture) : "", section == AssociationSection),
            NavButton(ExternalAppsSection, "用其他软件打开", ArcIcons.ExternalLink, apps.Count > 0 ? apps.Count.ToString(CultureInfo.InvariantCulture) : "", section == ExternalAppsSection),
            NavButton(BrowsingSection, "浏览", ArcIcons.Folder, "", section == BrowsingSection),
            new Div { Class = "settings-nav-spacer" },
        };
        if (Embedded)
        {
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
            children.Add(back);
        }
        return new Div { Class = "settings-nav", Children = children };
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
        bool browsing = section == BrowsingSection;
        var head = new NodeList
        {
            new Text(association ? "文件关联" : browsing ? "浏览" : "用其他软件打开") { Class = "settings-main-title" },
            new Div { Class = "topbar-spacer" },
        };
        if (association)
        {
            if (associationSupported)
                head.Add(SettingsAction("默认应用设置", ArcIcons.ExternalLink, ButtonVariant.Ghost, () => store.OpenDefaultAppsSettings(), "settings-action-default-apps"));
        }
        else if (!browsing)
        {
            head.Add(SettingsAction("添加程序", ArcIcons.Plus, ButtonVariant.Primary, () => OpenDialog(store, -1), "settings-action-add-app"));
        }
        var mainHead = new Div { Class = "settings-main-head", Children = head };
        Node content = association
            ? BuildAssociationsSection(store, associated, associationSupported, associatedCount, totalExtensions)
            : browsing ? BuildBrowsingSection(store) : BuildExternalAppsSection(store, apps);
        return new Div
        {
            Class = "settings-main",
            Children =
            [
                mainHead,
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

    private Node BuildAssociationsSection(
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
                        Title = "仅 Windows 支持文件关联",
                    },
                ],
            };
        }

        int percent = totalExtensions > 0 ? (int)Math.Round(associatedCount * 100.0 / totalExtensions) : 0;
        var summary = new Card
        {
            Class = "assoc-summary",
            Children =
            [
                new ProgressRing
                {
                    Class = "assoc-ring",
                    Value = associatedCount,
                    Maximum = Math.Max(1, totalExtensions),
                    IsValueVisible = true,
                    ValueFormatter = v => totalExtensions > 0 ? $"{(int)Math.Round(v * 100.0 / totalExtensions)}%" : "0%",
                    Size = 58f,
                    StrokeWidth = 5f,
                    Tone = ProgressRingTone.Accent,
                },
                new Div
                {
                    Class = "assoc-summary-title",
                    Children =
                    [
                        new Text("已关联") { Class = "assoc-summary-label" },
                        new Text(associatedCount.ToString(CultureInfo.InvariantCulture)) { Class = "assoc-summary-count" },
                        new Text($"/ {totalExtensions} 个扩展名") { Class = "assoc-summary-label" },
                    ],
                },
                new Div { Class = "topbar-spacer" },
                SettingsAction("取消全部", ArcIcons.X, ButtonVariant.Secondary, () => store.SetAllFileAssociations(false), "settings-action-assoc-clear"),
                SettingsAction("全部关联", ArcIcons.Check, ButtonVariant.Primary, () => store.SetAllFileAssociations(true), "settings-action-assoc-all"),
            ],
        };

        var filter = new SegmentedControl
        {
            Class = "settings-filter",
            Options =
            [
                new SegmentedOption("all", "全部", null!, true),
                new SegmentedOption("on", "已关联", null!, true),
                new SegmentedOption("off", "未关联", null!, true),
            ],
            Value = _filter.Value,
            OnValueChange = value => _filter.Value = value,
            Size = ControlSize.Small,
        };

        var rows = new NodeList();
        foreach (var format in FormatCatalog.Formats)
        {
            string[] exts = NormalizeExtensions(format.Extensions);
            if (exts.Length == 0) continue;
            int on = 0;
            foreach (string ext in exts)
                if (ContainsAssociation(associated, ext)) on++;
            bool all = on == exts.Length;
            bool any = on > 0;
            string filterMode = _filter.Value;
            if (filterMode == "on" && !any) continue;
            if (filterMode == "off" && any) continue;
            string[] captured = exts;
            string formatName = format.Name;
            var row = new Div
            {
                Class = "assoc-row" + (all ? " active" : ""),
                Children =
                [
                    new Div
                    {
                        Class = "assoc-tile fmt-" + format.Id,
                        Children = [new Text(exts[0].ToUpperInvariant()) { Class = "assoc-tile-text" }],
                    },
                    new Div
                    {
                        Class = "assoc-row-main",
                        Children =
                        [
                            new Text(formatName) { Class = "assoc-name" },
                            new Text(string.Join("  ", exts.Select(e => "." + e))) { Class = "assoc-exts" },
                        ],
                    },
                    new Switch
                    {
                        Class = "assoc-switch",
                        Checked = all,
                        OnCheckedChange = value => store.SetFormatAssociation(formatName, captured, value),
                    },
                ],
            };
            row.Attributes["data-format"] = format.Id;
            rows.Add(row);
        }

        var sectionChildren = new NodeList { summary, filter };
        if (rows.Count > 0)
        {
            sectionChildren.Add(new Card
            {
                Class = "assoc-list",
                Children = [new Div { Class = "assoc-rows", Children = rows }],
            });
        }
        else
        {
            sectionChildren.Add(new EmptyState
            {
                Class = "settings-empty",
                Icon = ArcIcons.FileImage,
                Title = _filter.Value == "on" ? "没有已关联的格式" : "没有未关联的格式",
            });
        }
        return new Div { Class = "settings-section", Children = sectionChildren };
    }

    private Node BuildBrowsingSection(AppStore store)
    {
        var subfoldersCard = new Card
        {
            Class = "browse-setting-card",
            Children =
            [
                new Div
                {
                    Class = "browse-setting-icon",
                    Children = [new Icon(ArcIcons.FolderOpen) { Size = "18px" }],
                },
                new Div
                {
                    Class = "browse-setting-main",
                    Children =
                    [
                        new Text("查看子文件夹") { Class = "browse-setting-title" },
                        new Text("打开或拖入文件夹时包含子文件夹中的图片") { Class = "browse-setting-desc" },
                    ],
                },
                new Switch
                {
                    Class = "settings-subfolders-switch",
                    Checked = store.IncludeSubfolders.Value,
                    OnCheckedChange = value => store.SetIncludeSubfolders(value),
                },
            ],
        };

        int currentMp = store.PreviewMaxMegapixels.Value;
        var capValues = new List<int> { 0, 4, 8, 12, 16, 24 };
        if (currentMp > 0 && !capValues.Contains(currentMp)) capValues.Add(currentMp);
        capValues.Sort();
        var capOptions = new List<SegmentedOption>();
        foreach (int mp in capValues)
        {
            capOptions.Add(new SegmentedOption(
                mp.ToString(CultureInfo.InvariantCulture),
                mp == 0 ? "自动" : $"{mp} MP",
                null!,
                true));
        }
        var previewCard = new Card
        {
            Class = "browse-setting-card browse-preview-card",
            Children =
            [
                new Div
                {
                    Class = "browse-preview-head",
                    Children =
                    [
                        new Div
                        {
                            Class = "browse-setting-icon",
                            Children = [new Icon(ArcIcons.Image) { Size = "18px" }],
                        },
                        new Div
                        {
                            Class = "browse-setting-main",
                            Children =
                            [
                                new Text("预览分辨率上限") { Class = "browse-setting-title" },
                                new Text($"首帧解码像素上限，自动为 {AppLimits.PreviewPixels / 1_000_000} MP") { Class = "browse-setting-desc" },
                            ],
                        },
                    ],
                },
                new SegmentedControl
                {
                    Class = "settings-preview-cap",
                    Options = capOptions,
                    Value = currentMp.ToString(CultureInfo.InvariantCulture),
                    OnValueChange = value =>
                    {
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int mp))
                            store.SetPreviewMaxMegapixels(mp);
                    },
                    Size = ControlSize.Small,
                },
            ],
        };
        return new Div
        {
            Class = "settings-section",
            Children = [subfoldersCard, previewCard],
        };
    }

    private Node BuildExternalAppsSection(AppStore store, IReadOnlyList<ExternalApp> apps)
    {
        if (apps.Count == 0)
        {
            return new Div
            {
                Class = "settings-section",
                Children =
                [
                    new EmptyState
                    {
                        Class = "settings-empty",
                        Icon = ArcIcons.ExternalLink,
                        Title = "还没有配置程序",
                        ActionLabel = "添加程序",
                        OnAction = () => OpenDialog(store, -1),
                    },
                ],
            };
        }

        var cards = new NodeList();
        for (int i = 0; i < apps.Count; i++)
        {
            var app = apps[i];
            int index = i;
            var appMain = new Div
            {
                Class = "app-main",
                Children =
                [
                    new Text(app.Name) { Class = "app-name" },
                    new Text(app.ExecutablePath) { Class = "app-path" },
                ],
            };
            if (!string.IsNullOrWhiteSpace(app.Arguments))
            {
                appMain.Children.Add(new Div
                {
                    Class = "arg-chip",
                    Children =
                    [
                        new Text("参数：") { Class = "arg-chip-label" },
                        new Text(app.Arguments) { Class = "arg-chip-value" },
                    ],
                });
            }
            var cardChildren = new NodeList
            {
                new Div
                {
                    Class = "app-icon" + (index % 2 == 1 ? " alt" : ""),
                    Children = [new Icon(ArcIcons.ExternalLink) { Size = "18px" }],
                },
                appMain,
            };
            cardChildren.Add(new Div
            {
                Class = "app-actions",
                Children =
                [
                    new ArcButton
                    {
                        Variant = ButtonVariant.Ghost,
                        Size = ControlSize.Small,
                        Class = "settings-icon-btn settings-edit-app",
                        OnClick = _ => OpenDialog(store, index),
                        Children = [new Icon(ArcIcons.Pencil) { Size = "16px" }],
                    },
                    new ArcButton
                    {
                        Variant = ButtonVariant.Ghost,
                        Size = ControlSize.Small,
                        Class = "settings-icon-btn settings-delete-app",
                        OnClick = _ => store.RemoveExternalApp(index),
                        Children = [new Icon(ArcIcons.Trash2) { Size = "16px" }],
                    },
                ],
            });
            cards.Add(new Card { Class = "app-card", Children = cardChildren });
        }
        return new Div
        {
            Class = "settings-section",
            Children = [new Div { Class = "apps-list", Children = cards }],
        };
    }

    private Node BuildDialog(AppStore store, IReadOnlyList<ExternalApp> apps)
    {
        int editIndex = _editIndex.Value;
        bool editing = editIndex >= 0 && editIndex < apps.Count;
        var save = new ActionButton
        {
            Label = "保存",
            Variant = ButtonVariant.Primary,
            Size = ControlSize.Small,
            Class = "settings-action-save-app",
            OnAction = () =>
            {
                bool ok = editing
                    ? store.UpdateExternalApp(editIndex, _name.Value, _path.Value, _args.Value)
                    : store.AddExternalApp(_name.Value, _path.Value, _args.Value);
                if (!ok) return;
                _dialogOpen.Value = false;
                _editIndex.Value = -1;
            },
        };
        var cancel = new ArcButton
        {
            Variant = ButtonVariant.Ghost,
            Size = ControlSize.Small,
            Class = "settings-dialog-cancel",
            OnClick = _ =>
            {
                _dialogOpen.Value = false;
                _editIndex.Value = -1;
            },
            Children = [new Text("取消")],
        };
        var dialog = new Card
        {
            Class = "settings-dialog",
            Children =
            [
                new Div
                {
                    Class = "settings-dialog-head",
                    Children =
                    [
                        new Div { Class = "settings-dialog-icon", Children = [new Icon(ArcIcons.ExternalLink) { Size = "18px" }] },
                        new Text(editing ? "编辑外部程序" : "添加外部程序") { Class = "settings-dialog-title" },
                    ],
                },
                new Div
                {
                    Class = "settings-dialog-body",
                    Children =
                    [
                        new Field
                        {
                            Label = "名称",
                            Children = [InputField(_name, "名称", "settings-name-input")],
                        },
                        new Field
                        {
                            Label = "程序路径",
                            Children =
                            [
                                new Div
                                {
                                    Class = "settings-path-row",
                                    Children =
                                    [
                                        InputField(_path, "程序路径", "settings-path-input"),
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
                            Label = "启动参数",
                            Description = "使用 {file} 表示图片路径",
                            Children = [InputField(_args, "可选，例如 --new-window {file}", "settings-args-input")],
                        },
                    ],
                },
                new Div
                {
                    Class = "settings-dialog-foot",
                    Children = [cancel, save],
                },
            ],
        };
        return new Div
        {
            Class = "settings-dialog-scrim",
            Children = [dialog],
        };
    }

    private static ActionButton SettingsAction(string label, SvgDocument icon, ButtonVariant variant, Action action, string extraClass) => new()
    {
        Label = label,
        Icon = icon,
        Variant = variant,
        Size = ControlSize.Small,
        Class = extraClass,
        OnAction = action,
    };

    private static Node InputField(State<string> state, string placeholder, string extraClass) => new ArcInput
    {
        Class = extraClass,
        Value = state.Value,
        Placeholder = placeholder,
        Variant = FieldVariant.Outline,
        Size = ControlSize.Medium,
        OnInput = e => state.Value = e.Value,
    };

    private void OpenDialog(AppStore store, int index)
    {
        if (index >= 0 && index < store.ExternalApps.Peek().Count)
        {
            var app = store.ExternalApps.Peek()[index];
            _editIndex.Value = index;
            _name.Value = app.Name;
            _path.Value = app.ExecutablePath;
            _args.Value = app.Arguments;
        }
        else
        {
            _editIndex.Value = -1;
            _name.Value = "";
            _path.Value = "";
            _args.Value = "";
        }
        _dialogOpen.Value = true;
    }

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
