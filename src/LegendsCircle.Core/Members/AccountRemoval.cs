namespace LegendsCircle.Core.Members;

/// <summary>A member deletes their own account.</summary>
public interface IAccountRemoval
{
    /// <summary>
    /// Gives up the member's open places first, so the waiting lists move on, then deletes the account with everything
    /// that belongs to it. Returns the bookings that got a place, so their members can be told.
    /// </summary>
    Task<IReadOnlyList<int>> RemoveAsync(string userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Accounts that the check after each deploy opens on the live site and deletes again.
/// The domain is reserved and can never receive mail.
/// </summary>
public static class CheckAccounts
{
    public const string EmailDomain = "@deploy-check.invalid";

    public static string NewEmail() => $"check-{Guid.NewGuid():N}{EmailDomain}";

    public static bool Is(string? email) => email?.EndsWith(EmailDomain, StringComparison.OrdinalIgnoreCase) == true;
}
