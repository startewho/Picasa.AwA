using System;
using System.Globalization;
using AwAUI.Localization;
using AwAUI.Localization.Json;

namespace Picasa.AwA.App;

/// <summary>Language catalog setup backed by the official AwAUI localization pipeline (JSON embedded resources).</summary>
public static class AppLocalization
{
    public const string Chinese = "zh-CN";
    public const string English = "en";
    public const string DefaultLanguage = Chinese;

    public static string NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return DefaultLanguage;
        string value = language.Trim().Replace('_', '-');
        return value.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? English : Chinese;
    }

    public static bool IsEnglish(string? language) =>
        string.Equals(NormalizeLanguage(language), English, StringComparison.Ordinal);

    public static bool IsEnglish(CultureInfo? culture) =>
        culture is not null && culture.Name.StartsWith("en", StringComparison.OrdinalIgnoreCase);

    public static LocalizationManager CreateManager(string? language = null)
    {
        string normalized = NormalizeLanguage(language);
        var culture = CultureInfo.GetCultureInfo(normalized);
        var fallback = CultureInfo.GetCultureInfo(English);
        var manager = new LocalizationManager(culture, fallback)
        {
            MissingKeyBehavior = MissingKeyBehavior.ReturnKey,
        };
        manager.AddSource(JsonLocalizationSource.FromEmbeddedResources(
            typeof(AppLocalization).Assembly,
            "Picasa.AwA.App.Locales.{culture}.json"));
        return manager;
    }
}
