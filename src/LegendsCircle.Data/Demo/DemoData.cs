using System.Data.Common;
using System.Text.Json;
using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Demo;

namespace LegendsCircle.Data.Demo;

public sealed class DemoData(IDbConnectionFactory connections, TimeProvider clock) : IDemoData
{
    private static readonly string Desk = DemoAccounts.ExampleEmail("desk");
    private static readonly string Examples = DemoAccounts.ExampleEmail("%");

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static DemoSnapshot ReadSnapshot() =>
        JsonSerializer.Deserialize<DemoSnapshot>(EmbeddedData.Read("demo.json"), JsonSerializerOptions.Web)!;

    public async Task<bool> NeedsResetAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var written = await db.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
            "SELECT created_at FROM users WHERE normalized_email = UPPER(@Desk) AND is_demo = 1",
            new { Desk }, cancellationToken: cancellationToken));
        return written is null || written < DemoRules.LastReset(Now);
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        // Rows that would stay behind without a name go first. Bookings and the rest follow their account.
        await db.ExecuteAsync("""
            DELETE l FROM audit_log l JOIN users u ON u.id IN (l.actor_id, l.member_id) WHERE u.is_demo = 1;
            DELETE d FROM donations d JOIN users u ON u.id = d.user_id WHERE u.is_demo = 1;
            DELETE FROM users WHERE is_demo = 1;

            DELETE u FROM users u
            WHERE COALESCE(u.last_login_at, u.created_at) < @Expired
                AND NOT EXISTS (SELECT 1 FROM user_roles ur JOIN roles r ON r.id = ur.role_id
                                WHERE ur.user_id = u.id AND r.normalized_name = 'ADMIN');
            DELETE FROM donations WHERE user_id IS NULL AND created_at < @Expired;
            """, new { Expired = Now.AddDays(-DemoRules.KeepMembersDays) }, transaction);
        await WriteExamplesAsync(db, transaction);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RefreshExamplesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var open = await db.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM bookings b JOIN users u ON u.id = b.user_id WHERE u.is_demo = 1 AND b.status = 'requested'
            """, cancellationToken: cancellationToken));
        if (open >= DemoRules.MinOpenRequests)
        {
            return;
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await WriteExamplesAsync(db, transaction);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task FurnishMemberAsync(string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.ExecuteAsync("""
            INSERT INTO user_profiles (user_id, email_updates) VALUES (@userId, 0);
            INSERT INTO user_interests (user_id, kind) VALUES (@userId, 'match'), (@userId, 'dinner');

            INSERT INTO bookings (experience_id, user_id, status, requested_at, waitlisted_at, decided_at)
            SELECT e.id, @userId, IF(e.slug = 'maracana-morning', 'waitlisted', 'approved'),
                DATE_SUB(@Now, INTERVAL 5 DAY), IF(e.slug = 'maracana-morning', DATE_SUB(@Now, INTERVAL 4 DAY), NULL),
                DATE_SUB(@Now, INTERVAL 4 DAY)
            FROM experiences e WHERE e.slug IN ('maracana-morning', 'lisbon-by-the-water');

            -- A place at the big match, as long as there is one.
            INSERT INTO bookings (experience_id, user_id, status, requested_at, decided_at)
            SELECT e.id, @userId, 'approved', DATE_SUB(@Now, INTERVAL 2 DAY), DATE_SUB(@Now, INTERVAL 1 DAY)
            FROM experiences e WHERE e.slug = 'north-london-legends'
                AND (SELECT COUNT(*) FROM bookings a WHERE a.experience_id = e.id AND a.status = 'approved') < e.capacity;

            INSERT INTO notifications (user_id, kind, experience_id, is_important, created_at)
            SELECT b.user_id, CONCAT('booking_', b.status), b.experience_id, b.status = 'approved', b.decided_at
            FROM bookings b JOIN experiences e ON e.id = b.experience_id
            WHERE b.user_id = @userId AND e.starts_at_utc > @Now;
            """, new { userId, Now }, transaction);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Replaces the example accounts and messages. Visitors' demo accounts stay.</summary>
    private async Task WriteExamplesAsync(DbConnection db, DbTransaction transaction)
    {
        var demo = ReadSnapshot();
        var now = Now;
        await db.ExecuteAsync("""
            DELETE l FROM audit_log l JOIN users u ON u.id IN (l.actor_id, l.member_id) WHERE u.is_demo = 1 AND u.email LIKE @Examples;
            DELETE FROM users WHERE is_demo = 1 AND email LIKE @Examples;
            DELETE FROM contact_requests WHERE is_demo = 1;
            DELETE FROM partner_requests WHERE is_demo = 1;
            """, new { Examples }, transaction);

        var deskId = await AddUserAsync(db, transaction, Desk, demo.Desk.Name, demo.Desk.Culture, now, "ADMIN");
        foreach (var (member, number) in demo.Members.Select((m, i) => (m, i + 1)))
        {
            var id = await AddUserAsync(db, transaction, DemoAccounts.ExampleEmail($"{number}"), member.Name, member.Culture,
                now.AddDays(-100 + number), "MEMBER", member.InnerCircle ? "INNERCIRCLE" : null);
            await db.ExecuteAsync(
                "INSERT INTO user_profiles (user_id, city, email_updates, show_to_members) VALUES (@id, @City, 0, 1)",
                new { id, member.City }, transaction);
            await db.ExecuteAsync("""
                INSERT INTO bookings (experience_id, user_id, status, note, requested_at, waitlisted_at, decided_at)
                SELECT e.id, @id, @Status, @Note, @At, IF(@Status = 'waitlisted', @At, NULL), IF(@Status = 'requested', NULL, @At)
                FROM experiences e WHERE e.slug = @Experience;

                INSERT INTO audit_log (actor_id, action, member_id, experience_id, created_at)
                SELECT @deskId, CONCAT('booking_', @Status), @id, e.id, @At
                FROM experiences e WHERE e.slug = @Experience AND @Status <> 'requested';
                """, member.Bookings.Select(b => new { id, deskId, b.Status, b.Note, b.Experience, At = now.AddDays(-b.DaysAgo) }), transaction);
            await db.ExecuteAsync("""
                INSERT INTO memorabilia_requests (item_id, user_id, created_at) SELECT id, @id, @At FROM memorabilia WHERE slug = @Item
                """, new { id, member.Item, At = now.AddDays(-number) }, transaction);
        }

        await db.ExecuteAsync("""
            INSERT INTO contact_requests (name, email, topic, message, culture, status, created_at, is_demo)
            VALUES (@Name, @Email, @Topic, @Message, @Culture, @Status, @At, 1)
            """, demo.Contact.Select((c, i) => new
        {
            c.Name, c.Topic, c.Message, c.Culture, Email = DemoAccounts.ExampleEmail($"contact-{i + 1}"),
            Status = c.Handled ? "handled" : "new", At = now.AddDays(-c.DaysAgo),
        }), transaction);
        await db.ExecuteAsync("""
            INSERT INTO partner_requests (company, name, email, category, message, culture, created_at, is_demo)
            VALUES (@Company, @Name, @Email, @Category, @Message, @Culture, @At, 1)
            """, demo.Partners.Select((p, i) => new
        {
            p.Company, p.Name, p.Category, p.Message, p.Culture, Email = DemoAccounts.ExampleEmail($"partner-{i + 1}"),
            At = now.AddDays(-p.DaysAgo),
        }), transaction);
    }

    /// <summary>No password, so the account cannot be signed in to.</summary>
    private static async Task<string> AddUserAsync(
        DbConnection db, DbTransaction transaction, string email, string name, string culture, DateTime createdAt, params string?[] roles)
    {
        var id = Guid.NewGuid().ToString();
        await db.ExecuteAsync("""
            INSERT INTO users (id, email, normalized_email, email_confirmed, security_stamp, concurrency_stamp,
                display_name, preferred_culture, created_at, is_demo)
            VALUES (@id, @email, UPPER(@email), 1, REPLACE(UUID(), '-', ''), REPLACE(UUID(), '-', ''), @name, @culture, @createdAt, 1);
            INSERT INTO user_roles (user_id, role_id) SELECT @id, id FROM roles WHERE normalized_name IN @roles;
            """, new { id, email, name, culture, createdAt, roles = roles.OfType<string>() }, transaction);
        return id;
    }
}
