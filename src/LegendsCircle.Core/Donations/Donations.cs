using System.Globalization;
using LegendsCircle.Core.Admin;

namespace LegendsCircle.Core.Donations;

public static class DonationRules
{
    public const string Currency = "eur";
    public const int MinEuros = 2;
    public const int MaxEuros = 1000;
    public static readonly IReadOnlyList<int> Presets = [10, 25, 50, 100];
}

public static class DonationStatuses
{
    public const string Pending = "pending";
    public const string Paid = "paid";
    public const string Expired = "expired";

    /// <summary>The checkout page could not be opened.</summary>
    public const string Failed = "failed";

    public static readonly IReadOnlyList<string> All = [Paid, Pending, Expired, Failed];
}

public static class Money
{
    /// <summary>€25 or €25.50, the same in both languages.</summary>
    public static string Euros(long cents) =>
        "€" + (cents / 100m).ToString(cents % 100 == 0 ? "#,0" : "#,0.00", CultureInfo.InvariantCulture);
}

public sealed record NewDonation(string? UserId, string? DonorName, int AmountCents, string Culture);

public sealed class Donation
{
    public int Id { get; init; }
    public string PublicId { get; init; } = "";
    public string? UserId { get; init; }
    public string? DonorName { get; init; }
    public string? DonorEmail { get; set; }
    public int AmountCents { get; init; }
    public string Status { get; init; } = "";
    public string Culture { get; init; } = "";
    public string? SessionId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? PaidAt { get; init; }

    public string Amount => Money.Euros(AmountCents);

    /// <summary>The number on the receipt.</summary>
    public string Number => $"LC-{Id:D6}";
}

public sealed class DonationTotals
{
    public int Count { get; init; }
    public long Cents { get; init; }
}

public enum DonationPaidResult { Paid, AlreadyPaid, Mismatch, Unknown }

public interface IDonations
{
    /// <returns>The public id.</returns>
    Task<string> AddAsync(NewDonation donation, CancellationToken cancellationToken = default);

    Task SetSessionAsync(string publicId, string sessionId, CancellationToken cancellationToken = default);

    /// <summary>Safe to call again for the same payment: only the first call returns Paid.</summary>
    Task<DonationPaidResult> MarkPaidAsync(CheckoutPayment payment, CancellationToken cancellationToken = default);

    /// <summary>Closes a donation that is still pending. A paid one is never changed.</summary>
    Task CloseAsync(string publicId, string status, CancellationToken cancellationToken = default);

    Task<Donation?> FindAsync(string publicId, CancellationToken cancellationToken = default);

    Task<Donation?> FindBySessionAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>Paid donations of one member, latest first.</summary>
    Task<IReadOnlyList<Donation>> ForMemberAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>For the admin list, latest first. The email a visitor typed on the payment page is left out for a demo admin.</summary>
    Task<IReadOnlyList<Donation>> ListAsync(string status, DeskScope scope, CancellationToken cancellationToken = default);

    /// <summary>Everything that was paid.</summary>
    Task<DonationTotals> TotalsAsync(CancellationToken cancellationToken = default);
}
