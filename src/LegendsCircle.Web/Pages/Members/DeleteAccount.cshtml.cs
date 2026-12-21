using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;

namespace LegendsCircle.Web.Pages.Members;

[EnableRateLimiting(RateLimits.Forms)]
public class DeleteAccountModel(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IAccountRemoval removal,
    BookingMailer mailer,
    IStringLocalizer<SharedResource> t,
    ILogger<DeleteAccountModel> logger) : PageModel
{
    [BindProperty]
    public string? Password { get; set; }

    [BindProperty]
    public bool Confirm { get; set; }

    /// <summary>Demo accounts have no password: the tick box is enough.</summary>
    public bool NeedsPassword { get; private set; }

    /// <summary>A real admin could lock everyone out of /admin. Demo admins may leave.</summary>
    public bool IsBlocked => User.IsAdmin() && !User.IsDemo();

    public async Task<IActionResult> OnGetAsync()
    {
        if (await users.GetUserAsync(User) is not { } member)
        {
            return Challenge();
        }

        NeedsPassword = await users.HasPasswordAsync(member);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (await users.GetUserAsync(User) is not { } member)
        {
            return Challenge();
        }

        NeedsPassword = await users.HasPasswordAsync(member);
        if (IsBlocked)
        {
            logger.AdminDeleteBlocked(member.Id);
            return Page();
        }

        if (!Confirm)
        {
            ModelState.AddModelError(nameof(Confirm), t["Delete.ConfirmRequired"]);
        }

        if (NeedsPassword && !await users.CheckPasswordAsync(member, Password ?? ""))
        {
            ModelState.AddModelError(nameof(Password), t["Delete.WrongPassword"]);
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var promoted = await removal.RemoveAsync(member.Id, cancellationToken);
        logger.AccountDeleted(member.Id, promoted.Count);
        foreach (var bookingId in promoted)
        {
            logger.BookingPromoted(bookingId);
            await mailer.SendAsync(bookingId, this, promoted: true, cancellationToken);
        }

        await signIn.SignOutAsync();
        return RedirectToPage("/Account/Deleted");
    }
}
