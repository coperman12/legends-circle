namespace LegendsCircle.Web.Infrastructure;

/// <summary>
/// The events the site writes on purpose, one id each, so a search in Kibana can ask for exactly one of them
/// (event.code in ECS). Members appear by id only: no address, name, note or password ever goes into a log.
///   1xxx accounts   2xxx experiences   3xxx admin   4xxx contact   9xxx protection
/// </summary>
public static partial class LogEvents
{
    // Accounts
    [LoggerMessage(1001, LogLevel.Information, "Member {UserId} registered")]
    public static partial void Registered(this ILogger logger, string userId);

    [LoggerMessage(1002, LogLevel.Information, "A registration used an address that already has an account; the owner was emailed")]
    public static partial void RegisteredTwice(this ILogger logger);

    [LoggerMessage(1003, LogLevel.Information, "Member {UserId} confirmed the email address")]
    public static partial void EmailConfirmed(this ILogger logger, string userId);

    [LoggerMessage(1004, LogLevel.Warning, "A confirmation link was refused")]
    public static partial void ConfirmationRefused(this ILogger logger);

    [LoggerMessage(1010, LogLevel.Information, "Member {UserId} signed in")]
    public static partial void SignedIn(this ILogger logger, string userId);

    [LoggerMessage(1011, LogLevel.Warning, "A sign-in with an unknown address failed")]
    public static partial void SignInUnknown(this ILogger logger);

    /// <param name="reason">wrong-password or not-confirmed.</param>
    [LoggerMessage(1013, LogLevel.Warning, "A sign-in to member {UserId} failed: {Reason}")]
    public static partial void SignInFailed(this ILogger logger, string userId, string reason);

    [LoggerMessage(1012, LogLevel.Warning, "Member {UserId} is locked out after failed sign-ins")]
    public static partial void LockedOut(this ILogger logger, string userId);

    [LoggerMessage(1020, LogLevel.Information, "A password reset was asked for")]
    public static partial void PasswordResetAsked(this ILogger logger);

    [LoggerMessage(1021, LogLevel.Information, "Member {UserId} set a new password")]
    public static partial void PasswordReset(this ILogger logger, string userId);

    [LoggerMessage(1022, LogLevel.Warning, "A password reset was refused")]
    public static partial void PasswordResetRefused(this ILogger logger);

    [LoggerMessage(1030, LogLevel.Information, "Member {UserId} deleted the account; {Promoted} waiting request(s) moved up")]
    public static partial void AccountDeleted(this ILogger logger, string userId, int promoted);

    [LoggerMessage(1031, LogLevel.Warning, "Admin {UserId} tried to delete the account and was stopped")]
    public static partial void AdminDeleteBlocked(this ILogger logger, string userId);

    [LoggerMessage(1040, LogLevel.Information, "A visitor entered the demo as {Role}, account {UserId}")]
    public static partial void DemoEntered(this ILogger logger, string role, string userId);

    // Experiences
    [LoggerMessage(2001, LogLevel.Information, "Member {UserId} asked to join {Experience}: {Result}")]
    public static partial void BookingRequested(this ILogger logger, string userId, string experience, string result);

    [LoggerMessage(2002, LogLevel.Information, "Member {UserId} cancelled {Experience}: {Result}")]
    public static partial void BookingCancelled(this ILogger logger, string userId, string experience, string result);

    [LoggerMessage(2003, LogLevel.Information, "Booking {BookingId} moved up from the waiting list")]
    public static partial void BookingPromoted(this ILogger logger, int bookingId);

    // Admin
    [LoggerMessage(3001, LogLevel.Information, "Admin {UserId} decided booking {BookingId}: {Decision}, {Result}")]
    public static partial void BookingDecided(this ILogger logger, string userId, int bookingId, string decision, string result);

    [LoggerMessage(3002, LogLevel.Information, "Admin {UserId} {Change} the Inner Circle for member {MemberId}")]
    public static partial void InnerCircleChanged(this ILogger logger, string userId, string change, string memberId);

    // Contact
    [LoggerMessage(4001, LogLevel.Information, "Contact message {MessageId} received")]
    public static partial void ContactReceived(this ILogger logger, int messageId);

    // Protection
    [LoggerMessage(9001, LogLevel.Warning, "Too many form posts: {Method} {Path} was refused")]
    public static partial void RateLimited(this ILogger logger, string method, string path);
}
