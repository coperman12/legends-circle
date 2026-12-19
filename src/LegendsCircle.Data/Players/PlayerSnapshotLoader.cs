using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Players;
using Microsoft.Extensions.Logging;

namespace LegendsCircle.Data.Players;

/// <summary>Loads the embedded data/players.json into MySQL, in one transaction, when the file has changed.</summary>
public sealed class PlayerSnapshotLoader(IDbConnectionFactory connections, ILogger<PlayerSnapshotLoader> logger)
{
    private const string Name = "players";

    public static byte[] ReadEmbedded()
    {
        using var stream = typeof(PlayerSnapshotLoader).Assembly.GetManifestResourceStream("players.json")!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    public static PlayerSnapshot Parse(byte[] content) =>
        JsonSerializer.Deserialize<PlayerSnapshot>(content, JsonSerializerOptions.Web)!;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var content = ReadEmbedded();
        var hash = Convert.ToHexStringLower(SHA256.HashData(content));
        await using var db = await connections.OpenAsync(cancellationToken);
        if (await db.ExecuteScalarAsync<string?>("SELECT content_hash FROM data_snapshots WHERE name = @Name", new { Name }) == hash)
        {
            return;
        }

        var snapshot = Parse(content);
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        await db.ExecuteAsync("""
            INSERT INTO countries (code, name_en, name_he) VALUES (@Key, @En, @He) AS n
            ON DUPLICATE KEY UPDATE name_en = n.name_en, name_he = n.name_he
            """, snapshot.Countries.Select(c => new { c.Key, c.Value.En, c.Value.He }), transaction);
        await db.ExecuteAsync("""
            INSERT INTO teams (id, name_en, name_he, is_national) VALUES (@Key, @En, @He, @National) AS n
            ON DUPLICATE KEY UPDATE name_en = n.name_en, name_he = n.name_he, is_national = n.is_national
            """, snapshot.Teams.Select(t => new { t.Key, t.Value.En, t.Value.He, t.Value.National }), transaction);
        await db.ExecuteAsync("""
            INSERT INTO awards (id, name_en, name_he) VALUES (@Key, @En, @He) AS n
            ON DUPLICATE KEY UPDATE name_en = n.name_en, name_he = n.name_he
            """, snapshot.Awards.Select(a => new { a.Key, a.Value.En, a.Value.He }), transaction);

        // Players keep their id across reloads, so other tables can point at them.
        await db.ExecuteAsync("DELETE FROM players WHERE wikidata_id NOT IN @Ids",
            new { Ids = snapshot.Players.Select(p => p.WikidataId) }, transaction);
        await db.ExecuteAsync("""
            INSERT INTO players (wikidata_id, slug, name_en, name_he, position, country_code, born, died, article_en, article_he,
                photo_file, photo_source_url, photo_author, photo_license, photo_license_url)
            VALUES (@WikidataId, @Slug, @NameEn, @NameHe, @Position, @Country, @Born, @Died, @ArticleEn, @ArticleHe,
                @File, @SourceUrl, @Author, @License, @LicenseUrl) AS n
            ON DUPLICATE KEY UPDATE slug = n.slug, name_en = n.name_en, name_he = n.name_he, position = n.position,
                country_code = n.country_code, born = n.born, died = n.died, article_en = n.article_en, article_he = n.article_he,
                photo_file = n.photo_file, photo_source_url = n.photo_source_url, photo_author = n.photo_author,
                photo_license = n.photo_license, photo_license_url = n.photo_license_url
            """, snapshot.Players.Select(p => new
        {
            p.WikidataId, p.Slug, p.NameEn, p.NameHe, p.Position, p.Country,
            Born = p.Born.ToDateTime(TimeOnly.MinValue), Died = p.Died?.ToDateTime(TimeOnly.MinValue),
            p.ArticleEn, p.ArticleHe, p.Photo?.File, p.Photo?.SourceUrl, p.Photo?.Author, p.Photo?.License, p.Photo?.LicenseUrl,
        }), transaction);

        await db.ExecuteAsync("DELETE FROM player_teams", transaction: transaction);
        await db.ExecuteAsync("DELETE FROM player_awards", transaction: transaction);
        var ids = (await db.QueryAsync<(string WikidataId, int Id)>("SELECT wikidata_id, id FROM players", transaction: transaction))
            .ToDictionary(p => p.WikidataId, p => p.Id);
        await db.ExecuteAsync("""
            INSERT INTO player_teams (player_id, sort_order, team_id, from_year, to_year)
            VALUES (@PlayerId, @Sort, @Team, @From, @To)
            """, snapshot.Players.SelectMany(p => p.Career.Select((c, i) =>
            new { PlayerId = ids[p.WikidataId], Sort = i, c.Team, c.From, c.To })), transaction);
        await db.ExecuteAsync("INSERT INTO player_awards (player_id, award_id, year) VALUES (@PlayerId, @Award, @Year)",
            snapshot.Players.SelectMany(p => p.Awards.Select(a => new { PlayerId = ids[p.WikidataId], a.Award, a.Year })), transaction);

        await db.ExecuteAsync("""
            INSERT INTO data_snapshots (name, content_hash) VALUES (@Name, @hash) AS n
            ON DUPLICATE KEY UPDATE content_hash = n.content_hash
            """, new { Name, hash }, transaction);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Players snapshot loaded: {Count} players", snapshot.Players.Count);
    }
}
