using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Members;
using LegendsCircle.Data.Club;

namespace LegendsCircle.Data.Members;

public sealed class Notifications(IDbConnectionFactory connections, TimeProvider clock) : INotifications
{
    public async Task<IReadOnlyList<Notification>> ListAsync(
        string userId, NotificationFilter filter, string culture, CancellationToken cancellationToken = default)
    {
        var condition = filter switch
        {
            NotificationFilter.Unread => "AND n.read_at IS NULL",
            NotificationFilter.Important => "AND n.is_important = 1",
            _ => "",
        };
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<Notification>(new CommandDefinition($"""
            SELECT n.id AS Id, n.kind AS Kind, n.is_important AS IsImportant, n.created_at AS CreatedAt, n.read_at AS ReadAt,
                e.slug AS ExperienceSlug, e.title_{ClubSql.Suffix(culture)} AS ExperienceTitle
            FROM notifications n LEFT JOIN experiences e ON e.id = n.experience_id
            WHERE n.user_id = @userId {condition}
            ORDER BY n.created_at DESC, n.id DESC LIMIT 100
            """, new { userId }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<int> UnreadCountAsync(string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM notifications WHERE user_id = @userId AND read_at IS NULL",
            new { userId }, cancellationToken: cancellationToken));
    }

    public async Task MarkReadAsync(string userId, int? id, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition("""
            UPDATE notifications SET read_at = @Now
            WHERE user_id = @userId AND read_at IS NULL AND (@id IS NULL OR id = @id)
            """, new { userId, id, Now = clock.GetUtcNow().UtcDateTime }, cancellationToken: cancellationToken));
    }

    public async Task AddAsync(string userId, string kind, bool isImportant, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO notifications (user_id, kind, is_important, created_at) VALUES (@userId, @kind, @isImportant, @Now)
            """, new { userId, kind, isImportant, Now = clock.GetUtcNow().UtcDateTime }, cancellationToken: cancellationToken));
    }
}
