using System.ComponentModel.DataAnnotations;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace LegendsCircle.Web.Pages.Account;

[EnableRateLimiting(RateLimits.Forms)]
public class ForgotPasswordModel(UserManager<AppUser> users, AccountMailer mailer, ILogger<ForgotPasswordModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // The answer is the same whether or not the account exists, and so is the log.
        logger.PasswordResetAsked();
        var user = await users.FindByEmailAsync(Input.Email.Trim());
        if (user is { EmailConfirmed: true })
        {
            await mailer.SendPasswordResetAsync(user, this, cancellationToken);
        }

        return RedirectToPage("CheckEmail", new { reason = "reset" });
    }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Validation.Required")]
        [EmailAddress(ErrorMessage = "Validation.Email")]
        [StringLength(256, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Email")]
        public string Email { get; set; } = "";
    }
}
