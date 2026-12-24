using System;
using System.Collections.Generic;
using System.Globalization;
using AwA.Arc;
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
            sections.Add(new Text(phase == DocumentPhase.Loading ? "正在读取图片信息…" : "暂无图片信息") { Class = "info-empty" });
        }
        else
        {
            var badgeRow = new Div { Class = "info-badge-row" };
            badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Secondary, Children = [header.FormatName] });
            if (header.IsHdr) badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Accent, Children = ["HDR"] });
            if (header.HasAlpha) badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Default, Children = ["Alpha"] });
            if (header.FrameCount > 1) badgeRow.Children.Add(new Badge { Variant = BadgeVariant.Default, Children = [$"{header.FrameCount} 帧"] });
            sections.Add(badgeRow);

            if (item is not null)
            {
                var file = Section("文件",
                    Row("文件名", item.Name),
                    Row("位置", item.Location),
                    Row("大小", item.SizeBytes > 0 ? DisplayFormatting.FileSize(item.SizeBytes) + $"（{item.SizeBytes.ToString("N0", CultureInfo.InvariantCulture)} 字节）" : "未知"),
                    Row("修改时间", DisplayFormatting.DateTimeText(item.ModifiedUtc)));
                sections.Add(file);
            }

            var imageRows = new List<Node?>
            {
                Row("尺寸", $"{header.Width} × {header.Height} 像素"),
                Row("位深 / 通道", $"{header.BitDepth}-bit · {header.SampleFormat} · {header.Channels} 通道"),
                Row("透明", header.HasAlpha ? "是" : "否"),
            };
            if (header.Orientation != 1) imageRows.Add(Row("方向", $"EXIF 方向 {header.Orientation}（已校正）"));
            if (header.DpiX is { } dx) imageRows.Add(Row("分辨率", $"{dx.ToString("0.#", CultureInfo.InvariantCulture)} DPI" + (header.DpiY is { } dy && Math.Abs(dy - dx) > 0.1 ? $" × {dy.ToString("0.#", CultureInfo.InvariantCulture)}" : "")));
            imageRows.Add(header.FrameKind switch
            {
                FrameKind.Animation => Row("帧", $"动画 · {header.FrameCount} 帧" + (header.LoopCount is { } loop ? (loop == 0 ? " · 循环" : $" · {loop} 次") : "")),
                FrameKind.Pages => Row("页数", $"{header.FrameCount} 页"),
                FrameKind.IconSizes => Row("尺寸数", $"{header.FrameCount} 个尺寸"),
                _ => Row("帧", "单张静态图"),
            });
            sections.Add(Section("图像", imageRows.ToArray()));

            var colorRows = new List<Node?>
            {
                Row("色彩原色", header.ColorPrimaries),
                Row("传递函数", header.TransferFunction),
                Row("HDR", header.IsHdr ? "是（当前显示为 SDR 色调映射）" : "否"),
                Row("ICC 配置", header.IccDescription ?? (header.HasIccProfile ? "已嵌入（无法读取名称）" : "未嵌入")),
            };
            var color = Section("色彩", colorRows.ToArray());
            if (header.HasIccProfile || !header.ColorPrimaries.StartsWith("sRGB", StringComparison.Ordinal))
            {
                color.Children.Add(new Text("当前版本按解码后的 RGB 数值显示，尚未执行完整 ICC 色彩管理。") { Class = "info-hint" });
            }
            sections.Add(color);

            if (!exif.IsEmpty)
            {
                var exifNodes = new List<Node?>();
                if (exif.CameraSummary.Length > 0) exifNodes.Add(Row("相机", exif.CameraSummary));
                if (exif.Lens is not null) exifNodes.Add(Row("镜头", exif.Lens));
                if (exif.CapturedAt is not null) exifNodes.Add(Row("拍摄时间", exif.CapturedAt));
                if (exif.ExposureTime is not null || exif.FNumber is not null)
                {
                    var parts = new List<string>();
                    if (!string.IsNullOrEmpty(exif.ExposureTime)) parts.Add(exif.ExposureTime);
                    if (!string.IsNullOrEmpty(exif.FNumber)) parts.Add(exif.FNumber);
                    exifNodes.Add(Row("曝光", string.Join("  ", parts)));
                }
                if (exif.Iso is { } iso) exifNodes.Add(Row("ISO", iso.ToString(CultureInfo.InvariantCulture)));
                if (exif.FocalLength is not null || exif.FocalLength35 is not null)
                {
                    string focal = exif.FocalLength ?? "";
                    if (exif.FocalLength35 is { } f35) focal += (focal.Length > 0 ? "  " : "") + $"（等效 {f35} mm）";
                    exifNodes.Add(Row("焦距", focal.Trim()));
                }
                if (exif.HasGps) exifNodes.Add(Row("位置信息", exif.GpsText ?? "含 GPS 信息"));
                if (exif.Software is not null) exifNodes.Add(Row("软件", exif.Software));
                if (exif.Artist is not null) exifNodes.Add(Row("作者", exif.Artist));
                if (exif.Copyright is not null) exifNodes.Add(Row("版权", exif.Copyright));
                sections.Add(Section("拍摄信息（EXIF）", exifNodes.ToArray()));
            }
            else if (phase == DocumentPhase.Ready)
            {
                sections.Add(Section("拍摄信息（EXIF）", new Text("未发现 EXIF 拍摄信息。") { Class = "info-empty" }));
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
                        new Text("图片信息") { Class = "info-title" },
                        Ui.IconButton(ArcIcons.X, "关闭信息面板", _ => store.InfoOpen.Value = false, size: "17px", extraClass: "small"),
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
