using Dapper;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Data;

namespace LegendsCircle.Data.Club;

public sealed class PartnerCatalog(IDbConnectionFactory connections, TimeProvider clock) : IPartnerCatalog
{
    private static string Card(string lang) => $"""
        p.id AS Id, p.slug AS Slug, p.category AS Category, p.name_{lang} AS Name, p.place_{lang} AS Place,
        p.summary_{lang} AS Summary, {ClubSql.PhotoColumns}
        """;

    private const string Source = "FROM partners p JOIN media m ON m.file = p.photo_file";

    // The code is cut off here and not in the page, so no page can leak it.
    private static string BenefitQuery(string lang) => $"""
        SELECT p.slug AS PartnerSlug, p.name_{lang} AS PartnerName, b.title_{lang} AS Title, b.details_{lang} AS Details,
            b.inner_circle_only AS InnerCircleOnly, b.valid_until AS ValidUntil,
            IF(@InnerCircle OR (@Member AND NOT b.inner_circle_only), b.code, NULL) AS Code
        FROM benefits b JOIN partners p ON p.id = b.partner_id
        WHERE b.valid_until >= @Today
        """;

    public async Task<IReadOnlyList<PartnerCard>> ListAsync(string? category, string culture, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<PartnerCard>(new CommandDefinition($"""
            SELECT {Card(ClubSql.Suffix(culture))} {Source}
            WHERE @category IS NULL OR p.category = @category ORDER BY Name
            """, new { category }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Partner?> FindAsync(string slug, BenefitAccess access, string culture, CancellationToken cancellationToken = default)
    {
        var lang = ClubSql.Suffix(culture);
        await using var db = await connections.OpenAsync(cancellationToken);
        var partner = await db.QuerySingleOrDefaultAsync<Partner>(new CommandDefinition(
            $"SELECT {Card(lang)}, p.body_{lang} AS Body {Source} WHERE p.slug = @slug",
            new { slug }, cancellationToken: cancellationToken));
        if (partner is not null)
        {
            partner.Benefits = (await db.QueryAsync<Benefit>(new CommandDefinition(
                $"{BenefitQuery(lang)} AND p.id = @Id ORDER BY b.valid_until, b.id",
                Parameters(access, partner.Id), cancellationToken: cancellationToken))).AsList();
        }

        return partner;
    }

    public async Task<IReadOnlyList<Benefit>> BenefitsAsync(
        BenefitAccess access, string culture, int take = 100, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<Benefit>(new CommandDefinition(
            $"{BenefitQuery(ClubSql.Suffix(culture))} ORDER BY b.valid_until, b.id LIMIT @Take",
            Parameters(access, take: take), cancellationToken: cancellationToken))).AsList();
    }

    public async Task<int> AddRequestAsync(PartnerRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT INTO partner_requests (company, name, email, category, message, culture)
            VALUES (@Company, @Name, @Email, @Category, @Message, @Culture);
            SELECT LAST_INSERT_ID();
            """, request, cancellationToken: cancellationToken));
    }

    private object Parameters(BenefitAccess access, int? id = null, int take = 100) => new
    {
        Member = access >= BenefitAccess.Member,
        InnerCircle = access == BenefitAccess.InnerCircle,
        Today = clock.GetUtcNow().UtcDateTime.Date,
        Id = id,
        Take = take,
    };
}
