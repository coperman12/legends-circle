using LegendsCircle.Core.Demo;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace LegendsCircle.Web.Pages.Account;

/// <summary>
/// One click, one new account, so visitors do not change each other's profile. It has no password and
/// is deleted overnight. A demo admin works with demo rows only, see <see cref="Core.Admin.DeskScope"/>.
/// </summary>
[EnableRateLimiting(RateLimits.Forms)]
public class DemoModel(
    UserManager<AppUser> users, SignInManager<AppUser> signIn, IDemoData demo,
    IOptions<SiteOptions> site, IStringLocalizer<SharedResource> t, ILogger<DemoModel> logger) : PageModel
{
    public IActionResult OnGet() => site.Value.DemoAccounts ? RedirectToPage("Login") : NotFound();

    public async Task<IActionResult> OnPostAsync(string? role, CancellationToken cancellationToken)
    {
        if (!site.Value.DemoAccounts)
        {
            return NotFound();
        }

        var asAdmin = role == "admin";
        var user = new AppUser
        {
            Email = DemoAccounts.NewVisitorEmail(),
            EmailConfirmed = true,
            IsDemo = true,
            DisplayName = t[asAdmin ? "Demo.AdminName" : "Demo.MemberName"],
            PreferredCulture = this.CurrentCulture(),
        };
        var created = await users.CreateAsync(user);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException($"Could not open a demo account: {created.Errors.FirstOrDefault()?.Code}");
        }

        await users.AddToRoleAsync(user, AppRole.Member);
        if (asAdmin)
        {
            await users.AddToRoleAsync(user, AppRole.Admin);
            await demo.RefreshExamplesAsync(cancellationToken);
        }
        else
        {
            await demo.FurnishMemberAsync(user.Id, cancellationToken);
        }

        logger.DemoEntered(asAdmin ? "admin" : "member", user.Id);
        await signIn.SignInAsync(user, isPersistent: false);
        return RedirectToPage(asAdmin ? "/Admin/Index" : "/Members/Index");
    }
}
