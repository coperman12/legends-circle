using LegendsCircle.Core.Localization;

namespace LegendsCircle.Core.Players;

public static class Positions
{
    public static readonly IReadOnlyList<string> All = ["GK", "DF", "MF", "FW"];
}

public sealed record PlayerFilter(string? Text = null, string? Position = null, string? Country = null, int? Decade = null, int Page = 1)
{
    public const int PageSize = 24;

    /// <summary>First decade on offer: Pelé's debut.</summary>
    public const int FirstDecade = 1950;
}

public class PlayerCard
{
    public int Id { get; init; }
    public string Slug { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string NameHe { get; init; } = "";
    public string Position { get; init; } = "";
    public string CountryEn { get; init; } = "";
    public string CountryHe { get; init; } = "";
    public DateTime Born { get; init; }
    public DateTime? Died { get; init; }
    public string? PhotoFile { get; init; }
    public string? PhotoSourceUrl { get; init; }
    public string? PhotoAuthor { get; init; }
    public string? PhotoLicense { get; init; }
    public string? PhotoLicenseUrl { get; init; }

    public string Name(string culture) => culture == SupportedCultures.Hebrew ? NameHe : NameEn;
    public string Country(string culture) => culture == SupportedCultures.Hebrew ? CountryHe : CountryEn;
}

public sealed class PlayerProfile : PlayerCard
{
    public string WikidataId { get; init; } = "";
    public string ArticleEn { get; init; } = "";
    public string? ArticleHe { get; init; }
    public IReadOnlyList<CareerRow> Career { get; set; } = [];
    public IReadOnlyList<AwardRow> Awards { get; set; } = [];
}

public sealed class CareerRow
{
    public string NameEn { get; init; } = "";
    public string NameHe { get; init; } = "";
    public bool IsNational { get; init; }
    public int? FromYear { get; init; }
    public int? ToYear { get; init; }

    public string Name(string culture) => culture == SupportedCultures.Hebrew ? NameHe : NameEn;
}

public sealed class AwardRow
{
    public string NameEn { get; init; } = "";
    public string NameHe { get; init; } = "";
    public int Year { get; init; }

    public string Name(string culture) => culture == SupportedCultures.Hebrew ? NameHe : NameEn;
}

public sealed record CountryOption(string Code, string NameEn, string NameHe)
{
    public string Name(string culture) => culture == SupportedCultures.Hebrew ? NameHe : NameEn;
}

public interface IPlayerDirectory
{
    Task<(IReadOnlyList<PlayerCard> Players, int Total)> SearchAsync(PlayerFilter filter, CancellationToken cancellationToken = default);

    Task<PlayerProfile?> FindAsync(string slug, CancellationToken cancellationToken = default);

    /// <summary>Countries that have at least one player.</summary>
    Task<IReadOnlyList<CountryOption>> CountriesAsync(CancellationToken cancellationToken = default);

    /// <summary>Every player with a photo, for the credits page.</summary>
    Task<IReadOnlyList<PlayerCard>> PhotosAsync(CancellationToken cancellationToken = default);
}
