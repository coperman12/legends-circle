using LegendsCircle.Core.Admin;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Admin;

public class IndexModel(IAdminDesk desk) : PageModel
{
    public DeskCounts Counts { get; private set; } = new();
    public IReadOnlyList<AuditEntry> Latest { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Counts = await desk.CountsAsync(User.DeskScope(), cancellationToken);
        Latest = await desk.AuditAsync(this.CurrentCulture(), User.DeskScope(), take: 10, cancellationToken);
    }
}
