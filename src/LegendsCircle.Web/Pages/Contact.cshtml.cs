using System.ComponentModel.DataAnnotations;
using LegendsCircle.Core.Contact;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace LegendsCircle.Web.Pages;

[EnableRateLimiting(RateLimits.Forms)]
public class ContactModel(IContactRequestRepository requests, AdminNotifier notifier, ILogger<ContactModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty]
    public string? Website { get; set; }

    [TempData]
    public bool Sent { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(Website))
        {
            Sent = true;
            return RedirectToPage();
        }

        if (!ContactTopics.All.Contains(Input.Topic))
        {
            Input.Topic = ContactTopics.General;
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var request = new ContactRequest(
            Input.Name.Trim(), Input.Email.Trim(), Input.Topic, Input.Message.Trim(), this.CurrentCulture());
        var id = await requests.AddAsync(request, cancellationToken);
        logger.ContactReceived(id);
        await notifier.SendAsync($"Contact request #{id}: {request.Topic}",
            $"From: {request.Name} <{request.Email}>\nTopic: {request.Topic}\n\n{request.Message}", cancellationToken);

        Sent = true;
        return RedirectToPage();
    }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(100, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Name")]
        public string Name { get; set; } = "";

        [Required(ErrorMessage = "Validation.Required")]
        [EmailAddress(ErrorMessage = "Validation.Email")]
        [StringLength(256, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Email")]
        public string Email { get; set; } = "";

        [Display(Name = "Field.Topic")]
        public string Topic { get; set; } = ContactTopics.General;

        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(4000, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Message")]
        public string Message { get; set; } = "";
    }
}
