using LegendsCircle.Core.Admin;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Admin;

public class InboxModel(IAdminDesk desk) : PageModel
{
    /// <summary>Which list is open. A message on it moves to the other one when its button is pressed.</summary>
    [BindProperty(SupportsGet = true)]
    public bool Handled { get; set; }

    public IReadOnlyList<InboxMessage> Messages { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Messages = await desk.InboxAsync(Handled, this.CurrentCulture(), User.DeskScope(), cancellationToken);

    public async Task<IActionResult> OnPostAsync(string source, int id, CancellationToken cancellationToken)
    {
        await desk.SetHandledAsync(source, id, !Handled, User.MemberId(), User.DeskScope(), cancellationToken);
        return RedirectToPage(Handled ? new { Handled } : null);
    }
}
