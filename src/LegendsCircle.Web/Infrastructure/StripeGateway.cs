using LegendsCircle.Core.Donations;
using Stripe;
using Stripe.Checkout;

namespace LegendsCircle.Web.Infrastructure;

public sealed class StripeOptions
{
    /// <summary>A test key: sk_test_... or a restricted rk_test_... Empty: the donation form is closed.</summary>
    public string? SecretKey { get; set; }

    /// <summary>whsec_... of the webhook endpoint. Empty: the endpoint is closed, and the thank-you page asks Stripe instead.</summary>
    public string? WebhookSecret { get; set; }

    /// <summary>This site must never take real money, so a live key stops it from starting.</summary>
    public void RequireTestMode()
    {
        if (!string.IsNullOrWhiteSpace(SecretKey)
            && !SecretKey.StartsWith("sk_test_", StringComparison.Ordinal)
            && !SecretKey.StartsWith("rk_test_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Stripe:SecretKey must be a test mode key (sk_test_ or rk_test_).");
        }
    }
}

/// <summary>Stripe Checkout: the card is typed on Stripe's page, never on this site.</summary>
public sealed class StripeGateway(StripeOptions options, HttpClient http) : IPaymentGateway
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.SecretKey);

    public async Task<CheckoutPage> OpenCheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        var session = await CallAsync(sessions => sessions.CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            SubmitType = "donate",
            // Cards settle at once, so there is no "paid later" state to follow up.
            AllowedPaymentMethodTypes = ["card"],
            // The donor pays the amount on record, in euros. donation_paid refuses anything else.
            AdaptivePricing = new SessionAdaptivePricingOptions { Enabled = false },
            ClientReferenceId = request.DonationId,
            CustomerEmail = request.Email,
            Locale = request.Culture,
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = DonationRules.Currency,
                        UnitAmount = request.AmountCents,
                        ProductData = new SessionLineItemPriceDataProductDataOptions { Name = request.Description },
                    },
                },
            ],
        }, new RequestOptions { IdempotencyKey = request.DonationId }, cancellationToken));
        return new CheckoutPage(session.Id, session.Url);
    }

    public async Task<CheckoutPayment> FindCheckoutAsync(string sessionId, CancellationToken cancellationToken = default) =>
        ToPayment(await CallAsync(sessions => sessions.GetAsync(sessionId, cancellationToken: cancellationToken)));

    public static CheckoutPayment ToPayment(Session session) => new(
        session.Id, session.ClientReferenceId, session.PaymentStatus == "paid", session.AmountTotal ?? 0,
        session.Currency ?? "", session.PaymentIntentId, session.CustomerDetails?.Email ?? session.CustomerEmail);

    private async Task<Session> CallAsync(Func<SessionService, Task<Session>> call)
    {
        try
        {
            return await call(new SessionService(new StripeClient(options.SecretKey, httpClient: new SystemNetHttpClient(http))));
        }
        catch (Exception ex) when (ex is StripeException or HttpRequestException)
        {
            throw new PaymentGatewayException("Stripe refused the call or could not be reached.", ex);
        }
    }
}
