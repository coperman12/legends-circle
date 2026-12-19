namespace LegendsCircle.Core.Donations;

/// <param name="Description">What the payment page shows next to the amount.</param>
/// <param name="Email">Filled in for the donor when known.</param>
/// <param name="SuccessUrl">Where the donor returns after paying. {CHECKOUT_SESSION_ID} is replaced by the session id.</param>
public sealed record CheckoutRequest(
    string DonationId, int AmountCents, string Description, string? Email, string Culture, string SuccessUrl, string CancelUrl);

public sealed record CheckoutPage(string SessionId, string Url);

/// <summary>What the payment provider knows about a checkout.</summary>
public sealed record CheckoutPayment(
    string SessionId, string? DonationId, bool IsPaid, long AmountCents, string Currency, string? PaymentId, string? Email);

/// <summary>The payment provider's hosted payment page.</summary>
public interface IPaymentGateway
{
    bool IsConfigured { get; }

    Task<CheckoutPage> OpenCheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default);

    Task<CheckoutPayment> FindCheckoutAsync(string sessionId, CancellationToken cancellationToken = default);
}

/// <summary>The provider refused or could not be reached.</summary>
public sealed class PaymentGatewayException(string message, Exception inner) : Exception(message, inner);
