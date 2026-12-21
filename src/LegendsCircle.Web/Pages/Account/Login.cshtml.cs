using System.ComponentModel.DataAnnotations;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;

namespace LegendsCircle.Web.Pages.Account;

[EnableRateLimiting(RateLimits.Forms)]
public class LoginModel(
    SignInManager<AppUser> signIn, UserManager<AppUser> users, IStringLocalizer<SharedResource> t, ILogger<LoginModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Reset { get; set; }

    public bool NotConfirmed { get; private set; }

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? RedirectToPage("/Members/Index") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await users.FindByEmailAsync(Input.Email.Trim());
        if (user is null)
        {
            logger.SignInUnknown();
            return Invalid();
        }

        if (!user.EmailConfirmed)
        {
            // Only someone who knows the password learns that the account is waiting for confirmation.
            // Wrong guesses count towards the lockout here too, as they do for confirmed accounts.
            if (await users.IsLockedOutAsync(user))
            {
                return LockedOut(user);
            }

            if (!await users.CheckPasswordAsync(user, Input.Password))
            {
                await users.AccessFailedAsync(user);
                logger.SignInFailed(user.Id, "wrong-password");
                return Invalid();
            }

            logger.SignInFailed(user.Id, "not-confirmed");
            NotConfirmed = true;
            return Page();
        }

        var result = await signIn.PasswordSignInAsync(user, Input.Password, Input.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return LockedOut(user);
        }

        if (!result.Succeeded)
        {
            logger.SignInFailed(user.Id, "wrong-password");
            return Invalid();
        }

        logger.SignedIn(user.Id);

        user.LastLoginAt = DateTime.UtcNow;
        await users.UpdateAsync(user);
        return Url.IsLocalUrl(ReturnUrl) ? LocalRedirect(ReturnUrl!) : RedirectToPage("/Members/Index");
    }

    private PageResult Invalid()
    {
        ModelState.AddModelError(string.Empty, t["Login.Invalid"]);
        return Page();
    }

    private PageResult LockedOut(AppUser user)
    {
        logger.LockedOut(user.Id);
        ModelState.AddModelError(string.Empty, t["Login.LockedOut"]);
        return Page();
    }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Validation.Required")]
        [EmailAddress(ErrorMessage = "Validation.Email")]
        [StringLength(256, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Email")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(128, ErrorMessage = "Validation.MaxLength")]
        [DataType(DataType.Password)]
        [Display(Name = "Field.Password")]
        public string Password { get; set; } = "";

        [Display(Name = "Field.RememberMe")]
        public bool RememberMe { get; set; }
    }
}
