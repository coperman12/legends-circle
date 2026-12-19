using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Members;

public class NotificationsModel(INotifications notifications) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Show { get; set; }

    public NotificationFilter Filter =>
        Enum.TryParse<NotificationFilter>(Show, ignoreCase: true, out var filter) && Enum.IsDefined(filter) ? filter : NotificationFilter.All;

    public IReadOnlyList<Notification> Items { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Items = await notifications.ListAsync(User.MemberId(), Filter, this.CurrentCulture(), cancellationToken);

    /// <param name="id">One notification, or nothing for all of them.</param>
    public async Task<IActionResult> OnPostAsync(int? id, CancellationToken cancellationToken)
    {
        await notifications.MarkReadAsync(User.MemberId(), id, cancellationToken);
        return RedirectToPage(new { Show });
    }
}
