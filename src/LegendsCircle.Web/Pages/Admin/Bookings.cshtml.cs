using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Admin;

public class BookingsModel(IBookings bookings, BookingMailer mailer, TimeProvider clock, ILogger<BookingsModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    public string Current => BookingStatuses.All.Contains(Status) ? Status! : BookingStatuses.Requested;
    public IReadOnlyList<BookingRow> Rows { get; private set; } = [];
    public DateTimeOffset Now { get; } = clock.GetUtcNow();

    /// <summary>The <see cref="BookingDecisionResult"/> of the last decision.</summary>
    [TempData]
    public string? Result { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Rows = await bookings.ListAsync(Current, this.CurrentCulture(), User.DeskScope(), cancellationToken);

    public async Task<IActionResult> OnPostAsync(int id, string decision, CancellationToken cancellationToken)
    {
        if (!BookingStatuses.Decisions.Contains(decision))
        {
            return BadRequest();
        }

        var result = await bookings.DecideAsync(id, decision, User.MemberId(), User.DeskScope(), cancellationToken);
        logger.BookingDecided(User.MemberId(), id, decision, result.ToString());
        if (result is BookingDecisionResult.Approved or BookingDecisionResult.Waitlisted or BookingDecisionResult.Declined)
        {
            await mailer.SendAsync(id, this, promoted: false, cancellationToken);
        }

        Result = result.ToString();
        return RedirectToPage(new { Status = Current });
    }
}
