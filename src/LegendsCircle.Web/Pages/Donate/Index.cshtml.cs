using System.ComponentModel.DataAnnotations;
using System.Globalization;
using LegendsCircle.Core.Donations;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;

namespace LegendsCircle.Web.Pages.Donate;

[EnableRateLimiting(RateLimits.Forms)]
public class IndexModel(
    IDonations donations, IPaymentGateway gateway, IStringLocalizer<SharedResource> t, ILogger<IndexModel> logger) : PageModel
{
    public const string Other = "other";

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty]
    public string? Website { get; set; }

    /// <summary>Back from the payment page without paying.</summary>
    [BindProperty(SupportsGet = true)]
    public bool Cancelled { get; set; }

    public bool IsOpen => gateway.IsConfigured;
    public DonationTotals Totals { get; private set; } = new();

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Totals = await donations.TotalsAsync(cancellationToken);

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!IsOpen || !string.IsNullOrEmpty(Website))
        {
            return RedirectToPage();
        }

        if (Euros() is not { } euros)
        {
            // Replaces the framework's own message for something like "12.5".
            ModelState["Input.Custom"]?.Errors.Clear();
            ModelState.AddModelError("Input.Custom", t["Donate.AmountError", DonationRules.MinEuros, DonationRules.MaxEuros]);
        }
        else if (ModelState.IsValid)
        {
            if (await OpenCheckoutAsync(euros * 100, cancellationToken) is { } url)
            {
                return Redirect(url);
            }

            ModelState.AddModelError(string.Empty, t["Donate.Unavailable"]);
        }

        Totals = await donations.TotalsAsync(cancellationToken);
        return Page();
    }

    /// <summary>The chosen amount, or null when it is not one we accept.</summary>
    private int? Euros()
    {
        var euros = Input.Choice == Other
            ? Input.Custom
            : DonationRules.Presets.Cast<int?>().FirstOrDefault(p => p!.Value.ToString(CultureInfo.InvariantCulture) == Input.Choice);
        return euros is >= DonationRules.MinEuros and <= DonationRules.MaxEuros ? euros : null;
    }

    private async Task<string?> OpenCheckoutAsync(int cents, CancellationToken cancellationToken)
    {
        var name = User.IsMember() ? User.DisplayName() : Input.Name?.Trim();
        var culture = this.CurrentCulture();
        var id = await donations.AddAsync(new NewDonation(
            User.IsMember() ? User.MemberId() : null, string.IsNullOrEmpty(name) ? null : name, cents, culture), cancellationToken);
        try
        {
            var checkout = await gateway.OpenCheckoutAsync(new CheckoutRequest(
                id, cents, t["Donate.Product"], User.IsMember() && !User.IsDemo() ? User.Identity!.Name : null, culture,
                // Not through the URL helper: it would encode the braces Stripe looks for.
                SuccessUrl: this.AbsolutePage("/Donate/Thanks") + "?session_id={CHECKOUT_SESSION_ID}",
                CancelUrl: this.AbsolutePage("/Donate/Index", new { cancelled = true })), cancellationToken);
            await donations.SetSessionAsync(id, checkout.SessionId, cancellationToken);
            return checkout.Url;
        }
        catch (PaymentGatewayException ex)
        {
            logger.LogError(ex, "Could not open a checkout for donation {DonationId}", id);
            await donations.CloseAsync(id, DonationStatuses.Failed, cancellationToken);
            return null;
        }
    }

    public sealed class InputModel
    {
        /// <summary>One of the preset amounts in euros, or "other".</summary>
        public string Choice { get; set; } = "25";

        public int? Custom { get; set; }

        [StringLength(100, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Name")]
        public string? Name { get; set; }
    }
}
