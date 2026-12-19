using System.Data;
using Dapper;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Data;
using LegendsCircle.Data.Admin;

namespace LegendsCircle.Data.Club;

/// <summary>Reads are plain SQL. Every change goes through a stored procedure that locks the experience row.</summary>
public sealed class Bookings(IDbConnectionFactory connections, TimeProvider clock) : IBookings
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<BookingState> StateAsync(int experienceId, string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var results = await db.QueryMultipleAsync(new CommandDefinition("""
            SELECT b.status AS Status,
                (SELECT COUNT(*) FROM bookings a WHERE a.experience_id = e.id AND a.status = 'approved') AS Approved,
                IF(b.status = 'waitlisted',
                   (SELECT COUNT(*) FROM bookings w WHERE w.experience_id = e.id AND w.status = 'waitlisted'
                        AND (w.waitlisted_at, w.id) <= (b.waitlisted_at, b.id)), NULL) AS QueuePosition
            FROM experiences e LEFT JOIN bookings b ON b.experience_id = e.id AND b.user_id = @userId
            WHERE e.id = @experienceId;

            SELECT u.display_name FROM bookings b
            JOIN users u ON u.id = b.user_id JOIN user_profiles p ON p.user_id = u.id
            WHERE b.experience_id = @experienceId AND b.status = 'approved' AND p.show_to_members = 1
            ORDER BY u.display_name;
            """, new { experienceId, userId }, cancellationToken: cancellationToken));
        var state = await results.ReadSingleOrDefaultAsync<BookingState>() ?? new BookingState();
        state.Guests = (await results.ReadAsync<string>()).AsList();
        return state;
    }

    public async Task<IReadOnlyList<MemberBooking>> ForMemberAsync(string userId, string culture, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<string, ExperienceCard, MemberBooking>(new CommandDefinition($"""
            SELECT b.status AS Status, {ExperienceCatalog.Card(ClubSql.Suffix(culture))}
            {ExperienceCatalog.Source} JOIN bookings b ON b.experience_id = e.id
            WHERE b.user_id = @userId AND b.status <> 'cancelled'
            ORDER BY e.starts_at_utc < @Now, IF(e.starts_at_utc < @Now, NULL, e.starts_at_utc), e.starts_at_utc DESC, e.id
            """, new { userId, Now }, cancellationToken: cancellationToken),
            (status, experience) => new MemberBooking(status, experience), splitOn: "Id")).AsList();
    }

    public async Task<BookingRequestResult> RequestAsync(
        int experienceId, string userId, string? note, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var result = await db.QuerySingleAsync<string>(Procedure("booking_request", new
        {
            p_experience_id = experienceId, p_user_id = userId, p_note = note, p_now = Now,
        }, cancellationToken));
        return Parse<BookingRequestResult>(result);
    }

    public async Task<(BookingCancelResult Result, int? PromotedId)> CancelAsync(
        int experienceId, string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var (result, promotedId) = await db.QuerySingleAsync<(string, int?)>(Procedure("booking_cancel", new
        {
            p_experience_id = experienceId, p_user_id = userId, p_notice_hours = BookingRules.CancelNoticeHours, p_now = Now,
        }, cancellationToken));
        return (Parse<BookingCancelResult>(result), promotedId);
    }

    public async Task<BookingDecisionResult> DecideAsync(
        int bookingId, string decision, string adminId, DeskScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var result = await db.QuerySingleAsync<string>(Procedure("booking_decide", new
        {
            p_booking_id = bookingId, p_decision = decision, p_actor_id = adminId, p_demo_only = AdminDesk.IsDemoOnly(scope), p_now = Now,
        }, cancellationToken));
        return Parse<BookingDecisionResult>(result);
    }

    public async Task<IReadOnlyList<BookingRow>> ListAsync(
        string status, string culture, DeskScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<BookingRow>(new CommandDefinition($"""
            SELECT b.id AS Id, b.status AS Status, b.note AS Note, b.requested_at AS RequestedAt,
                u.display_name AS MemberName, u.email AS MemberEmail,
                EXISTS (SELECT 1 FROM user_roles ur JOIN roles r ON r.id = ur.role_id
                        WHERE ur.user_id = u.id AND r.normalized_name = 'INNERCIRCLE') AS IsInnerCircle,
                e.slug AS ExperienceSlug, e.title_{ClubSql.Suffix(culture)} AS ExperienceTitle,
                e.starts_at_utc AS StartsAtUtc, e.capacity AS Capacity,
                (SELECT COUNT(*) FROM bookings a WHERE a.experience_id = e.id AND a.status = 'approved') AS Approved
            FROM bookings b JOIN users u ON u.id = b.user_id JOIN experiences e ON e.id = b.experience_id
            WHERE b.status = @status AND {AdminDesk.InScope("u")}
            ORDER BY CASE b.status
                    WHEN 'requested' THEN b.requested_at
                    WHEN 'waitlisted' THEN b.waitlisted_at END,
                b.decided_at DESC, b.id
            LIMIT 200
            """, new { status, DemoOnly = AdminDesk.IsDemoOnly(scope) }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<BookingNotice?> NoticeAsync(int bookingId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleOrDefaultAsync<BookingNotice>(new CommandDefinition("""
            SELECT b.status AS Status, u.email AS Email, u.display_name AS Name, u.preferred_culture AS Culture,
                COALESCE(p.email_updates, 1) AS EmailUpdates, e.slug AS Slug
            FROM bookings b JOIN users u ON u.id = b.user_id JOIN experiences e ON e.id = b.experience_id
            LEFT JOIN user_profiles p ON p.user_id = u.id
            WHERE b.id = @bookingId
            """, new { bookingId }, cancellationToken: cancellationToken));
    }

    private static CommandDefinition Procedure(string name, object parameters, CancellationToken cancellationToken) =>
        new(name, parameters, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken);

    /// <summary>Procedures answer in snake_case: not_allowed is NotAllowed.</summary>
    private static T Parse<T>(string result) where T : struct, Enum =>
        Enum.Parse<T>(result.Replace("_", ""), ignoreCase: true);
}
