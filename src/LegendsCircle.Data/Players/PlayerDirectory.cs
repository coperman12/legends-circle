using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Players;

namespace LegendsCircle.Data.Players;

public sealed class PlayerDirectory(IDbConnectionFactory connections) : IPlayerDirectory
{
    internal const string CardColumns = """
        p.id AS Id, p.slug AS Slug, p.name_en AS NameEn, p.name_he AS NameHe, p.position AS Position,
        c.name_en AS CountryEn, c.name_he AS CountryHe, p.born AS Born, p.died AS Died,
        p.photo_file AS PhotoFile, p.photo_source_url AS PhotoSourceUrl, p.photo_author AS PhotoAuthor,
        p.photo_license AS PhotoLicense, p.photo_license_url AS PhotoLicenseUrl
        """;

    internal const string Source = "FROM players p JOIN countries c ON c.code = p.country_code";

    // Every value is a parameter; a missing filter is NULL. A spell without an end year counts as
    // still running only when it is recent, otherwise the end is simply unknown.
    private const string Where = """
        WHERE (@Text IS NULL OR p.name_en LIKE @Text OR p.name_he LIKE @Text)
          AND (@Position IS NULL OR p.position = @Position)
          AND (@Country IS NULL OR p.country_code = @Country)
          AND (@Decade IS NULL OR EXISTS (
                SELECT 1 FROM player_teams pt
                WHERE pt.player_id = p.id AND pt.from_year <= @Decade + 9
                  AND COALESCE(pt.to_year, IF(pt.from_year >= 2018, 9999, pt.from_year)) >= @Decade))
        """;

    public async Task<(IReadOnlyList<PlayerCard> Players, int Total)> SearchAsync(
        PlayerFilter filter, CancellationToken cancellationToken = default)
    {
        var parameters = new
        {
            Text = string.IsNullOrWhiteSpace(filter.Text) ? null : $"%{EscapeLike(filter.Text.Trim())}%",
            filter.Position,
            filter.Country,
            filter.Decade,
            Take = PlayerFilter.PageSize,
            Skip = (Math.Max(filter.Page, 1) - 1) * PlayerFilter.PageSize,
        };
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var results = await db.QueryMultipleAsync(new CommandDefinition($"""
            SELECT COUNT(*) FROM players p {Where};
            SELECT {CardColumns} {Source} {Where} ORDER BY p.born, p.id LIMIT @Take OFFSET @Skip;
            """, parameters, cancellationToken: cancellationToken));
        var total = await results.ReadSingleAsync<int>();
        return ((await results.ReadAsync<PlayerCard>()).AsList(), total);
    }

    public async Task<PlayerProfile?> FindAsync(string slug, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var results = await db.QueryMultipleAsync(new CommandDefinition($"""
            SELECT {CardColumns}, p.wikidata_id AS WikidataId, p.article_en AS ArticleEn, p.article_he AS ArticleHe
            {Source} WHERE p.slug = @slug;

            SELECT t.name_en AS NameEn, t.name_he AS NameHe, t.is_national AS IsNational, pt.from_year AS FromYear, pt.to_year AS ToYear
            FROM player_teams pt JOIN teams t ON t.id = pt.team_id JOIN players p ON p.id = pt.player_id
            WHERE p.slug = @slug ORDER BY pt.sort_order;

            SELECT a.name_en AS NameEn, a.name_he AS NameHe, pa.year AS Year
            FROM player_awards pa JOIN awards a ON a.id = pa.award_id JOIN players p ON p.id = pa.player_id
            WHERE p.slug = @slug ORDER BY a.name_en, pa.year;
            """, new { slug }, cancellationToken: cancellationToken));
        var player = await results.ReadSingleOrDefaultAsync<PlayerProfile>();
        if (player is not null)
        {
            player.Career = (await results.ReadAsync<CareerRow>()).AsList();
            player.Awards = (await results.ReadAsync<AwardRow>()).AsList();
        }

        return player;
    }

    public async Task<IReadOnlyList<CountryOption>> CountriesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<CountryOption>(new CommandDefinition("""
            SELECT c.code AS Code, c.name_en AS NameEn, c.name_he AS NameHe FROM countries c
            WHERE EXISTS (SELECT 1 FROM players p WHERE p.country_code = c.code)
            """, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<PlayerCard>> PhotosAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<PlayerCard>(new CommandDefinition(
            $"SELECT {CardColumns} {Source} WHERE p.photo_file IS NOT NULL ORDER BY p.name_en",
            cancellationToken: cancellationToken))).AsList();
    }

    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
