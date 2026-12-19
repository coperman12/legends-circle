using System.ComponentModel.DataAnnotations;
using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace LegendsCircle.Web.Pages.Partners;

[EnableRateLimiting(RateLimits.Forms)]
public class JoinModel(IPartnerCatalog partners, AdminNotifier notifier) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty]
    public string? Website { get; set; }

    [TempData]
    public bool PartnerRequestSent { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(Website))
        {
            PartnerRequestSent = true;
            return RedirectToPage();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Only a tampered form can send a category that is not on the list.
        if (!PartnerCategories.All.Contains(Input.Category))
        {
            return BadRequest();
        }

        var request = new PartnerRequest(Input.Company.Trim(), Input.Name.Trim(), Input.Email.Trim(),
            Input.Category, Input.Message.Trim(), this.CurrentCulture());
        var id = await partners.AddRequestAsync(request, cancellationToken);
        await notifier.SendAsync($"Partner request #{id}: {request.Company}",
            $"Company: {request.Company} ({request.Category})\nFrom: {request.Name} <{request.Email}>\n\n{request.Message}",
            cancellationToken);

        PartnerRequestSent = true;
        return RedirectToPage();
    }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(120, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Company")]
        public string Company { get; set; } = "";

        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(100, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Name")]
        public string Name { get; set; } = "";

        [Required(ErrorMessage = "Validation.Required")]
        [EmailAddress(ErrorMessage = "Validation.Email")]
        [StringLength(256, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Email")]
        public string Email { get; set; } = "";

        [Display(Name = "Field.Category")]
        public string Category { get; set; } = PartnerCategories.All[0];

        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(4000, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "PartnerForm.Offer")]
        public string Message { get; set; } = "";
    }
}
