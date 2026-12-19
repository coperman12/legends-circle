using System.Net;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Donations;
using Microsoft.Extensions.Localization;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>Builds the transactional emails in the current UI culture.</summary>
public sealed class EmailTemplates(IStringLocalizer<SharedResource> t)
{
    public (string Subject, string Html, string Text) ConfirmEmail(string name, string link) =>
        Build(t["Email.Confirm.Subject"], t["Email.Greeting", name], t["Email.Confirm.Body"], t["Email.Confirm.Button"], link);

    public (string Subject, string Html, string Text) AlreadyRegistered(string name, string loginLink) =>
        Build(t["Email.Exists.Subject"], t["Email.Greeting", name], t["Email.Exists.Body"], t["Email.Exists.Button"], loginLink);

    public (string Subject, string Html, string Text) ResetPassword(string name, string link) =>
        Build(t["Email.Reset.Subject"], t["Email.Greeting", name], t["Email.Reset.Body"], t["Email.Reset.Button"], link);

    /// <param name="outcome">approved, promoted, waitlisted or declined</param>
    public (string Subject, string Html, string Text) BookingUpdate(string outcome, string name, ExperienceCard experience, string link) =>
        Build(t[$"Email.Booking.{outcome}.Subject", experience.Title], t["Email.Greeting", name],
            t[$"Email.Booking.{outcome}.Body", experience.Title, experience.StartsAtLocal?.ToString("d MMMM yyyy, HH:mm") ?? "", experience.City],
            t["Email.Booking.Button"], link);

    public (string Subject, string Html, string Text) DonationReceipt(Donation donation, string link) =>
        Build(t["Email.Donation.Subject", donation.Number],
            donation.DonorName is { } name ? t["Email.Greeting", name] : t["Email.GreetingPlain"],
            t["Email.Donation.Body", donation.Amount, donation.PaidAt!.Value.ToString("d MMMM yyyy"), donation.Number],
            t["Email.Donation.Button"], link);

    private (string, string, string) Build(string subject, string greeting, string body, string button, string link)
    {
        var dir = System.Globalization.CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? "rtl" : "ltr";
        var footer = t["Email.Footer"].Value;
        Func<string, string> e = value => WebUtility.HtmlEncode(value);
        var html = $"""
            <!DOCTYPE html>
            <html dir="{dir}">
            <body style="margin:0;background:#f7f5ef;font-family:Arial,Helvetica,sans-serif;color:#14201b">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="padding:32px 12px">
                <tr><td align="center">
                  <table role="presentation" width="560" cellpadding="0" cellspacing="0" style="max-width:560px;background:#fcfbf8;border:1px solid #ddd6c4;border-radius:12px">
                    <tr><td style="background:#0f3d2e;color:#c9a227;padding:20px 28px;font-family:Georgia,serif;font-size:20px;border-radius:12px 12px 0 0">The Legends Circle</td></tr>
                    <tr><td style="padding:28px;font-size:15px;line-height:1.6">
                      <p style="margin:0 0 16px">{e(greeting)}</p>
                      <p style="margin:0 0 24px">{e(body)}</p>
                      <p style="margin:0 0 24px"><a href="{e(link)}" style="display:inline-block;background:#c9a227;color:#082119;padding:12px 24px;border-radius:999px;text-decoration:none;font-weight:bold">{e(button)}</a></p>
                      <p style="margin:0;font-size:12px;color:#5f6d66;word-break:break-all">{e(link)}</p>
                    </td></tr>
                    <tr><td style="padding:16px 28px;font-size:12px;color:#5f6d66;border-top:1px solid #ddd6c4">{e(footer)}</td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
        var text = $"{greeting}\n\n{body}\n\n{link}\n\n--\n{footer}";
        return (subject, html, text);
    }
}
