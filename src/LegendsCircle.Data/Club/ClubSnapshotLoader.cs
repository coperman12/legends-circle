using System.Data.Common;
using System.Text.Json;
using Dapper;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Players;
using Microsoft.Extensions.Logging;

namespace LegendsCircle.Data.Club;

/// <summary>
/// Loads the embedded data/club.json, with the photo credits of data/media.json, into MySQL in one transaction.
/// Runs after the players are loaded, because hosts and articles point at them.
/// Rows are matched by slug and keep their ids, so what members did with them survives a reload.
/// </summary>
public sealed class ClubSnapshotLoader(IDbConnectionFactory connections, TimeProvider clock, ILogger<ClubSnapshotLoader> logger)
{
    private const string Name = "club";

    public static ClubSnapshot ReadClub() => Parse<ClubSnapshot>(EmbeddedData.Read("club.json"));

    /// <summary>Photo credits by media key, written by the importer.</summary>
    public static IReadOnlyDictionary<string, PhotoEntry> ReadMedia() =>
        Parse<Dictionary<string, PhotoEntry>>(EmbeddedData.Read("media.json"));

    public Task LoadAsync(CancellationToken cancellationToken = default) => LoadAsync(force: false, cancellationToken);

    /// <summary>
    /// Dates in the file are days from the day it is loaded. Once the first upcoming experience is over,
    /// everything is dated again, so a demo that stays online never runs out of upcoming experiences.
    /// </summary>
    public async Task RefreshDatesAsync(CancellationToken cancellationToken = default)
    {
        var upcoming = ReadClub().Experiences.Count(e => e.Schedule is { InDays: > 0 });
        await using var db = await connections.OpenAsync(cancellationToken);
        var left = await db.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM experiences WHERE starts_at_utc > @Now",
            new { Now = clock.GetUtcNow().UtcDateTime }, cancellationToken: cancellationToken));
        if (left < upcoming)
        {
            await LoadAsync(force: true, cancellationToken);
        }
    }

    private async Task LoadAsync(bool force, CancellationToken cancellationToken)
    {
        var hash = EmbeddedData.Hash(EmbeddedData.Read("club.json"), EmbeddedData.Read("media.json"));
        await using var db = await connections.OpenAsync(cancellationToken);
        if (!force && await DataSnapshots.IsLoadedAsync(db, Name, hash))
        {
            return;
        }

        var club = ReadClub();
        var media = ReadMedia();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        await db.ExecuteAsync("""
            INSERT INTO media (file, source_url, author, license, license_url)
            VALUES (@File, @SourceUrl, @Author, @License, @LicenseUrl) AS n
            ON DUPLICATE KEY UPDATE source_url = n.source_url, author = n.author, license = n.license, license_url = n.license_url
            """, media.Values, transaction);
        await db.ExecuteAsync("""
            INSERT INTO cities (slug, name_en, name_he, latitude, longitude, time_zone)
            VALUES (@Slug, @En, @He, @Latitude, @Longitude, @TimeZone) AS n
            ON DUPLICATE KEY UPDATE name_en = n.name_en, name_he = n.name_he,
                latitude = n.latitude, longitude = n.longitude, time_zone = n.time_zone
            """, club.Cities.Select(c => new { c.Slug, c.Name.En, c.Name.He, c.Latitude, c.Longitude, c.TimeZone }), transaction);

        await LoadExperiencesAsync(db, transaction, club, media, today);
        await LoadPartnersAsync(db, transaction, club, media, today);
        await LoadMemorabiliaAsync(db, transaction, club, media);
        await LoadArticlesAsync(db, transaction, club, today);

        // Last, when nothing points at them any more.
        await DeleteMissingAsync(db, transaction, "cities", club.Cities.Select(c => c.Slug));
        await db.ExecuteAsync("DELETE FROM media WHERE file NOT IN @Files", new { Files = media.Values.Select(m => m.File) }, transaction);

        await DataSnapshots.MarkLoadedAsync(db, transaction, Name, hash);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Club snapshot loaded: {Experiences} experiences, {Partners} partners, {Articles} articles",
            club.Experiences.Count, club.Partners.Count, club.Articles.Count);
    }

    private static async Task LoadExperiencesAsync(
        DbConnection db, DbTransaction transaction, ClubSnapshot club, IReadOnlyDictionary<string, PhotoEntry> media, DateOnly today)
    {
        await DeleteMissingAsync(db, transaction, "experiences", club.Experiences.Select(e => e.Slug));
        var zones = club.Cities.ToDictionary(c => c.Slug, c => TimeZoneInfo.FindSystemTimeZoneById(c.TimeZone));
        await db.ExecuteAsync("""
            INSERT INTO experiences (slug, kind, city_slug, title_en, title_he, summary_en, summary_he, body_en, body_he,
                venue_en, venue_he, starts_at_utc, duration_minutes, capacity, inner_circle_only, photo_file)
            VALUES (@Slug, @Kind, @City, @TitleEn, @TitleHe, @SummaryEn, @SummaryHe, @BodyEn, @BodyHe,
                @VenueEn, @VenueHe, @StartsAtUtc, @DurationMinutes, @Capacity, @InnerCircleOnly, @Photo) AS n
            ON DUPLICATE KEY UPDATE kind = n.kind, city_slug = n.city_slug, title_en = n.title_en, title_he = n.title_he,
                summary_en = n.summary_en, summary_he = n.summary_he, body_en = n.body_en, body_he = n.body_he,
                venue_en = n.venue_en, venue_he = n.venue_he, starts_at_utc = n.starts_at_utc,
                duration_minutes = n.duration_minutes, capacity = n.capacity,
                inner_circle_only = n.inner_circle_only, photo_file = n.photo_file
            """, club.Experiences.Select(e => new
        {
            e.Slug, e.Kind, e.City, TitleEn = e.Title.En, TitleHe = e.Title.He, SummaryEn = e.Summary.En, SummaryHe = e.Summary.He,
            BodyEn = e.Body.Joined.En, BodyHe = e.Body.Joined.He, VenueEn = e.Schedule?.Venue.En, VenueHe = e.Schedule?.Venue.He,
            StartsAtUtc = e.Schedule is { } schedule
                ? TimeZoneInfo.ConvertTimeToUtc(today.AddDays(schedule.InDays).ToDateTime(schedule.Time), zones[e.City])
                : (DateTime?)null,
            e.Schedule?.DurationMinutes, e.Schedule?.Capacity, e.InnerCircleOnly, Photo = media[e.Photo].File,
        }), transaction);

        await db.ExecuteAsync("DELETE FROM experience_hosts", transaction: transaction);
        await db.ExecuteAsync("""
            INSERT INTO experience_hosts (experience_id, player_id, sort_order)
            SELECT e.id, p.id, @Sort FROM experiences e JOIN players p ON p.slug = @Host WHERE e.slug = @Slug
            """, club.Experiences.SelectMany(e => e.Hosts.Select((host, i) => new { e.Slug, Host = host, Sort = i })), transaction);
    }

    private static async Task LoadPartnersAsync(
        DbConnection db, DbTransaction transaction, ClubSnapshot club, IReadOnlyDictionary<string, PhotoEntry> media, DateOnly today)
    {
        await DeleteMissingAsync(db, transaction, "partners", club.Partners.Select(p => p.Slug));
        await db.ExecuteAsync("""
            INSERT INTO partners (slug, category, name_en, name_he, place_en, place_he, summary_en, summary_he, body_en, body_he, photo_file)
            VALUES (@Slug, @Category, @NameEn, @NameHe, @PlaceEn, @PlaceHe, @SummaryEn, @SummaryHe, @BodyEn, @BodyHe, @Photo) AS n
            ON DUPLICATE KEY UPDATE category = n.category, name_en = n.name_en, name_he = n.name_he,
                place_en = n.place_en, place_he = n.place_he, summary_en = n.summary_en, summary_he = n.summary_he,
                body_en = n.body_en, body_he = n.body_he, photo_file = n.photo_file
            """, club.Partners.Select(p => new
        {
            p.Slug, p.Category, NameEn = p.Name.En, NameHe = p.Name.He, PlaceEn = p.Place.En, PlaceHe = p.Place.He,
            SummaryEn = p.Summary.En, SummaryHe = p.Summary.He, BodyEn = p.Body.Joined.En, BodyHe = p.Body.Joined.He,
            Photo = media[p.Photo].File,
        }), transaction);

        await DeleteMissingAsync(db, transaction, "benefits", club.Partners.SelectMany(p => p.Benefits).Select(b => b.Slug));
        await db.ExecuteAsync("""
            INSERT INTO benefits (slug, partner_id, title_en, title_he, details_en, details_he, code, valid_until, inner_circle_only)
            SELECT @Slug, p.id, @TitleEn, @TitleHe, @DetailsEn, @DetailsHe, @Code, @ValidUntil, @InnerCircleOnly
            FROM partners p WHERE p.slug = @Partner
            ON DUPLICATE KEY UPDATE partner_id = p.id, title_en = @TitleEn, title_he = @TitleHe, details_en = @DetailsEn,
                details_he = @DetailsHe, code = @Code, valid_until = @ValidUntil, inner_circle_only = @InnerCircleOnly
            """, club.Partners.SelectMany(p => p.Benefits.Select(b => new
        {
            b.Slug, Partner = p.Slug, TitleEn = b.Title.En, TitleHe = b.Title.He, DetailsEn = b.Details.En, DetailsHe = b.Details.He,
            b.Code, ValidUntil = today.AddDays(b.ValidForDays).ToDateTime(TimeOnly.MinValue), b.InnerCircleOnly,
        })), transaction);
    }

    private static async Task LoadMemorabiliaAsync(
        DbConnection db, DbTransaction transaction, ClubSnapshot club, IReadOnlyDictionary<string, PhotoEntry> media)
    {
        await DeleteMissingAsync(db, transaction, "memorabilia", club.Memorabilia.Select(m => m.Slug));
        await db.ExecuteAsync("""
            INSERT INTO memorabilia (slug, title_en, title_he, body_en, body_he, era, photo_file, sort_order)
            VALUES (@Slug, @TitleEn, @TitleHe, @BodyEn, @BodyHe, @Era, @Photo, @Sort) AS n
            ON DUPLICATE KEY UPDATE title_en = n.title_en, title_he = n.title_he, body_en = n.body_en, body_he = n.body_he,
                era = n.era, photo_file = n.photo_file, sort_order = n.sort_order
            """, club.Memorabilia.Select((m, i) => new
        {
            m.Slug, TitleEn = m.Title.En, TitleHe = m.Title.He, BodyEn = m.Body.En, BodyHe = m.Body.He, m.Era,
            Photo = media[m.Photo].File, Sort = i,
        }), transaction);
    }

    private static async Task LoadArticlesAsync(DbConnection db, DbTransaction transaction, ClubSnapshot club, DateOnly today)
    {
        await DeleteMissingAsync(db, transaction, "articles", club.Articles.Select(a => a.Slug));
        await db.ExecuteAsync("""
            INSERT INTO articles (slug, player_id, title_en, title_he, summary_en, summary_he, body_en, body_he,
                source_url, video_id, video_channel, video_embeddable, published_on)
            SELECT @Slug, p.id, @TitleEn, @TitleHe, @SummaryEn, @SummaryHe, @BodyEn, @BodyHe,
                @Source, @VideoId, @VideoChannel, @VideoEmbeddable, @PublishedOn
            FROM players p WHERE p.slug = @Player
            ON DUPLICATE KEY UPDATE player_id = p.id, title_en = @TitleEn, title_he = @TitleHe, summary_en = @SummaryEn,
                summary_he = @SummaryHe, body_en = @BodyEn, body_he = @BodyHe, source_url = @Source, video_id = @VideoId,
                video_channel = @VideoChannel, video_embeddable = @VideoEmbeddable, published_on = @PublishedOn
            """, club.Articles.Select(a => new
        {
            a.Slug, a.Player, TitleEn = a.Title.En, TitleHe = a.Title.He, SummaryEn = a.Summary.En, SummaryHe = a.Summary.He,
            BodyEn = a.Body.Joined.En, BodyHe = a.Body.Joined.He, a.Source, VideoId = a.Video?.Id, VideoChannel = a.Video?.Channel,
            VideoEmbeddable = a.Video?.Embeddable ?? true,
            PublishedOn = today.AddDays(-a.DaysAgo).ToDateTime(TimeOnly.MinValue),
        }), transaction);
    }

    // Table names are constants from this class, never input.
    private static Task DeleteMissingAsync(DbConnection db, DbTransaction transaction, string table, IEnumerable<string> slugs) =>
        db.ExecuteAsync($"DELETE FROM {table} WHERE slug NOT IN @Slugs", new { Slugs = slugs }, transaction);

    private static T Parse<T>(byte[] content) => JsonSerializer.Deserialize<T>(content, JsonSerializerOptions.Web)!;
}
