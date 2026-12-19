using LegendsCircle.Core.Donations;
using Microsoft.AspNetCore.Mvc;
using Stripe;
using Stripe.Checkout;

namespace LegendsCircle.Web.Infrastructure;

public static class StripeWebhook
{
    public const string Path = "/webhooks/stripe";
    private const int MaxBodyBytes = 256 * 1024;

    /// <summary>
    /// POST /webhooks/stripe. The signature proves the sender, so there is no antiforgery token. An error answer
    /// makes Stripe send the event again later, which is what we want when the database is down.
    /// </summary>
    public static void MapStripeWebhook(this IEndpointRouteBuilder app) =>
        app.MapPost(Path, async (
            HttpContext context, StripeOptions options, DonationDesk desk, IDonations donations, ILogger<StripeOptions> logger) =>
        {
            if (string.IsNullOrWhiteSpace(options.WebhookSecret))
            {
                return Results.NotFound();
            }

            if (context.Request.Headers["Stripe-Signature"].ToString() is not { Length: > 0 } signature)
            {
                return Results.BadRequest();
            }

            using var reader = new StreamReader(context.Request.Body);
            var json = await reader.ReadToEndAsync(context.RequestAborted);
            Event stripeEvent;
            try
            {
                stripeEvent = EventUtility.ConstructEvent(
                    json, signature, options.WebhookSecret, throwOnApiVersionMismatch: false);
            }
            catch (StripeException ex)
            {
                logger.LogWarning("Stripe webhook refused: {Reason}", ex.Message);
                return Results.BadRequest();
            }

            if (stripeEvent.Livemode || stripeEvent.Data.Object is not Session session)
            {
                return Results.Ok();
            }

            switch (stripeEvent.Type)
            {
                case EventTypes.CheckoutSessionCompleted:
                    await desk.ConfirmAsync(
                        StripeGateway.ToPayment(session), $"{context.Request.Scheme}://{context.Request.Host}", context.RequestAborted);
                    break;
                case EventTypes.CheckoutSessionExpired when session.ClientReferenceId is { } id:
                    await donations.CloseAsync(id, DonationStatuses.Expired, context.RequestAborted);
                    break;
            }

            return Results.Ok();
        }).WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes));
}
