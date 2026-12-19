namespace LegendsCircle.Core.Demo;

public static class DemoAccounts
{
    /// <summary>A reserved domain that can never receive mail, so nothing is ever sent to a demo account.</summary>
    public const string EmailDomain = "@demo.invalid";

    public static string NewVisitorEmail() => $"visitor-{Guid.NewGuid():N}{EmailDomain}";

    public static string ExampleEmail(string name) => $"example-{name}{EmailDomain}";
}

public static class DemoRules
{
    /// <summary>The nightly clean-up, in UTC. After the backup at 02:30.</summary>
    public static readonly TimeOnly ResetAt = new(3, 0);

    /// <summary>A self-registered account is deleted after this many days without a sign-in.</summary>
    public const int KeepMembersDays = 30;

    /// <summary>A demo admin always finds at least this many requests to answer.</summary>
    public const int MinOpenRequests = 3;

    public static DateTime LastReset(DateTime utcNow)
    {
        var today = utcNow.Date + ResetAt.ToTimeSpan();
        return utcNow >= today ? today : today.AddDays(-1);
    }
}

/// <summary>The examples of data/demo.json, shown to whoever enters with a demo button.</summary>
public sealed record DemoSnapshot(
    DemoPerson Desk, IReadOnlyList<DemoMember> Members, IReadOnlyList<DemoContact> Contact, IReadOnlyList<DemoPartner> Partners);

public sealed record DemoPerson(string Name, string Culture);

public sealed record DemoMember(
    string Name, string Culture, string City, IReadOnlyList<DemoBooking> Bookings, bool InnerCircle = false, string? Item = null);

public sealed record DemoBooking(string Experience, string Status, int DaysAgo, string? Note = null);

public sealed record DemoContact(string Name, string Topic, string Culture, int DaysAgo, string Message, bool Handled = false);

public sealed record DemoPartner(string Company, string Name, string Category, string Culture, int DaysAgo, string Message);

public interface IDemoData
{
    /// <summary>True when the clean-up of the last night did not run, for example because the site was down.</summary>
    Task<bool> NeedsResetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every demo account with everything it did, and accounts nobody used for <see cref="DemoRules.KeepMembersDays"/> days.
    /// Then writes the examples again. Real admins and real messages are never touched.
    /// </summary>
    Task ResetAsync(CancellationToken cancellationToken = default);

    /// <summary>Gives a new demo member something to look at: bookings, notifications and a profile.</summary>
    Task FurnishMemberAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Writes the examples again when earlier demo admins already answered most of the requests.</summary>
    Task RefreshExamplesAsync(CancellationToken cancellationToken = default);
}
