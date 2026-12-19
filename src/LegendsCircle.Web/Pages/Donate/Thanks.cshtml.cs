using LegendsCircle.Core.Donations;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Donate;

/// <summary>
/// Where Stripe sends the donor back. The webhook may not have arrived yet, or may not be set up at all on a
/// developer's machine, so a donation that is still pending is checked with Stripe here.
/// The address holds the session id, which cannot be guessed, and the page shows no personal details.
/// </summary>
public class ThanksModel(IDonations donations, IPaymentGateway gateway, DonationDesk desk, ILogger<ThanksModel> logger) : PageModel
{
    public Donation Donation { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = "session_id")] string? sessionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(sessionId) || await donations.FindBySessionAsync(sessionId, cancellationToken) is not { } donation)
        {
            return NotFound();
        }

        if (donation.Status == DonationStatuses.Pending && gateway.IsConfigured)
        {
            try
            {
                var payment = await gateway.FindCheckoutAsync(sessionId, cancellationToken);
                await desk.ConfirmAsync(payment, $"{Request.Scheme}://{Request.Host}", cancellationToken);
                donation = await donations.FindBySessionAsync(sessionId, cancellationToken) ?? donation;
            }
            catch (PaymentGatewayException ex)
            {
                logger.LogError(ex, "Could not check donation {DonationId}", donation.PublicId);
            }
        }

        Donation = donation;
        return Page();
    }
}
