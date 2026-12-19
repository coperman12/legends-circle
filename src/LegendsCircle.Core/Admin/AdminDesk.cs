namespace LegendsCircle.Core.Admin;

public static class AuditActions
{
    public const string InnerCircleGranted = "inner_circle_granted";
    public const string InnerCircleRemoved = "inner_circle_removed";
    public const string AdminGranted = "admin_granted";
    public const string MessageHandled = "message_handled";
    public const string MessageReopened = "message_reopened";

    public static readonly IReadOnlyList<string> All =
    [
        "booking_approved", "booking_waitlisted", "booking_declined", "booking_promoted",
        InnerCircleGranted, InnerCircleRemoved, AdminGranted, MessageHandled, MessageReopened,
    ];
}

/// <summary>Whose rows an admin works with. Every admin query asks for it, so no page can forget.</summary>
public enum DeskScope
{
    Everyone,

    /// <summary>Anyone can become a demo admin, so it must not reach what real visitors sent.</summary>
    DemoOnly,
}

public sealed class DeskCounts
{
    public int OpenRequests { get; init; }
    public int Waiting { get; init; }
    public int NewMessages { get; init; }
    public int Members { get; init; }
    public int InnerCircle { get; init; }
    public int Donations { get; init; }
}

public sealed class MemberRow
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";
    public DateTime CreatedAt { get; init; }
    public DateTime? LastLoginAt { get; init; }
    public bool IsInnerCircle { get; init; }
    public bool IsAdmin { get; init; }
    public int Approved { get; init; }
}

public static class MessageSources
{
    public const string Contact = "contact";
    public const string Partner = "partner";
    public const string Memorabilia = "memorabilia";

    public static readonly IReadOnlyList<string> All = [Contact, Partner, Memorabilia];
}

/// <summary>A contact message, a partner application or a question about an item, in one shape.</summary>
public sealed class InboxMessage
{
    public string Source { get; init; } = "";
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";

    /// <summary>Contact: the topic. Partner: the company. Memorabilia: the item.</summary>
    public string Subject { get; init; } = "";

    public string? Message { get; init; }
    public DateTime CreatedAt { get; init; }
}

public sealed class AuditEntry
{
    public string Action { get; init; } = "";
    public string? Actor { get; init; }
    public string? Member { get; init; }
    public string? Experience { get; init; }
    public string? Details { get; init; }
    public DateTime CreatedAt { get; init; }
}

public interface IAdminDesk
{
    const int PageSize = 100;

    Task<DeskCounts> CountsAsync(DeskScope scope, CancellationToken cancellationToken = default);

    /// <summary>Confirmed and unconfirmed accounts, newest first, <see cref="PageSize"/> at most.</summary>
    Task<IReadOnlyList<MemberRow>> MembersAsync(string? text, DeskScope scope, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InboxMessage>> InboxAsync(
        bool handled, string culture, DeskScope scope, CancellationToken cancellationToken = default);

    /// <returns>False when there is no such message or it already is in that state.</returns>
    Task<bool> SetHandledAsync(
        string source, int id, bool handled, string adminId, DeskScope scope, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditEntry>> AuditAsync(
        string culture, DeskScope scope, int take = PageSize, CancellationToken cancellationToken = default);

    Task RecordAsync(string action, string? actorId, string? memberId, CancellationToken cancellationToken = default);
}
