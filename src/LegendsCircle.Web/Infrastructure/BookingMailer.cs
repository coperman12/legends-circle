using LegendsCircle.Core.Club;
using LegendsCircle.Core.Email;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>
/// Tells a member by email what happened to a request, in the member's language. The notification on the site
/// is already stored by then, so a failed email is logged and does not fail the request.
/// </summary>
public sealed class BookingMailer(
    IBookings bookings, IExperienceCatalog experiences, IEmailSender sender, EmailTemplates templates,
    TimeProvider clock, ILogger<BookingMailer> logger)
{
    /// <param name="promoted">The place came from the waiting list, not from an admin's decision.</param>
    public async Task SendAsync(int bookingId, PageModel page, bool promoted, CancellationToken cancellationToken)
    {
        try
        {
            if (await bookings.NoticeAsync(bookingId, cancellationToken) is not { EmailUpdates: true } notice)
            {
                return;
            }

            using var scope = new CultureScope(notice.Culture);
            if (await experiences.FindAsync(notice.Slug, notice.Culture, cancellationToken) is not { } experience)
            {
                return;
            }

            var link = page.AbsolutePage("/Experiences/Details", new { slug = experience.Slug });
            var email = templates.BookingUpdate(promoted ? "promoted" : notice.Status, notice.Name, experience, link);
            var calendar = notice.Status == BookingStatuses.Approved && experience.StartsAtUtc is not null
                ? new EmailAttachment($"{experience.Slug}.ics", CalendarFile.ContentType,
                    CalendarFile.Create(experience, link, clock.GetUtcNow()))
                : null;
            await sender.SendAsync(new EmailMessage(notice.Email, email.Subject, email.Html, email.Text, calendar), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not email the update of booking {BookingId}", bookingId);
        }
    }
}
