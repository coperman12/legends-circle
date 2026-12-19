using LegendsCircle.Core.Localization;

namespace LegendsCircle.Data.Club;

internal static class ClubSql
{
    public const string PhotoColumns = """
        m.file AS PhotoFile, m.source_url AS PhotoSourceUrl, m.author AS PhotoAuthor,
        m.license AS PhotoLicense, m.license_url AS PhotoLicenseUrl
        """;

    /// <summary>The column suffix of a language. One of two constants, so it is safe inside SQL text.</summary>
    public static string Suffix(string culture) => culture == SupportedCultures.Hebrew ? "he" : "en";
}
