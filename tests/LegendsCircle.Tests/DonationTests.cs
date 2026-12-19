using System.Net;
using System.Web;
using LegendsCircle.Core.Donations;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LegendsCircle.Tests;

public class DonationTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private static string NewEmail() => $"donor-{Guid.NewGuid():N}@legends.test";

    private static Dictionary<string, string> Form(string choice, string custom = "", string name = "") =>
        new() { ["Input.Choice"] = choice, ["Input.Custom"] = custom, ["Input.Name"] = name };

    /// <summary>Sends the form and returns the session the donor was sent to pay.</summary>
    private async Task<string> StartAsync(HttpClient browser, string choice = "25", string custom = "", string name = "")
    {
        var response = await browser.PostFormAsync("/donate", Form(choice, custom, name));
        Assert.StartsWith("https://checkout.stripe.test/", response.Headers.Location?.OriginalString);
        return response.Headers.Location!.Segments[^1];
    }

    private Task<HttpResponseMessage> SendEventAsync(string type, string session, string email, int? cents = null, bool live = false)
    {
        var request = site.Gateway.Opened[session];
        return site.Browser().PostAsync(StripeWebhook.Path,
            FakeGateway.Signed(FakeGateway.Event(type, session, request.DonationId, cents ?? request.AmountCents, email, live)));
    }

    private Task<string?> StatusAsync(string session) =>
        site.ScalarAsync<string>("SELECT status FROM donations WHERE session_id = @session", new { session });

    [Fact]
    public async Task A_guest_donates_and_gets_one_receipt_however_often_stripe_says_so()
    {
        var email = NewEmail();
        var guest = site.Browser();
        var session = await StartAsync(guest, "50", name: "Gina Guest");
        var request = site.Gateway.Opened[session];
        Assert.Equal((5000, null), (request.AmountCents, request.Email));
        Assert.EndsWith("/donate/thanks?session_id={CHECKOUT_SESSION_ID}", request.SuccessUrl);
        Assert.Equal("pending", await StatusAsync(session));
        Assert.Contains("Waiting for the payment page", await guest.ReadAsync($"/donate/thanks?session_id={session}"));

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendEventAsync("checkout.session.completed", session, email)));

        Assert.All(answers, a => Assert.Equal(HttpStatusCode.OK, a.StatusCode));
        Assert.Equal("paid", await StatusAsync(session));
        var receipt = Assert.Single(site.Outbox, m => m.To == email);
        Assert.Contains("€50", receipt.TextBody);
        Assert.Contains("Gina Guest", receipt.TextBody);
        Assert.Contains("not charged", receipt.TextBody);
        var thanks = await guest.ReadAsync($"/donate/thanks?session_id={session}");
        Assert.Contains("Thank you", thanks);
        Assert.Contains("€50", thanks);
        Assert.DoesNotContain(email, thanks);
    }

    [Fact]
    public async Task The_thank_you_page_asks_stripe_when_the_webhook_has_not_arrived()
    {
        var email = await site.NewMemberAsync("מיה", "he");
        var member = await site.SignInAsync(email);
        await member.GetAsync("/culture/he");
        var session = await StartAsync(member, "other", "40");
        var request = site.Gateway.Opened[session];
        Assert.Equal((4000, email, "he"), (request.AmountCents, request.Email, request.Culture));
        site.Gateway.Paid[session] = new CheckoutPayment(session, request.DonationId, true, 4000, "eur", "pi_test_2", email);

        var thanks = await member.ReadAsync($"/donate/thanks?session_id={session}");
        await SendEventAsync("checkout.session.completed", session, email);

        Assert.Contains("תרומת הבדיקה התקבלה", thanks);
        Assert.StartsWith("קבלה LC-", Assert.Single(site.Outbox, m => m.To == email).Subject);
        Assert.Contains("€40", await member.ReadAsync("/members/donations"));
        Assert.Contains("תרומת הבדיקה שלכם התקבלה", await member.ReadAsync("/members/notifications"));
        Assert.Contains("מיה", await (await site.SignedInAsync(AppRole.Admin)).ReadAsync("/admin/donations"));
    }

    [Fact]
    public async Task Coming_back_to_the_site_does_not_make_a_donation_paid()
    {
        var session = await StartAsync(site.Browser());

        await site.Browser().GetAsync($"/donate/thanks?session_id={session}");

        Assert.Equal("pending", await StatusAsync(session));
    }

    [Fact]
    public async Task A_payment_that_does_not_match_the_record_is_not_accepted()
    {
        var email = NewEmail();
        var session = await StartAsync(site.Browser(), "100");

        await SendEventAsync("checkout.session.completed", session, email, cents: 100);

        Assert.Equal("pending", await StatusAsync(session));
        Assert.DoesNotContain(site.Outbox, m => m.To == email);
    }

    [Fact]
    public async Task Webhooks_need_a_fresh_signature_made_with_our_secret()
    {
        var session = await StartAsync(site.Browser());
        var json = FakeGateway.Event("checkout.session.completed", session, site.Gateway.Opened[session].DonationId, 2500, NewEmail());
        HttpContent[] forged =
        [
            new StringContent(json),
            FakeGateway.Signed(json, "whsec_someone_else"),
            FakeGateway.Signed(json, at: DateTimeOffset.UtcNow.AddHours(-1)),
        ];

        foreach (var content in forged)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await site.Browser().PostAsync(StripeWebhook.Path, content)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await SendEventAsync("checkout.session.completed", session, NewEmail(), live: true)).StatusCode);
        Assert.Equal("pending", await StatusAsync(session));
    }

    [Fact]
    public async Task An_abandoned_checkout_expires_but_a_paid_one_stays_paid()
    {
        var (abandoned, paid) = (await StartAsync(site.Browser()), await StartAsync(site.Browser()));
        await SendEventAsync("checkout.session.completed", paid, NewEmail());

        await SendEventAsync("checkout.session.expired", abandoned, NewEmail());
        await SendEventAsync("checkout.session.expired", paid, NewEmail());

        Assert.Equal(("expired", "paid"), (await StatusAsync(abandoned), await StatusAsync(paid)));
    }

    [Theory]
    [InlineData("other", "1")]
    [InlineData("other", "1001")]
    [InlineData("other", "")]
    [InlineData("other", "12.5")]
    [InlineData("other", "-50")]
    [InlineData("7", "")]
    [InlineData("", "50")]
    public async Task Amounts_outside_the_rules_do_not_reach_stripe(string choice, string custom)
    {
        var before = site.Gateway.Opened.Count;

        var response = await site.Browser().PostFormAsync("/donate", Form(choice, custom));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("between €2 and €1000", HttpUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(before, site.Gateway.Opened.Count);
    }

    [Fact]
    public async Task When_stripe_is_down_the_donor_stays_on_the_form()
    {
        site.Gateway.IsDown = true;
        try
        {
            var response = await site.Browser().PostFormAsync("/donate", Form("10", name: "Unlucky Uri"));

            Assert.Contains("could not be opened", await response.Content.ReadAsStringAsync());
            Assert.Equal("failed", await site.ScalarAsync<string>("SELECT status FROM donations WHERE donor_name = 'Unlucky Uri'"));
        }
        finally
        {
            site.Gateway.IsDown = false;
        }
    }

    [Fact]
    public async Task Without_a_key_the_form_is_closed()
    {
        site.Gateway.IsConfigured = false;
        try
        {
            var html = await site.Browser().ReadAsync("/donate");

            Assert.Contains("Donations are closed", html);
            Assert.DoesNotContain("Input.Choice", html);
        }
        finally
        {
            site.Gateway.IsConfigured = true;
        }
    }

    [Fact]
    public async Task Receipts_of_others_cannot_be_found_by_guessing()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await site.Browser().GetAsync("/donate/thanks")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await site.Browser().GetAsync("/donate/thanks?session_id=cs_test_nothing")).StatusCode);
    }
}

public class StripeGatewayTests
{
    private sealed class StripeStub(string answer, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? "" : HttpUtility.UrlDecode(await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(status) { Content = new StringContent(answer) };
        }
    }

    private static readonly StripeOptions Options = new() { SecretKey = "sk_test_stub" };

    [Fact]
    public async Task Checkout_is_opened_with_the_amount_the_language_and_our_reference()
    {
        var stub = new StripeStub("""{"id":"cs_test_1","object":"checkout.session","url":"https://checkout.stripe.com/c/pay/cs_test_1"}""");

        var page = await new StripeGateway(Options, new HttpClient(stub)).OpenCheckoutAsync(new CheckoutRequest(
            "ref-1", 2500, "Demo donation", "fan@legends.test", "he", "https://site.test/thanks?session_id={CHECKOUT_SESSION_ID}", "https://site.test/donate"));

        Assert.Equal(new CheckoutPage("cs_test_1", "https://checkout.stripe.com/c/pay/cs_test_1"), page);
        Assert.Equal("https://api.stripe.com/v1/checkout/sessions", stub.Request!.RequestUri!.ToString());
        Assert.Equal("ref-1", stub.Request.Headers.GetValues("Idempotency-Key").Single());
        Assert.All(
            (string[])
            [
                "mode=payment", "submit_type=donate", "client_reference_id=ref-1", "locale=he", "customer_email=fan@legends.test",
                "line_items[0][price_data][currency]=eur", "line_items[0][price_data][unit_amount]=2500", "line_items[0][quantity]=1",
                "success_url=https://site.test/thanks?session_id={CHECKOUT_SESSION_ID}", "adaptive_pricing[enabled]=false",
            ],
            field => Assert.Contains(field, stub.Body));
    }

    [Fact]
    public async Task Stripe_errors_become_our_own()
    {
        var stub = new StripeStub("""{"error":{"type":"invalid_request_error","message":"Invalid API Key"}}""", HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<PaymentGatewayException>(() => new StripeGateway(Options, new HttpClient(stub)).FindCheckoutAsync("cs_test_1"));
    }

    [Theory]
    [InlineData("sk_live_abc")]
    [InlineData("rk_live_abc")]
    [InlineData("pk_test_abc")]
    public void Only_test_mode_keys_are_accepted(string key)
    {
        Assert.Throws<InvalidOperationException>(() => new StripeOptions { SecretKey = key }.RequireTestMode());
        new StripeOptions { SecretKey = "sk_test_abc" }.RequireTestMode();
        new StripeOptions().RequireTestMode();
    }

    [Theory]
    [InlineData(2500, "€25")]
    [InlineData(2550, "€25.50")]
    [InlineData(123456700, "€1,234,567")]
    public void Amounts_read_the_same_in_every_language(long cents, string expected)
    {
        using var scope = new CultureScope("he");
        Assert.Equal(expected, Money.Euros(cents));
    }
}
