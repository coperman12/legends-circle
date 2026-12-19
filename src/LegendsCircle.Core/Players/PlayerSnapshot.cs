namespace LegendsCircle.Core.Players;

/// <summary>
/// The players directory as a file (data/players.json): written by the importer, committed, and loaded into
/// MySQL on startup. The site therefore never depends on Wikidata being available.
/// </summary>
public sealed record PlayerSnapshot(
    IReadOnlyDictionary<string, LocalizedName> Countries,
    IReadOnlyDictionary<string, TeamEntry> Teams,
    IReadOnlyDictionary<string, LocalizedName> Awards,
    IReadOnlyList<PlayerEntry> Players);

public sealed record LocalizedName(string En, string He);

public sealed record TeamEntry(string En, string He, bool National);

public sealed record PlayerEntry(
    string WikidataId,
    string Slug,
    string NameEn,
    string NameHe,
    string Position,
    string Country,
    DateOnly Born,
    DateOnly? Died,
    string ArticleEn,
    string? ArticleHe,
    PhotoEntry? Photo,
    IReadOnlyList<CareerEntry> Career,
    IReadOnlyList<AwardEntry> Awards);

public sealed record PhotoEntry(string File, string SourceUrl, string Author, string License, string? LicenseUrl);

public sealed record CareerEntry(string Team, int? From, int? To);

public sealed record AwardEntry(string Award, int Year);
