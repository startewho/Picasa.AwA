using System;
using System.Globalization;
using System.IO;

namespace Picasa.AwA.Core;

public static class DisplayFormatting
{
    public static string FileSize(long bytes)
    {
        if (bytes < 0) return "大小未知";
        if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        double v = bytes;
        string[] units = ["KB", "MB", "GB", "TB"];
        int i = -1;
        do { v /= 1024.0; i++; } while (v >= 1024.0 && i < units.Length - 1);
        return v.ToString(v >= 100 ? "0" : v >= 10 ? "0.0" : "0.00", CultureInfo.InvariantCulture) + " " + units[i];
    }

    public static string DateGroupTitle(DateTime local)
    {
        var today = DateTime.Today;
        var date = local.Date;
        if (date == today) return "今天";
        if (date == today.AddDays(-1)) return "昨天";
        if (date.Year == today.Year) return date.ToString("M月d日 dddd", CultureInfo.GetCultureInfo("zh-CN"));
        return date.ToString("yyyy年M月d日", CultureInfo.GetCultureInfo("zh-CN"));
    }

    public static string DateTimeText(DateTime utc)
    {
        if (utc.Year < 1900) return "";
        return utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    public static string ZoomPercentText(double percent)
    {
        if (percent >= 100) return Math.Round(percent).ToString("0", CultureInfo.InvariantCulture) + "%";
        if (percent >= 10) return percent.ToString("0", CultureInfo.InvariantCulture) + "%";
        return percent.ToString("0.0", CultureInfo.InvariantCulture) + "%";
    }

    public static string FileNameOrPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        try { return Path.GetFileName(path); } catch { return path; }
    }
}
