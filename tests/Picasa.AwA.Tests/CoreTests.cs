using System;
using Picasa.AwA.Core;
using Xunit;

namespace Picasa.AwA.Tests;

public sealed class CoreTests
{
    [Fact]
    public void Fit_contains_image_and_never_upscales_past_100_percent()
    {
        Assert.Equal(0.5, ViewportMath.FitScale(800, 600, 1600, 1200, 1.0), 6);
        // 2x DPI: 100% means one image pixel per physical pixel, so a small image is shown at half logical size.
        Assert.Equal(0.5, ViewportMath.FitScale(800, 600, 320, 240, 2.0), 6);
        var t = ViewportMath.FitTransform(800, 600, 1600, 1200, 1.0);
        Assert.Equal(0.5, t.Scale, 6);
        Assert.Equal(0, t.Tx, 6);
        Assert.Equal(0, t.Ty, 6);
        var centered = ViewportMath.FitTransform(800, 600, 400, 200, 1.0);
        Assert.Equal(1.0, centered.Scale, 6);
        Assert.Equal(200, centered.Tx, 6);
        Assert.Equal(200, centered.Ty, 6);
    }

    [Fact]
    public void ZoomAt_keeps_point_under_cursor_fixed()
    {
        var vp = new ViewportTransform(0.5, 0, 0); // 1600x1200 image in 800x600 viewport at fit
        var next = ViewportMath.ZoomAt(vp, 200, 150, 2.0, 800, 600, 1600, 1200, 0.01, 32);
        Assert.Equal(1.0, next.Scale, 6);
        // Image point under cursor before and after must be identical.
        double imgX0 = (200 - vp.Tx) / vp.Scale, imgY0 = (150 - vp.Ty) / vp.Scale;
        double imgX1 = (200 - next.Tx) / next.Scale, imgY1 = (150 - next.Ty) / next.Scale;
        Assert.Equal(imgX0, imgX1, 6);
        Assert.Equal(imgY0, imgY1, 6);
        Assert.Equal(-200, next.Tx, 6);
        Assert.Equal(-150, next.Ty, 6);
    }

    [Fact]
    public void ZoomAt_clamps_scale_and_centers_when_image_fits()
    {
        var vp = ViewportMath.FitTransform(800, 600, 1600, 1200, 1);
        var zoomedOut = ViewportMath.ZoomAt(vp, 400, 300, 0.01, 800, 600, 1600, 1200, 0.25, 32);
        Assert.Equal(0.25, zoomedOut.Scale, 6);
        Assert.Equal(200, zoomedOut.Tx, 6);
        Assert.Equal(150, zoomedOut.Ty, 6);
        var zoomedIn = ViewportMath.ZoomAt(vp, 400, 300, 1000, 800, 600, 1600, 1200, 0.01, 32);
        Assert.Equal(32, zoomedIn.Scale, 6);
    }

    [Fact]
    public void Pan_clamps_to_image_bounds()
    {
        var vp = new ViewportTransform(1.0, -100, -50);
        var panned = ViewportMath.Pan(vp, 5000, 5000, 800, 600, 1600, 1200);
        Assert.Equal(0, panned.Tx, 6);
        Assert.Equal(0, panned.Ty, 6);
        var pannedBack = ViewportMath.Pan(vp, -5000, -5000, 800, 600, 1600, 1200);
        Assert.Equal(-800, pannedBack.Tx, 6);
        Assert.Equal(-600, pannedBack.Ty, 6);
    }

    [Fact]
    public void Wheel_factor_zooms_in_when_scrolling_up()
    {
        Assert.True(ViewportMath.WheelFactor(-100) > 1);
        Assert.True(ViewportMath.WheelFactor(100) < 1);
        Assert.Equal(1.0, ViewportMath.WheelFactor(0), 6);
        Assert.Equal(100.0, ViewportMath.ZoomPercent(0.5, 2.0), 6);
    }

    [Fact]
    public void Format_catalog_knows_expected_extensions()
    {
        foreach (var ext in new[] { "jpg", "png", "apng", "webp", "gif", "tif", "tiff", "bmp", "ico", "cur", "qoi", "pnm", "pfm", "jp2", "jb2", "heic", "avif" })
            Assert.True(FormatCatalog.IsKnownExtension(ext), ext);
        Assert.False(FormatCatalog.IsKnownExtension("txt"));
        Assert.Equal("jpeg", FormatCatalog.IdFromExtension(".JPG"));
        Assert.Equal("PNG / APNG", FormatCatalog.NameOf("png"));
    }

    [Fact]
    public void File_size_formatting_is_stable()
    {
        Assert.Equal("0 B", DisplayFormatting.FileSize(0));
        Assert.Equal("1.50 KB", DisplayFormatting.FileSize(1536));
        Assert.Equal("2.00 MB", DisplayFormatting.FileSize(2 * 1024 * 1024));
    }

    [Fact]
    public void Date_group_title_uses_chinese_weekday_without_culture_data()
    {
        string[] weekdays = ["星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六"];
        var day = new DateTime(DateTime.Today.Year, 1, 1);
        while (day == DateTime.Today || day == DateTime.Today.AddDays(-1)) day = day.AddDays(1);
        Assert.Equal($"{day.Month}月{day.Day}日 {weekdays[(int)day.DayOfWeek]}", DisplayFormatting.DateGroupTitle(day));
        int previousYear = DateTime.Today.Year - 1;
        Assert.Equal($"{previousYear}年1月7日", DisplayFormatting.DateGroupTitle(new DateTime(previousYear, 1, 7)));
        Assert.Equal("今天", DisplayFormatting.DateGroupTitle(DateTime.Today));
        Assert.Equal("昨天", DisplayFormatting.DateGroupTitle(DateTime.Today.AddDays(-1)));
        Assert.Equal("Today", DisplayFormatting.DateGroupTitle(DateTime.Today, "en"));
        Assert.Equal("Yesterday", DisplayFormatting.DateGroupTitle(DateTime.Today.AddDays(-1), "en"));
        int previous = DateTime.Today.Year - 1;
        Assert.Equal($"January 7, {previous}", DisplayFormatting.DateGroupTitle(new DateTime(previous, 1, 7), "en"));
        Assert.Equal("Size unknown", DisplayFormatting.FileSize(-1, "en"));
    }

    [Fact]
    public void Natural_file_name_comparer_sorts_numbers_numerically_and_case_insensitively()
    {
        string[] names = ["photo10.jpg", "photo2.jpg", "PHOTO3.jpg", "photo1.jpg", "photo02.jpg"];
        Array.Sort(names, NaturalFileNameComparer.Instance);
        Assert.Equal(["photo1.jpg", "photo02.jpg", "photo2.jpg", "PHOTO3.jpg", "photo10.jpg"], names);
        Assert.True(NaturalFileNameComparer.Instance.Compare("IMG_2.JPG", "img_10.jpg") < 0);
        Assert.Equal(0, NaturalFileNameComparer.Instance.Compare("IMG_1.JPG", "img_1.jpg"));
    }
}
