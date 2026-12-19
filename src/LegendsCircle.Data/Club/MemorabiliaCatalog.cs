using Dapper;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Data;
using MySqlConnector;

namespace LegendsCircle.Data.Club;

public sealed class MemorabiliaCatalog(IDbConnectionFactory connections) : IMemorabiliaCatalog
{
    public async Task<IReadOnlyList<MemorabiliaItem>> ListAsync(string userId, string culture, CancellationToken cancellationToken = default)
    {
        var lang = ClubSql.Suffix(culture);
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<MemorabiliaItem>(new CommandDefinition($"""
            SELECT i.id AS Id, i.slug AS Slug, i.title_{lang} AS Title, i.body_{lang} AS Body, i.era AS Era,
                r.user_id IS NOT NULL AS Requested, {ClubSql.PhotoColumns}
            FROM memorabilia i JOIN media m ON m.file = i.photo_file
            LEFT JOIN memorabilia_requests r ON r.item_id = i.id AND r.user_id = @userId
            ORDER BY i.sort_order
            """, new { userId }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<MemorabiliaRequestResult> RequestAsync(string slug, string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var itemId = await db.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT id FROM memorabilia WHERE slug = @slug", new { slug }, cancellationToken: cancellationToken));
        if (itemId is null)
        {
            return MemorabiliaRequestResult.UnknownItem;
        }

        try
        {
            await db.ExecuteAsync(new CommandDefinition(
                "INSERT INTO memorabilia_requests (item_id, user_id) VALUES (@itemId, @userId)",
                new { itemId, userId }, cancellationToken: cancellationToken));
            return MemorabiliaRequestResult.Added;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            // The primary key decides, so two clicks at the same moment still make one request.
            return MemorabiliaRequestResult.AlreadyRequested;
        }
    }
}
