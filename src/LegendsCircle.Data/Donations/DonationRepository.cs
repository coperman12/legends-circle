using System.Data;
using Dapper;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Donations;

namespace LegendsCircle.Data.Donations;

public sealed class DonationRepository(IDbConnectionFactory connections, TimeProvider clock) : IDonations
{
    private const string Select = """
        SELECT id AS Id, public_id AS PublicId, user_id AS UserId, donor_name AS DonorName, donor_email AS DonorEmail,
            amount_cents AS AmountCents, status AS Status, culture AS Culture, session_id AS SessionId,
            created_at AS CreatedAt, paid_at AS PaidAt
        FROM donations
        """;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<string> AddAsync(NewDonation donation, CancellationToken cancellationToken = default)
    {
        var publicId = Guid.NewGuid().ToString();
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO donations (public_id, user_id, donor_name, amount_cents, currency, culture, created_at)
            VALUES (@publicId, @UserId, @DonorName, @AmountCents, @Currency, @Culture, @Now)
            """, new
        {
            publicId, donation.UserId, donation.DonorName, donation.AmountCents, DonationRules.Currency, donation.Culture, Now,
        }, cancellationToken: cancellationToken));
        return publicId;
    }

    public async Task SetSessionAsync(string publicId, string sessionId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition(
            "UPDATE donations SET session_id = @sessionId WHERE public_id = @publicId",
            new { publicId, sessionId }, cancellationToken: cancellationToken));
    }

    public async Task<DonationPaidResult> MarkPaidAsync(CheckoutPayment payment, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var result = await db.QuerySingleAsync<string>(new CommandDefinition("donation_paid", new
        {
            p_public_id = payment.DonationId, p_session_id = payment.SessionId, p_amount_cents = payment.AmountCents,
            p_currency = payment.Currency, p_payment_id = payment.PaymentId, p_email = payment.Email, p_now = Now,
        }, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
        return Enum.Parse<DonationPaidResult>(result.Replace("_", ""), ignoreCase: true);
    }

    public async Task CloseAsync(string publicId, string status, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition(
            "UPDATE donations SET status = @status WHERE public_id = @publicId AND status = 'pending'",
            new { publicId, status }, cancellationToken: cancellationToken));
    }

    public Task<Donation?> FindAsync(string publicId, CancellationToken cancellationToken = default) =>
        SingleAsync("WHERE public_id = @value", publicId, cancellationToken);

    public Task<Donation?> FindBySessionAsync(string sessionId, CancellationToken cancellationToken = default) =>
        SingleAsync("WHERE session_id = @value", sessionId, cancellationToken);

    public Task<IReadOnlyList<Donation>> ForMemberAsync(string userId, CancellationToken cancellationToken = default) =>
        ManyAsync("WHERE user_id = @value AND status = 'paid' ORDER BY paid_at DESC, id DESC LIMIT 200", userId, cancellationToken);

    public async Task<IReadOnlyList<Donation>> ListAsync(string status, DeskScope scope, CancellationToken cancellationToken = default)
    {
        if (scope == DeskScope.Everyone)
        {
            return await ManyAsync("WHERE status = @value ORDER BY created_at DESC, id DESC LIMIT 200", status, cancellationToken);
        }

        var rows = await ManyAsync("""
            WHERE status = @value AND user_id IN (SELECT id FROM users WHERE is_demo = 1) ORDER BY created_at DESC, id DESC LIMIT 200
            """, status, cancellationToken);
        foreach (var row in rows)
        {
            row.DonorEmail = null;
        }

        return rows;
    }

    public async Task<DonationTotals> TotalsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleAsync<DonationTotals>(new CommandDefinition("""
            SELECT COUNT(*) AS Count, CAST(COALESCE(SUM(amount_cents), 0) AS SIGNED) AS Cents FROM donations WHERE status = 'paid'
            """, cancellationToken: cancellationToken));
    }

    private async Task<Donation?> SingleAsync(string where, string value, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleOrDefaultAsync<Donation>(
            new CommandDefinition($"{Select} {where}", new { value }, cancellationToken: cancellationToken));
    }

    private async Task<IReadOnlyList<Donation>> ManyAsync(string where, string value, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<Donation>(
            new CommandDefinition($"{Select} {where}", new { value }, cancellationToken: cancellationToken))).AsList();
    }
}
