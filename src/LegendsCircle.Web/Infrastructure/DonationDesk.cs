using LegendsCircle.Core.Donations;
using LegendsCircle.Core.Email;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>What happens when Stripe says a donation was paid, whoever heard it first: the webhook or the thank-you page.</summary>
public sealed class DonationDesk(
    IDonations donations, IEmailSender sender, EmailTemplates templates, ILogger<DonationDesk> logger)
{
    /// <param name="siteUrl">Scheme and host, for the link in the receipt.</param>
    public async Task ConfirmAsync(CheckoutPayment payment, string siteUrl, CancellationToken cancellationToken)
    {
        if (!payment.IsPaid || payment.DonationId is null)
        {
            return;
        }

        var result = await donations.MarkPaidAsync(payment, cancellationToken);
        switch (result)
        {
            case DonationPaidResult.Paid:
                await SendReceiptAsync(payment.DonationId, siteUrl, cancellationToken);
                break;
            case DonationPaidResult.Mismatch:
                logger.LogError("Donation {DonationId}: the paid checkout {SessionId} does not match the record", payment.DonationId, payment.SessionId);
                break;
            case DonationPaidResult.Unknown:
                // Another environment can share the Stripe test account.
                logger.LogWarning("Paid checkout {SessionId} is not from this site", payment.SessionId);
                break;
        }
    }

    private async Task SendReceiptAsync(string publicId, string siteUrl, CancellationToken cancellationToken)
    {
        try
        {
            if (await donations.FindAsync(publicId, cancellationToken) is not { DonorEmail: { Length: > 0 } email } donation)
            {
                return;
            }

            using var scope = new CultureScope(donation.Culture);
            var link = $"{siteUrl}/donate/thanks?session_id={Uri.EscapeDataString(donation.SessionId!)}";
            var (subject, html, text) = templates.DonationReceipt(donation, link);
            await sender.SendAsync(new EmailMessage(email, subject, html, text), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The payment is already recorded. Failing here would make Stripe retry something that is done.
            logger.LogError(ex, "Could not email the receipt of donation {DonationId}", publicId);
        }
    }
}
