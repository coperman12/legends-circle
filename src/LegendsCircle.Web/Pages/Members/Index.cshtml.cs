using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Members;

public class IndexModel(UserManager<AppUser> users, SignInManager<AppUser> signIn) : PageModel
{
    public AppUser Member { get; private set; } = null!;

    public bool IsInnerCircle => User.IsInRole(AppRole.InnerCircle);

    public async Task<IActionResult> OnGetAsync()
    {
        // The cookie can outlive the account (the demo data is reset every night).
        var member = await users.GetUserAsync(User);
        if (member is null)
        {
            await signIn.SignOutAsync();
            return RedirectToPage("/Account/Login");
        }

        Member = member;
        return Page();
    }
}
