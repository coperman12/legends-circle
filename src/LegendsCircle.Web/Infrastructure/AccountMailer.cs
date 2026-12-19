using LegendsCircle.Core.Email;
using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>
/// Account emails. A failed send is logged and does not fail the request:
/// the member can ask for the email again.
/// </summary>
public sealed class AccountMailer(
    UserManager<AppUser> users, IEmailSender sender, EmailTemplates templates, ILogger<AccountMailer> logger)
{
    public async Task SendConfirmationAsync(AppUser user, PageModel page, CancellationToken cancellationToken)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var link = page.AbsolutePage("/Account/ConfirmEmail", new { userId = user.Id, code = Tokens.Encode(token) });
        await SendAsync(user.Email, templates.ConfirmEmail(user.DisplayName, link), cancellationToken);
    }

    public Task SendAlreadyRegisteredAsync(AppUser user, PageModel page, CancellationToken cancellationToken) =>
        SendAsync(user.Email, templates.AlreadyRegistered(user.DisplayName, page.AbsolutePage("/Account/Login")), cancellationToken);

    public async Task SendPasswordResetAsync(AppUser user, PageModel page, CancellationToken cancellationToken)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var link = page.AbsolutePage("/Account/ResetPassword", new { userId = user.Id, code = Tokens.Encode(token) });
        await SendAsync(user.Email, templates.ResetPassword(user.DisplayName, link), cancellationToken);
    }

    private async Task SendAsync(string to, (string Subject, string Html, string Text) email, CancellationToken cancellationToken)
    {
        try
        {
            await sender.SendAsync(new EmailMessage(to, email.Subject, email.Html, email.Text), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not send email '{Subject}'", email.Subject);
        }
    }
}
