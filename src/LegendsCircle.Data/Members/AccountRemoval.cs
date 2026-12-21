using System.Data;
using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Members;

namespace LegendsCircle.Data.Members;

public sealed class AccountRemoval(IDbConnectionFactory connections, TimeProvider clock) : IAccountRemoval
{
    public async Task<IReadOnlyList<int>> RemoveAsync(string userId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var db = await connections.OpenAsync(cancellationToken);
        var open = await db.QueryAsync<int>(new CommandDefinition("""
            SELECT b.experience_id FROM bookings b JOIN experiences e ON e.id = b.experience_id
            WHERE b.user_id = @userId AND b.status IN ('requested', 'approved', 'waitlisted') AND e.starts_at_utc > @now
            """, new { userId, now }, cancellationToken: cancellationToken));

        // The same procedure as a cancel from the page, without the notice period: the member is leaving either way.
        var promoted = new List<int>();
        foreach (var experienceId in open)
        {
            var (_, promotedId) = await db.QuerySingleAsync<(string, int?)>(new CommandDefinition("booking_cancel",
                new { p_experience_id = experienceId, p_user_id = userId, p_notice_hours = 0, p_now = now },
                commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
            if (promotedId is { } id)
            {
                promoted.Add(id);
            }
        }

        // Bookings, notifications, the profile and roles go with the account. Donations and the audit log keep
        // their rows without a name, and guest donations are deleted after 30 days like any other.
        await db.ExecuteAsync(new CommandDefinition(
            "DELETE FROM users WHERE id = @userId", new { userId }, cancellationToken: cancellationToken));
        return promoted;
    }
}
