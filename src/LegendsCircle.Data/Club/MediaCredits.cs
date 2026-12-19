using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Media;

namespace LegendsCircle.Data.Club;

public sealed class MediaCredits(IDbConnectionFactory connections) : IMediaCredits
{
    public async Task<IReadOnlyList<MediaCredit>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<MediaCredit>(new CommandDefinition(
            $"SELECT {ClubSql.PhotoColumns} FROM media m ORDER BY m.file", cancellationToken: cancellationToken))).AsList();
    }
}
