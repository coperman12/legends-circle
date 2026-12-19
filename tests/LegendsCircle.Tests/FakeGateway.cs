using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LegendsCircle.Core.Donations;

namespace LegendsCircle.Tests;

/// <summary>Stripe as the site sees it: a hosted page, a lookup, and signed webhooks.</summary>
public sealed class FakeGateway : IPaymentGateway
{
    public const string WebhookSecret = "whsec_only_for_tests";

    public ConcurrentDictionary<string, CheckoutRequest> Opened { get; } = new();
    public ConcurrentDictionary<string, CheckoutPayment> Paid { get; } = new();
    public bool IsConfigured { get; set; } = true;
    public bool IsDown { get; set; }

    public Task<CheckoutPage> OpenCheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        if (IsDown)
        {
            throw new PaymentGatewayException("Down", new HttpRequestException());
        }

        var session = "cs_test_" + Guid.NewGuid().ToString("N");
        Opened[session] = request;
        return Task.FromResult(new CheckoutPage(session, "https://checkout.stripe.test/" + session));
    }

    public Task<CheckoutPayment> FindCheckoutAsync(string sessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Paid.TryGetValue(sessionId, out var payment)
            ? payment
            : new CheckoutPayment(sessionId, Opened[sessionId].DonationId, false, Opened[sessionId].AmountCents, "eur", null, null));

    /// <summary>An event the way Stripe sends it.</summary>
    public static string Event(string type, string session, string donation, int cents, string email, bool live = false) => JsonSerializer.Serialize(new
    {
        id = "evt_" + Guid.NewGuid().ToString("N"), @object = "event", api_version = "2020-08-27", created = 1, livemode = live, type,
        data = new
        {
            @object = new
            {
                id = session, @object = "checkout.session", client_reference_id = donation, amount_total = cents, currency = "eur",
                payment_status = type == "checkout.session.completed" ? "paid" : "unpaid", payment_intent = "pi_test_1",
                customer_details = new { email },
            },
        },
    });

    public static StringContent Signed(string json, string secret = WebhookSecret, DateTimeOffset? at = null)
    {
        var time = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var signature = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{json}")));
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        content.Headers.TryAddWithoutValidation("Stripe-Signature", $"t={time},v1={signature}");
        return content;
    }
}
