using System.ComponentModel.DataAnnotations;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace LegendsCircle.Web.Pages.Account;

[EnableRateLimiting(RateLimits.Forms)]
public class RegisterModel(
    UserManager<AppUser> users, AccountMailer mailer, IOptions<SiteOptions> site, IStringLocalizer<SharedResource> t,
    ILogger<RegisterModel> logger) : PageModel
{
    public bool IsOpen => site.Value.RegistrationOpen;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty]
    public string? Website { get; set; }

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? RedirectToPage("/Members/Index") : Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!IsOpen)
        {
            return RedirectToPage();
        }

        if (!string.IsNullOrEmpty(Website))
        {
            return RedirectToPage("CheckEmail");
        }

        if (!Input.AcceptTerms)
        {
            ModelState.AddModelError("Input.AcceptTerms", t["Validation.AcceptTerms"]);
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = new AppUser
        {
            Email = Input.Email.Trim(),
            DisplayName = Input.DisplayName.Trim(),
            PreferredCulture = this.CurrentCulture(),
        };

        // Password rules first, so the answer is the same whether or not the address is taken.
        foreach (var validator in users.PasswordValidators)
        {
            var check = await validator.ValidateAsync(users, user, Input.Password);
            foreach (var error in check.Errors)
            {
                ModelState.AddModelError("Input.Password", error.Description);
            }
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // A taken address gets an email, not an on-screen error: the form must not reveal who is a member.
        var existing = await users.FindByEmailAsync(user.Email);
        if (existing is not null)
        {
            await mailer.SendAlreadyRegisteredAsync(existing, this, cancellationToken);
            logger.RegisteredTwice();
            return RedirectToPage("CheckEmail");
        }

        var result = await users.CreateAsync(user, Input.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return Page();
        }

        await users.AddToRoleAsync(user, AppRole.Member);
        logger.Registered(user.Id);
        await mailer.SendConfirmationAsync(user, this, cancellationToken);
        return RedirectToPage("CheckEmail");
    }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(100, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Name")]
        public string DisplayName { get; set; } = "";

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

        [Display(Name = "Field.AcceptTerms")]
        public bool AcceptTerms { get; set; }
    }
}
