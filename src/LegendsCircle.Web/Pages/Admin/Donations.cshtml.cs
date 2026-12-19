using LegendsCircle.Core.Donations;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Admin;

public class DonationsModel(IDonations donations) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    public string Current => DonationStatuses.All.Contains(Status) ? Status! : DonationStatuses.Paid;
    public IReadOnlyList<Donation> Rows { get; private set; } = [];
    public DonationTotals Totals { get; private set; } = new();

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Rows = await donations.ListAsync(Current, User.DeskScope(), cancellationToken);
        Totals = await donations.TotalsAsync(cancellationToken);
    }
}
