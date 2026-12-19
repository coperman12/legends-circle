using Dapper;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Data;

namespace LegendsCircle.Data.Club;

public sealed class Journal(IDbConnectionFactory connections) : IJournal
{
    private static string Card(string lang) => $"""
        a.slug AS Slug, a.title_{lang} AS Title, a.summary_{lang} AS Summary, a.video_id AS VideoId, a.published_on AS PublishedOn,
        p.slug AS PlayerSlug, p.name_{lang} AS PlayerName, p.photo_file AS PhotoFile, p.photo_source_url AS PhotoSourceUrl,
        p.photo_author AS PhotoAuthor, p.photo_license AS PhotoLicense, p.photo_license_url AS PhotoLicenseUrl
        """;

    private const string Source = "FROM articles a JOIN players p ON p.id = a.player_id";

    public async Task<IReadOnlyList<ArticleCard>> ListAsync(
        string culture, int? playerId = null, int take = 100, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<ArticleCard>(new CommandDefinition($"""
            SELECT {Card(ClubSql.Suffix(culture))} {Source}
            WHERE @playerId IS NULL OR a.player_id = @playerId
            ORDER BY a.published_on DESC, a.id LIMIT @take
            """, new { playerId, take }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Article?> FindAsync(string slug, string culture, CancellationToken cancellationToken = default)
    {
        var lang = ClubSql.Suffix(culture);
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleOrDefaultAsync<Article>(new CommandDefinition($"""
            SELECT {Card(lang)}, a.body_{lang} AS Body, a.source_url AS SourceUrl, a.video_channel AS VideoChannel,
                a.video_embeddable AS VideoEmbeddable
            {Source} WHERE a.slug = @slug
            """, new { slug }, cancellationToken: cancellationToken));
    }
}
