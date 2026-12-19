using Dapper;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Players;
using LegendsCircle.Data.Players;

namespace LegendsCircle.Data.Club;

public sealed class ExperienceCatalog(IDbConnectionFactory connections, TimeProvider clock) : IExperienceCatalog
{
    internal static string Card(string lang) => $"""
        e.id AS Id, e.slug AS Slug, e.kind AS Kind, c.name_{lang} AS City, c.time_zone AS TimeZone,
        e.title_{lang} AS Title, e.summary_{lang} AS Summary, e.inner_circle_only AS InnerCircleOnly,
        e.starts_at_utc AS StartsAtUtc, {ClubSql.PhotoColumns}
        """;

    internal const string Source = "FROM experiences e JOIN cities c ON c.slug = e.city_slug JOIN media m ON m.file = e.photo_file";

    public async Task<IReadOnlyList<ExperienceCard>> ListAsync(
        ExperienceFilter filter, string culture, CancellationToken cancellationToken = default)
    {
        var (time, order) = filter.Past
            ? ("e.starts_at_utc < @Now", "e.starts_at_utc DESC, e.id")
            : ("(e.starts_at_utc >= @Now OR e.starts_at_utc IS NULL)", "e.starts_at_utc IS NULL, e.starts_at_utc, e.id");
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<ExperienceCard>(new CommandDefinition($"""
            SELECT {Card(ClubSql.Suffix(culture))} {Source}
            WHERE {time}
              AND (@Kind IS NULL OR e.kind = @Kind)
              AND (@City IS NULL OR e.city_slug = @City)
              AND (@PlayerId IS NULL OR EXISTS (
                    SELECT 1 FROM experience_hosts h WHERE h.experience_id = e.id AND h.player_id = @PlayerId))
            ORDER BY {order} LIMIT @Take
            """, new { filter.Kind, filter.City, filter.PlayerId, filter.Take, Now = clock.GetUtcNow().UtcDateTime },
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Experience?> FindAsync(string slug, string culture, CancellationToken cancellationToken = default)
    {
        var lang = ClubSql.Suffix(culture);
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var results = await db.QueryMultipleAsync(new CommandDefinition($"""
            SELECT {Card(lang)}, e.body_{lang} AS Body, e.venue_{lang} AS Venue,
                e.duration_minutes AS DurationMinutes, e.capacity AS Capacity
            {Source} WHERE e.slug = @slug;

            SELECT {PlayerDirectory.CardColumns} {PlayerDirectory.Source}
            JOIN experience_hosts h ON h.player_id = p.id JOIN experiences e ON e.id = h.experience_id
            WHERE e.slug = @slug ORDER BY h.sort_order;
            """, new { slug }, cancellationToken: cancellationToken));
        var experience = await results.ReadSingleOrDefaultAsync<Experience>();
        if (experience is not null)
        {
            experience.Hosts = (await results.ReadAsync<PlayerCard>()).AsList();
        }

        return experience;
    }

    public async Task<IReadOnlyList<CityPoint>> CitiesAsync(string culture, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<CityPoint>(new CommandDefinition($"""
            SELECT c.slug AS Slug, c.name_{ClubSql.Suffix(culture)} AS Name, c.latitude AS Latitude, c.longitude AS Longitude,
                CAST(SUM(e.starts_at_utc IS NULL OR e.starts_at_utc >= @Now) AS SIGNED) AS Upcoming
            FROM cities c JOIN experiences e ON e.city_slug = c.slug
            GROUP BY c.slug ORDER BY Name
            """, new { Now = clock.GetUtcNow().UtcDateTime }, cancellationToken: cancellationToken))).AsList();
    }
}
