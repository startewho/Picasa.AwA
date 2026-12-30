using System;
using System.Globalization;
using System.IO;

namespace Picasa.AwA.Core;

public static class DisplayFormatting
{
    public static string FileSize(long bytes, string? language = null)
    {
        bool english = IsEnglish(language);
        if (bytes < 0) return english ? "Size unknown" : "大小未知";
        if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        double v = bytes;
        string[] units = ["KB", "MB", "GB", "TB"];
        int i = -1;
        do { v /= 1024.0; i++; } while (v >= 1024.0 && i < units.Length - 1);
        return v.ToString(v >= 100 ? "0" : v >= 10 ? "0.0" : "0.00", CultureInfo.InvariantCulture) + " " + units[i];
    }

    private static readonly string[] ChineseWeekdays = ["星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六"];
    private static readonly string[] EnglishWeekdays = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
    private static readonly string[] EnglishMonths = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    public static string DateGroupTitle(DateTime local, string? language = null)
    {
        bool english = IsEnglish(language);
        var today = DateTime.Today;
        var date = local.Date;
        if (date == today) return english ? "Today" : "今天";
        if (date == today.AddDays(-1)) return english ? "Yesterday" : "昨天";
        if (english)
        {
            string weekday = EnglishWeekdays[(int)date.DayOfWeek];
            string month = EnglishMonths[date.Month - 1];
            return date.Year == today.Year
                ? $"{weekday}, {month} {date.Day}"
                : $"{month} {date.Day}, {date.Year}";
        }
        if (date.Year == today.Year)
            return $"{date.Month}月{date.Day}日 {ChineseWeekdays[(int)date.DayOfWeek]}";
        return $"{date.Year}年{date.Month}月{date.Day}日";
    }

    private static bool IsEnglish(string? language) =>
        language is not null && language.StartsWith("en", StringComparison.OrdinalIgnoreCase);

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
