using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace LegendsCircle.Web.Pages.Experiences;

[EnableRateLimiting(RateLimits.Forms)]
public class DetailsModel(
    IExperienceCatalog catalog, IBookings bookings, AdminNotifier notifier, BookingMailer mailer, TimeProvider clock,
    ILogger<DetailsModel> logger) : PageModel
{
    public Experience Experience { get; private set; } = null!;

    /// <summary>Only for a member who may join.</summary>
    public BookingState? Booking { get; private set; }

    public string Culture { get; private set; } = "";
    public bool IsPast => Experience.IsPast(clock.GetUtcNow());
    public bool DetailsOpen => Experience.DetailsOpenTo(User.IsMember(), User.IsInnerCircle());
    public int PlacesLeft => Math.Max((Experience.Capacity ?? 0) - (Booking?.Approved ?? 0), 0);

    /// <summary>The same rule as booking_cancel, so the page does not offer what would be refused.</summary>
    public bool CanCancel => Booking!.Status != BookingStatuses.Approved
        || Experience.StartsAtUtc >= clock.GetUtcNow().UtcDateTime.AddHours(BookingRules.CancelNoticeHours);

    /// <summary>Text key of what the last action did.</summary>
    [TempData]
    public string? BookingMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(slug, cancellationToken))
        {
            return NotFound();
        }

        if (DetailsOpen && !IsPast && !Experience.IsComingSoon)
        {
            Booking = await bookings.StateAsync(Experience.Id, User.MemberId(), cancellationToken);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostJoinAsync(string slug, string? note, CancellationToken cancellationToken)
    {
        if (!User.IsMember())
        {
            return Challenge();
        }

        if (!await LoadAsync(slug, cancellationToken))
        {
            return NotFound();
        }

        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note?.Length > BookingRules.MaxNoteLength)
        {
            note = note[..BookingRules.MaxNoteLength];
        }

        var result = await bookings.RequestAsync(Experience.Id, User.MemberId(), note, cancellationToken);
        logger.BookingRequested(User.MemberId(), Experience.Slug, result.ToString());
        if (result == BookingRequestResult.Requested)
        {
            await notifier.SendAsync($"Participation request: {Experience.Slug}",
                $"{User.DisplayName()} <{User.Identity!.Name}> asked to join {Experience.Slug}.\n\n{note}\n\n{this.AbsolutePage("/Admin/Bookings")}",
                cancellationToken);
        }
        else if (result != BookingRequestResult.Exists)
        {
            BookingMessage = "Booking.Refused";
        }

        return RedirectToPage(null, null, new { slug }, "booking");
    }

    public async Task<IActionResult> OnPostCancelAsync(string slug, CancellationToken cancellationToken)
    {
        if (!User.IsMember())
        {
            return Challenge();
        }

        if (!await LoadAsync(slug, cancellationToken))
        {
            return NotFound();
        }

        var (result, promotedId) = await bookings.CancelAsync(Experience.Id, User.MemberId(), cancellationToken);
        logger.BookingCancelled(User.MemberId(), Experience.Slug, result.ToString());
        BookingMessage = result switch
        {
            BookingCancelResult.Cancelled => "Booking.CancelDone",
            BookingCancelResult.TooLate => "Booking.TooLate",
            _ => null,
        };
        if (promotedId is { } id)
        {
            logger.BookingPromoted(id);
            await mailer.SendAsync(id, this, promoted: true, cancellationToken);
        }

        return RedirectToPage(null, null, new { slug }, "booking");
    }

    private async Task<bool> LoadAsync(string slug, CancellationToken cancellationToken)
    {
        Culture = this.CurrentCulture();
        if (await catalog.FindAsync(slug, Culture, cancellationToken) is not { } experience)
        {
            return false;
        }

        Experience = experience;
        return true;
    }
}
