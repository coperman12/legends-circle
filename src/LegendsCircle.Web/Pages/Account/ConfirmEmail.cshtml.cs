using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Account;

public class ConfirmEmailModel(UserManager<AppUser> users, ILogger<ConfirmEmailModel> logger) : PageModel
{
    public bool Succeeded { get; private set; }

    public async Task OnGetAsync(string? userId, string? code)
    {
        var token = Tokens.Decode(code);
        var user = string.IsNullOrEmpty(userId) ? null : await users.FindByIdAsync(userId);
        if (user is null || token is null)
        {
            logger.ConfirmationRefused();
            return;
        }

        // Opening the link twice, or a mail scanner opening it first, is not an error.
        Succeeded = (await users.ConfirmEmailAsync(user, token)).Succeeded;
        if (Succeeded)
        {
            logger.EmailConfirmed(user.Id);
        }
        else
        {
            logger.ConfirmationRefused();
        }
    }
}
