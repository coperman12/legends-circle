using LegendsCircle.Core.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace LegendsCircle.Web.Infrastructure;

public sealed class SmtpOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool UseStartTls { get; set; } = true;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "no-reply@legends.copermans.tech";
    public string FromName { get; set; } = "The Legends Circle";
}

/// <summary>Sends through any SMTP server. Locally that is Mailpit, which catches every message.</summary>
public sealed class SmtpEmailSender(SmtpOptions options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        // .invalid is reserved and never receives mail: demo and deploy-check accounts live there.
        if (message.To.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogDebug("Email '{Subject}' not sent: the address is on a reserved domain", message.Subject);
            return;
        }

        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(options.FromName, options.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        var body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody };
        if (message.Attachment is { } file)
        {
            body.Attachments.Add(file.FileName, file.Content, ContentType.Parse(file.ContentType));
        }

        mime.Body = body.ToMessageBody();

        using var client = new SmtpClient();
        var security = options.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
        await client.ConnectAsync(options.Host!, options.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(options.User))
        {
            await client.AuthenticateAsync(options.User, options.Password ?? "", cancellationToken);
        }

        await client.SendAsync(new SendRequest(mime), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
        logger.LogInformation("Email '{Subject}' sent", message.Subject);
    }
}

/// <summary>Used when no SMTP server is configured: the message is written to the log instead.</summary>
public sealed class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("No SMTP server configured. Email '{Subject}' to {To}:\n{Body}", message.Subject, message.To, message.TextBody);
        return Task.CompletedTask;
    }
}
