using Dapper;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Data;
using LegendsCircle.Data.Club;

namespace LegendsCircle.Data.Admin;

public sealed class AdminDesk(IDbConnectionFactory connections, TimeProvider clock) : IAdminDesk
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private const string HasRole = """
        EXISTS (SELECT 1 FROM user_roles ur JOIN roles r ON r.id = ur.role_id
                WHERE ur.user_id = u.id AND r.normalized_name = '{0}')
        """;

    private static readonly string IsInnerCircle = string.Format(HasRole, "INNERCIRCLE");
    private static readonly string IsAdmin = string.Format(HasRole, "ADMIN");

    public async Task<DeskCounts> CountsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleAsync<DeskCounts>(new CommandDefinition($"""
            SELECT
                (SELECT COUNT(*) FROM bookings WHERE status = 'requested') AS OpenRequests,
                (SELECT COUNT(*) FROM bookings WHERE status = 'waitlisted') AS Waiting,
                (SELECT COUNT(*) FROM contact_requests WHERE status = 'new')
                    + (SELECT COUNT(*) FROM partner_requests WHERE status = 'new')
                    + (SELECT COUNT(*) FROM memorabilia_requests WHERE status = 'new') AS NewMessages,
                (SELECT COUNT(*) FROM users WHERE email_confirmed = 1) AS Members,
                (SELECT COUNT(*) FROM users u WHERE {IsInnerCircle}) AS InnerCircle,
                (SELECT COUNT(*) FROM donations WHERE status = 'paid') AS Donations
            """, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<MemberRow>> MembersAsync(string? text, CancellationToken cancellationToken = default)
    {
        var pattern = string.IsNullOrWhiteSpace(text) ? null : $"%{ClubSql.EscapeLike(text.Trim())}%";
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<MemberRow>(new CommandDefinition($"""
            SELECT u.id AS Id, u.display_name AS Name, u.email AS Email, u.created_at AS CreatedAt, u.last_login_at AS LastLoginAt,
                {IsInnerCircle} AS IsInnerCircle, {IsAdmin} AS IsAdmin,
                (SELECT COUNT(*) FROM bookings b WHERE b.user_id = u.id AND b.status = 'approved') AS Approved
            FROM users u
            WHERE @pattern IS NULL OR u.display_name LIKE @pattern OR u.email LIKE @pattern
            ORDER BY u.created_at DESC, u.id LIMIT @Take
            """, new { pattern, Take = IAdminDesk.PageSize }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<InboxMessage>> InboxAsync(bool handled, string culture, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<InboxMessage>(new CommandDefinition($"""
            SELECT 'contact' AS Source, c.id AS Id, c.name AS Name, c.email AS Email, c.topic AS Subject,
                c.message AS Message, c.created_at AS CreatedAt
            FROM contact_requests c WHERE c.status = @status
            UNION ALL
            SELECT 'partner', p.id, p.name, p.email, p.company, p.message, p.created_at
            FROM partner_requests p WHERE p.status = @status
            UNION ALL
            SELECT 'memorabilia', r.id, u.display_name, u.email, i.title_{ClubSql.Suffix(culture)}, NULL, r.created_at
            FROM memorabilia_requests r JOIN users u ON u.id = r.user_id JOIN memorabilia i ON i.id = r.item_id
            WHERE r.status = @status
            ORDER BY CreatedAt DESC LIMIT @Take
            """, new { status = Status(handled), Take = IAdminDesk.PageSize }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<bool> SetHandledAsync(
        string source, int id, bool handled, string adminId, CancellationToken cancellationToken = default)
    {
        var table = source switch
        {
            MessageSources.Contact => "contact_requests",
            MessageSources.Partner => "partner_requests",
            MessageSources.Memorabilia => "memorabilia_requests",
            _ => null,
        };
        if (table is null)
        {
            return false;
        }

        await using var db = await connections.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var rows = await db.ExecuteAsync($"UPDATE {table} SET status = @To WHERE id = @id AND status = @From",
            new { id, To = Status(handled), From = Status(!handled) }, transaction);
        if (rows == 1)
        {
            await db.ExecuteAsync("""
                INSERT INTO audit_log (actor_id, action, details, created_at) VALUES (@adminId, @Action, @Details, @Now)
                """, new
            {
                adminId, Details = $"{source} #{id}", Now,
                Action = handled ? AuditActions.MessageHandled : AuditActions.MessageReopened,
            }, transaction);
        }

        await transaction.CommitAsync(cancellationToken);
        return rows == 1;
    }

    public async Task<IReadOnlyList<AuditEntry>> AuditAsync(
        string culture, int take = IAdminDesk.PageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<AuditEntry>(new CommandDefinition($"""
            SELECT l.action AS Action, a.display_name AS Actor, m.display_name AS Member,
                e.title_{ClubSql.Suffix(culture)} AS Experience, l.details AS Details, l.created_at AS CreatedAt
            FROM audit_log l
            LEFT JOIN users a ON a.id = l.actor_id LEFT JOIN users m ON m.id = l.member_id
            LEFT JOIN experiences e ON e.id = l.experience_id
            ORDER BY l.created_at DESC, l.id DESC LIMIT @take
            """, new { take }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task RecordAsync(string action, string? actorId, string? memberId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO audit_log (actor_id, action, member_id, created_at) VALUES (@actorId, @action, @memberId, @Now)
            """, new { actorId, action, memberId, Now }, cancellationToken: cancellationToken));
    }

    private static string Status(bool handled) => handled ? "handled" : "new";
}
