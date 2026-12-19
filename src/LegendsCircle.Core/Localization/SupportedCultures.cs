using System.Globalization;

namespace LegendsCircle.Core.Localization;

/// <summary>The site languages. English is the default; Hebrew is rendered right-to-left.</summary>
public static class SupportedCultures
{
    public const string English = "en";
    public const string Hebrew = "he";
    public const string Default = English;

    public static readonly IReadOnlyList<string> All = [English, Hebrew];

    public static bool IsSupported(string? culture) =>
        culture is not null && All.Contains(culture, StringComparer.OrdinalIgnoreCase);

    public static bool IsRightToLeft(CultureInfo culture) => culture.TextInfo.IsRightToLeft;

    /// <summary>Name of a language in that language, for the language switcher.</summary>
    public static string NativeName(string culture) => culture switch
    {
        Hebrew => "עברית",
        _ => "English",
    };
}
