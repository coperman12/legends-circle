using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Admin;

public class MembersModel(IAdminDesk desk, UserManager<AppUser> users, INotifications notifications, ILogger<MembersModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    public IReadOnlyList<MemberRow> Rows { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Rows = await desk.MembersAsync(Q, User.DeskScope(), cancellationToken);

    /// <summary>The member's open session picks the role up within a minute, see the validation interval in Program.cs.</summary>
    public async Task<IActionResult> OnPostAsync(string id, bool inner, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(id) is not { } member || (User.IsDemo() && !member.IsDemo))
        {
            return NotFound();
        }

        if (await users.IsInRoleAsync(member, AppRole.InnerCircle) != inner)
        {
            var result = inner
                ? await users.AddToRoleAsync(member, AppRole.InnerCircle)
                : await users.RemoveFromRoleAsync(member, AppRole.InnerCircle);
            if (result.Succeeded)
            {
                logger.InnerCircleChanged(User.MemberId(), inner ? "granted" : "removed", member.Id);
                await desk.RecordAsync(
                    inner ? AuditActions.InnerCircleGranted : AuditActions.InnerCircleRemoved, User.MemberId(), member.Id, cancellationToken);
                await notifications.AddAsync(
                    member.Id, inner ? NotificationKinds.InnerCircleGranted : NotificationKinds.InnerCircleRemoved, inner, cancellationToken);
            }
        }

        return RedirectToPage(new { Q });
    }
}
