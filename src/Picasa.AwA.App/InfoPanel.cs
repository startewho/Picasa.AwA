using System;
using System.Collections.Generic;
using System.Globalization;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class InfoPanel : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (!store.InfoOpen.Value || store.IsSlideshowActive.Value) return new Fragment();
        var entries = store.Entries.Value;
        int index = store.ActiveIndex.Value;
        var item = index >= 0 && index < entries.Count ? entries[index].Item : null;
        var header = store.ActiveHeader.Value;
        var exif = store.ActiveExif.Value;
        var phase = store.Phase.Value;

        var sections = new NodeList();
        if (header is null)
        {
            sections.Add(new Text(phase == DocumentPhase.Loading ? this.T("info.loading") : this.T("info.empty")) { Class = "info-empty" });
        }
        else
        {
            var badgeRow = new Div { Class = "info-badge-row" };
            badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Secondary, Children = [header.FormatId == "unknown" ? this.T("format.unknown") : header.FormatName] });
            if (header.IsHdr) badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Accent, Children = ["HDR"] });
            if (header.HasAlpha) badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Default, Children = ["Alpha"] });
            if (header.FrameCount > 1) badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Default, Children = [this.Plural("info.frameBadge", header.FrameCount)] });
            sections.Add(badgeRow);

            if (item is not null)
            {
                var file = Section(this.T("info.section.file"),
                    Row(this.T("info.file.name"), item.Name),
                    Row(this.T("info.file.location"), item.Location),
                    Row(this.T("info.file.size"), item.SizeBytes > 0
                        ? this.T("info.file.sizeValue", ("0", DisplayFormatting.FileSize(item.SizeBytes, store.Language.Value)), ("1", item.SizeBytes.ToString("N0", CultureInfo.InvariantCulture)))
                        : this.T("common.unknown")),
                    Row(this.T("info.file.modified"), DisplayFormatting.DateTimeText(item.ModifiedUtc)));
                sections.Add(file);
            }

            var imageRows = new List<Node?>
            {
                Row(this.T("info.image.size"), this.T("info.image.sizeValue", ("0", header.Width), ("1", header.Height))),
                Row(this.T("info.image.format"), this.T("info.image.formatValue", ("0", header.BitDepth), ("1", header.SampleFormat), ("2", header.Channels))),
                Row(this.T("info.image.alpha"), header.HasAlpha ? this.T("common.yes") : this.T("common.no")),
            };
            if (header.Orientation != 1) imageRows.Add(Row(this.T("info.image.orientation"), this.T("info.image.orientationValue", header.Orientation)));
            if (header.DpiX is { } dx)
                imageRows.Add(Row(this.T("info.image.dpi"),
                    header.DpiY is { } dy && Math.Abs(dy - dx) > 0.1
                        ? this.T("info.image.dpiBoth", ("0", dx.ToString("0.#", CultureInfo.InvariantCulture)), ("1", dy.ToString("0.#", CultureInfo.InvariantCulture)))
                        : this.T("info.image.dpiSingle", ("0", dx.ToString("0.#", CultureInfo.InvariantCulture)))));
            imageRows.Add(header.FrameKind switch
            {
                FrameKind.Animation => Row(this.T("info.image.frames"), this.T("info.image.animationFrames", header.FrameCount) + (header.LoopCount is { } loop ? (loop == 0 ? this.T("info.image.loopForever") : this.T("info.image.loopCount", loop)) : "")),
                FrameKind.Pages => Row(this.T("info.image.pages"), this.Plural("info.image.pagesValue", header.FrameCount)),
                FrameKind.IconSizes => Row(this.T("info.image.iconSizes"), this.Plural("info.image.iconSizesValue", header.FrameCount)),
                _ => Row(this.T("info.image.frames"), this.T("info.image.still")),
            });
            sections.Add(Section(this.T("info.section.image"), imageRows.ToArray()));

            var colorRows = new List<Node?>
            {
                Row(this.T("info.color.primaries"), header.ColorPrimaries),
                Row(this.T("info.color.transfer"), header.TransferFunction),
                Row("HDR", header.IsHdr ? this.T("info.color.hdrYes") : this.T("common.no")),
                Row(this.T("info.color.icc"), header.IccDescription ?? (header.HasIccProfile ? this.T("info.color.iccEmbeddedUnreadable") : this.T("info.color.iccNotEmbedded"))),
            };
            var color = Section(this.T("info.section.color"), colorRows.ToArray());
            if (header.HasIccProfile || !header.ColorPrimaries.StartsWith("sRGB", StringComparison.Ordinal))
            {
                color.Children.Add(new Text(this.T("info.color.iccHint")) { Class = "info-hint" });
            }
            sections.Add(color);

            if (!exif.IsEmpty)
            {
                var exifNodes = new List<Node?>();
                if (exif.CameraSummary.Length > 0) exifNodes.Add(Row(this.T("info.exif.camera"), exif.CameraSummary));
                if (exif.Lens is not null) exifNodes.Add(Row(this.T("info.exif.lens"), exif.Lens));
                if (exif.CapturedAt is not null) exifNodes.Add(Row(this.T("info.exif.captured"), exif.CapturedAt));
                if (exif.ExposureTime is not null || exif.FNumber is not null)
                {
                    var parts = new List<string>();
                    if (!string.IsNullOrEmpty(exif.ExposureTime)) parts.Add(exif.ExposureTime);
                    if (!string.IsNullOrEmpty(exif.FNumber)) parts.Add(exif.FNumber);
                    exifNodes.Add(Row(this.T("info.exif.exposure"), string.Join("  ", parts)));
                }
                if (exif.Iso is { } iso) exifNodes.Add(Row("ISO", iso.ToString(CultureInfo.InvariantCulture)));
                if (exif.FocalLength is not null || exif.FocalLength35 is not null)
                {
                    string focal = exif.FocalLength ?? "";
                    if (exif.FocalLength35 is { } f35) focal += (focal.Length > 0 ? "  " : "") + this.T("info.exif.focal35", f35);
                    exifNodes.Add(Row(this.T("info.exif.focal"), focal.Trim()));
                }
                if (exif.HasGps) exifNodes.Add(Row(this.T("info.exif.gps"), exif.GpsText ?? this.T("info.exif.gpsPresent")));
                if (exif.Software is not null) exifNodes.Add(Row(this.T("info.exif.software"), exif.Software));
                if (exif.Artist is not null) exifNodes.Add(Row(this.T("info.exif.artist"), exif.Artist));
                if (exif.Copyright is not null) exifNodes.Add(Row(this.T("info.exif.copyright"), exif.Copyright));
                sections.Add(Section(this.T("info.section.exif"), exifNodes.ToArray()));
            }
            else if (phase == DocumentPhase.Ready)
            {
                sections.Add(Section(this.T("info.section.exif"), new Text(this.T("info.exif.none")) { Class = "info-empty" }));
            }
        }

        return new Div
        {
            Class = "info-panel",
            Children =
            [
                new Div
                {
                    Class = "info-header",
                    Children =
                    [
                        new Text(this.T("info.title")) { Class = "info-title" },
                        Ui.IconButton(ArcIcons.X, this.T("info.close"), _ => store.SetInfoOpen(false), size: "17px", extraClass: "small"),
                    ],
                },
                new Div { Class = "info-scroll", Children = sections },
            ],
        };
    }

    private static Div Section(string title, params Node?[] rows)
    {
        var children = new NodeList { new Text(title) { Class = "info-section-title" } };
        foreach (var row in rows) children.Add(row);
        return new Div { Class = "info-section", Children = children };
    }

    private static Node Row(string label, string? value)
    {
        if (string.IsNullOrEmpty(value)) return new Fragment();
        return new Div
        {
            Class = "info-row",
            Children =
            [
                new Text(label) { Class = "info-label" },
                new Text(value) { Class = "info-value" },
            ],
        };
    }
}
