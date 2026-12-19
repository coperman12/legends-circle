using LegendsCircle.Core.Donations;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Members;

public class DonationsModel(IDonations donations) : PageModel
{
    public IReadOnlyList<Donation> Donations { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Donations = await donations.ForMemberAsync(User.MemberId(), cancellationToken);
}
