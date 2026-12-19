using System.Net;
using LegendsCircle.Core.Email;
using Microsoft.Extensions.Options;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>Tells the team by email about something a visitor sent.</summary>
public sealed class AdminNotifier(IEmailSender email, IOptions<SiteOptions> site, ILogger<AdminNotifier> logger)
{
    public async Task SendAsync(string subject, string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(site.Value.AdminEmail))
        {
            return;
        }

        var html = $"<pre style=\"white-space:pre-wrap;font-family:inherit\">{WebUtility.HtmlEncode(text)}</pre>";
        try
        {
            await email.SendAsync(new EmailMessage(site.Value.AdminEmail, subject, html, text), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // What was sent is already stored; a mail problem must not lose it or fail the form.
            logger.LogError(ex, "Could not email the team: {Subject}", subject);
        }
    }
}
