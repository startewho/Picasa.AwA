using System;
using System.Collections.Generic;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.UI;
using ArcButton = AwA.Arc.Button;

namespace Picasa.AwA.App;

/// <summary>Modal surface showing extracted QR code payloads for an image.</summary>
internal sealed class QrOverlay : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var state = store.QrExtraction.Value;
        if (state is null) return new Fragment();

        var body = new NodeList();
        switch (state.Phase)
        {
            case QrExtractionPhase.Scanning:
                body.Add(StatusBlock(
                    "qr-scanning",
                    ArcIcons.LoaderCircle,
                    this.T("qr.scanning"),
                    "",
                    loading: true));
                break;
            case QrExtractionPhase.NotFound:
                body.Add(StatusBlock(
                    "qr-empty",
                    ArcIcons.ScanText,
                    this.T("qr.emptyTitle"),
                    this.T("qr.emptyHint")));
                break;
            case QrExtractionPhase.Error:
                body.Add(StatusBlock(
                    "qr-error",
                    ArcIcons.CircleAlert,
                    this.T("qr.errorTitle"),
                    string.IsNullOrWhiteSpace(state.Error) ? this.T("qr.errorHint") : state.Error,
                    error: true));
                break;
            default:
                body.Add(BuildResults(store, state.Values));
                break;
        }

        var footer = new NodeList();
        if (state.Phase == QrExtractionPhase.Found)
            footer.Add(new Text(this.Plural("qr.count", state.Values.Count)) { Class = "qr-count" });
        footer.Add(new Div { Class = "qr-foot-spacer" });
        footer.Add(new ArcButton
        {
            Variant = ButtonVariant.Secondary,
            Size = ControlSize.Small,
            Class = "qr-close-btn",
            OnClick = _ => store.CloseQrExtraction(),
            Children = [new Text(this.T("qr.close"))],
        });

        return new Div
        {
            Class = "qr-overlay",
            Children =
            [
                new Card
                {
                    Class = "qr-dialog",
                    Children =
                    [
                        new Div
                        {
                            Class = "qr-dialog-head",
                            Children =
                            [
                                new Div { Class = "qr-dialog-icon", Children = [new Icon(ArcIcons.ScanText) { Size = "18px" }] },
                                new Div
                                {
                                    Class = "qr-dialog-titles",
                                    Children =
                                    [
                                        new Text(this.T("qr.title")) { Class = "qr-dialog-title" },
                                        new Text(state.FileName) { Class = "qr-dialog-sub" },
                                    ],
                                },
                                Ui.IconButton(ArcIcons.X, this.T("qr.close"), _ => store.CloseQrExtraction(), size: "17px", extraClass: "small"),
                            ],
                        },
                        new Div { Class = "qr-dialog-body", Children = body },
                        new Div { Class = "qr-dialog-foot", Children = footer },
                    ],
                },
            ],
        };
    }

    private Node StatusBlock(string extraClass, AwAUI.Svg.SvgDocument icon, string title, string text, bool loading = false, bool error = false)
    {
        var children = new NodeList
        {
            new Div
            {
                Class = ClassValue.Cx("qr-status-icon", ("loading", loading), ("error", error)),
                Children = [new Icon(icon) { Size = "24px" }],
            },
            new Text(title) { Class = "qr-status-title" },
        };
        if (!string.IsNullOrWhiteSpace(text))
            children.Add(new Text(text) { Class = "qr-status-text" });
        return new Div
        {
            Class = ClassValue.Cx("qr-status", (extraClass, extraClass.Length > 0)),
            Children = children,
        };
    }

    private Node BuildResults(AppStore store, IReadOnlyList<string> values)
    {
        var list = new NodeList();
        for (int i = 0; i < values.Count; i++)
        {
            string value = values[i];
            var actions = new Div { Class = "qr-result-actions" };
            if (AppStore.TryGetQrLink(value, out _))
            {
                actions.Children.Add(new ArcButton
                {
                    Variant = ButtonVariant.Secondary,
                    Size = ControlSize.Small,
                    Class = "qr-open-btn",
                    OnClick = _ => store.OpenQrLink(Platform, value),
                    Children =
                    [
                        new Icon(ArcIcons.ExternalLink) { Size = "14px" },
                        new Text(this.T("qr.openLink")),
                    ],
                });
            }
            actions.Children.Add(new ArcButton
            {
                Variant = ButtonVariant.Secondary,
                Size = ControlSize.Small,
                Class = "qr-copy-btn",
                OnClick = _ => store.CopyQrText(Platform, value),
                Children =
                [
                    new Icon(ArcIcons.Copy) { Size = "14px" },
                    new Text(this.T("qr.copy")),
                ],
            });

            list.Add(new Div
            {
                Class = "qr-result",
                Children =
                [
                    new Div
                    {
                        Class = "qr-result-head",
                        Children =
                        [
                            new Text(this.T("qr.item", i + 1)) { Class = "qr-result-index" },
                            actions,
                        ],
                    },
                    new Text(string.IsNullOrEmpty(value) ? this.T("qr.emptyValue") : value) { Class = "qr-result-text" },
                ],
            });
        }
        return new Div { Class = "qr-results", Children = list };
    }
}
