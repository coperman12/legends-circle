using LegendsCircle.Core.Admin;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Admin;

public class AuditModel(IAdminDesk desk) : PageModel
{
    public IReadOnlyList<AuditEntry> Entries { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Entries = await desk.AuditAsync(this.CurrentCulture(), User.DeskScope(), cancellationToken: cancellationToken);
}
