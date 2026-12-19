using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Members;

public class ExperiencesModel(IBookings bookings, TimeProvider clock) : PageModel
{
    public IReadOnlyList<MemberBooking> Bookings { get; private set; } = [];
    public DateTimeOffset Now { get; } = clock.GetUtcNow();

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Bookings = await bookings.ForMemberAsync(User.MemberId(), this.CurrentCulture(), cancellationToken);
}
