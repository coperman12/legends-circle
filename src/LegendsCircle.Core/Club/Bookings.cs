using LegendsCircle.Core.Admin;

namespace LegendsCircle.Core.Club;

public static class BookingStatuses
{
    public const string Requested = "requested";
    public const string Approved = "approved";
    public const string Waitlisted = "waitlisted";
    public const string Declined = "declined";
    public const string Cancelled = "cancelled";

    public static readonly IReadOnlyList<string> All = [Requested, Approved, Waitlisted, Declined, Cancelled];

    /// <summary>The ones an admin can choose.</summary>
    public static readonly IReadOnlyList<string> Decisions = [Approved, Waitlisted, Declined];
}

public static class BookingRules
{
    /// <summary>An approved place can be given up until this many hours before the start.</summary>
    public const int CancelNoticeHours = 48;

    public const int MaxNoteLength = 500;
}

public enum BookingRequestResult { Requested, Exists, Declined, Closed, NotAllowed, Unknown }

public enum BookingCancelResult { Cancelled, TooLate, Unchanged }

public enum BookingDecisionResult { Approved, Waitlisted, Declined, Full, Closed, Unchanged, Unknown }

/// <summary>An experience as one member sees it: places, their own request and who else is coming.</summary>
public sealed class BookingState
{
    public string? Status { get; init; }
    public int Approved { get; init; }

    /// <summary>Place in the queue, from 1. Only while waitlisted.</summary>
    public int? QueuePosition { get; init; }

    /// <summary>Approved members who chose to be visible to other members.</summary>
    public IReadOnlyList<string> Guests { get; set; } = [];

    public bool IsActive => Status is BookingStatuses.Requested or BookingStatuses.Approved or BookingStatuses.Waitlisted;
}

public sealed record MemberBooking(string Status, ExperienceCard Experience);

/// <summary>A row in the admin list.</summary>
public sealed class BookingRow
{
    public int Id { get; init; }
    public string Status { get; init; } = "";
    public string? Note { get; init; }
    public DateTime RequestedAt { get; init; }
    public string MemberName { get; init; } = "";
    public string MemberEmail { get; init; } = "";
    public bool IsInnerCircle { get; init; }
    public string ExperienceSlug { get; init; } = "";
    public string ExperienceTitle { get; init; } = "";
    public DateTime? StartsAtUtc { get; init; }
    public int? Capacity { get; init; }
    public int Approved { get; init; }

    public bool IsOpen(DateTimeOffset now) =>
        Status is BookingStatuses.Requested or BookingStatuses.Waitlisted && StartsAtUtc > now.UtcDateTime;
}

/// <summary>What an email about a booking needs, in the member's own language.</summary>
public sealed class BookingNotice
{
    public string Status { get; init; } = "";
    public string Email { get; init; } = "";
    public string Name { get; init; } = "";
    public string Culture { get; init; } = "";
    public bool EmailUpdates { get; init; }
    public string Slug { get; init; } = "";
}

public interface IBookings
{
    Task<BookingState> StateAsync(int experienceId, string userId, CancellationToken cancellationToken = default);

    /// <summary>The member's own requests, upcoming first. Cancelled ones are left out.</summary>
    Task<IReadOnlyList<MemberBooking>> ForMemberAsync(string userId, string culture, CancellationToken cancellationToken = default);

    Task<BookingRequestResult> RequestAsync(int experienceId, string userId, string? note, CancellationToken cancellationToken = default);

    /// <returns>The result, and the booking that moved up from the waiting list if there is one.</returns>
    Task<(BookingCancelResult Result, int? PromotedId)> CancelAsync(int experienceId, string userId, CancellationToken cancellationToken = default);

    Task<BookingDecisionResult> DecideAsync(
        int bookingId, string decision, string adminId, DeskScope scope, CancellationToken cancellationToken = default);

    /// <summary>For the admin list: open requests by age, the waiting list by place in the queue.</summary>
    Task<IReadOnlyList<BookingRow>> ListAsync(
        string status, string culture, DeskScope scope, CancellationToken cancellationToken = default);

    Task<BookingNotice?> NoticeAsync(int bookingId, CancellationToken cancellationToken = default);
}
