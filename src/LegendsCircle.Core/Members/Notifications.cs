namespace LegendsCircle.Core.Members;

public static class NotificationKinds
{
    public const string BookingApproved = "booking_approved";
    public const string BookingWaitlisted = "booking_waitlisted";
    public const string BookingDeclined = "booking_declined";
    public const string BookingPromoted = "booking_promoted";
    public const string InnerCircleGranted = "inner_circle_granted";
    public const string InnerCircleRemoved = "inner_circle_removed";

    public const string DonationPaid = "donation_paid";

    public static readonly IReadOnlyList<string> All =
        [BookingApproved, BookingWaitlisted, BookingDeclined, BookingPromoted, InnerCircleGranted, InnerCircleRemoved, DonationPaid];
}

public enum NotificationFilter { All, Unread, Important }

public sealed class Notification
{
    public int Id { get; init; }
    public string Kind { get; init; } = "";
    public bool IsImportant { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ReadAt { get; init; }
    public string? ExperienceSlug { get; init; }
    public string? ExperienceTitle { get; init; }
}

public interface INotifications
{
    /// <summary>Latest first.</summary>
    Task<IReadOnlyList<Notification>> ListAsync(
        string userId, NotificationFilter filter, string culture, CancellationToken cancellationToken = default);

    Task<int> UnreadCountAsync(string userId, CancellationToken cancellationToken = default);

    /// <param name="id">One notification, or null for all of them.</param>
    Task MarkReadAsync(string userId, int? id, CancellationToken cancellationToken = default);

    Task AddAsync(string userId, string kind, bool isImportant, CancellationToken cancellationToken = default);
}
