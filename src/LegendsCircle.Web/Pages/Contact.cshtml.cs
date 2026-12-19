using System.ComponentModel.DataAnnotations;
using LegendsCircle.Core.Contact;
using LegendsCircle.Core.Email;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace LegendsCircle.Web.Pages;

[EnableRateLimiting(RateLimits.Forms)]
public class ContactModel(
    IContactRequestRepository requests,
    IEmailSender email,
    IOptions<SiteOptions> site,
    ILogger<ContactModel> logger) : PageModel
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
        await NotifyAdminAsync(id, request, cancellationToken);

        Sent = true;
        return RedirectToPage();
    }

    private async Task NotifyAdminAsync(int id, ContactRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(site.Value.AdminEmail))
        {
            return;
        }

        var text = $"From: {request.Name} <{request.Email}>\nTopic: {request.Topic}\n\n{request.Message}";
        var html = $"<pre style=\"white-space:pre-wrap;font-family:inherit\">{System.Net.WebUtility.HtmlEncode(text)}</pre>";
        try
        {
            await email.SendAsync(
                new EmailMessage(site.Value.AdminEmail, $"Contact request #{id}: {request.Topic}", html, text), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The message is already stored; a mail problem must not lose it or fail the form.
            logger.LogError(ex, "Could not forward contact request {Id}", id);
        }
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
