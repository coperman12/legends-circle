using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using LegendsCircle.Core.Donations;
using LegendsCircle.Core.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using MySqlConnector;
using Testcontainers.MySql;

namespace LegendsCircle.Tests;

/// <summary>The site over a real, throwaway MySQL. Emails are kept in memory.</summary>
public sealed class MySqlSiteFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MySqlContainer _mysql = new MySqlBuilder("mysql:8.4").Build();

    public ConcurrentQueue<EmailMessage> Outbox { get; } = new();

    /// <summary>Every log event the site wrote at its configured levels.</summary>
    public ConcurrentQueue<LogEvent> Logs { get; } = new();

    public async Task InitializeAsync() => await _mysql.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _mysql.DisposeAsync();
    }

    /// <summary>Stands in for Stripe.</summary>
    public FakeGateway Gateway { get; } = new();

    public EmailMessage LastEmailTo(string address) => Outbox.Last(m => m.To == address);

    public async Task<T?> ScalarAsync<T>(string sql, object? parameters = null)
    {
        // The same as the site: CHAR(36) ids are text.
        await using var db = new MySqlConnection(_mysql.GetConnectionString() + ";GuidFormat=None;AllowUserVariables=true");
        return await db.ExecuteScalarAsync<T>(sql, parameters);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:LegendsCircle", _mysql.GetConnectionString());
        builder.UseSetting("RateLimiting:FormPermitsPerMinute", "10000");
        builder.UseSetting("Site:AdminEmail", "admin@legends.test");
        builder.UseSetting("Stripe:SecretKey", "");
        builder.UseSetting("Stripe:WebhookSecret", FakeGateway.WebhookSecret);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(new OutboxSender(Outbox));
            services.AddSingleton<IPaymentGateway>(Gateway);
            services.AddSingleton<ILogEventSink>(new LogCollector(Logs));
            // Check the sign-in cookie on every request instead of once a minute.
            services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        });
    }

    private sealed class LogCollector(ConcurrentQueue<LogEvent> logs) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => logs.Enqueue(logEvent);
    }

    private sealed class OutboxSender(ConcurrentQueue<EmailMessage> outbox) : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            outbox.Enqueue(message);
            return Task.CompletedTask;
        }
    }
}

public partial class MembershipTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private const string Password = SiteBrowser.Password;

    private HttpClient Browser() => site.Browser();

    private static string NewEmail() => $"fan-{Guid.NewGuid():N}@legends.test";

    private static Task<HttpResponseMessage> PostAsync(HttpClient browser, string url, Dictionary<string, string> form) =>
        browser.PostFormAsync(url, form);

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient browser, string email, string password = Password) =>
        PostAsync(browser, "/account/register", new()
        {
            ["Input.DisplayName"] = "Dana Fan", ["Input.Email"] = email, ["Input.Password"] = password, ["Input.AcceptTerms"] = "true",
        });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient browser, string email, string password = Password, string query = "") =>
        PostAsync(browser, "/account/login" + query, new() { ["Input.Email"] = email, ["Input.Password"] = password });

    private string LinkIn(string email) => new Uri(Link().Match(site.LastEmailTo(email).TextBody).Value).PathAndQuery;

    private async Task<string> ConfirmedMemberAsync()
    {
        var email = NewEmail();
        var browser = Browser();
        await RegisterAsync(browser, email);
        await browser.GetAsync(LinkIn(email));
        return email;
    }

    [Fact]
    public async Task Register_confirm_sign_in_and_sign_out()
    {
        var email = NewEmail();
        var browser = Browser();

        var registered = await RegisterAsync(browser, email);
        Assert.Equal("/account/check-email", registered.Headers.Location?.OriginalString);

        var confirmed = await browser.GetStringAsync(LinkIn(email));
        Assert.Contains("You are in", confirmed);

        var login = await LoginAsync(browser, email);
        Assert.Equal("/members", login.Headers.Location?.OriginalString);

        var members = await browser.GetStringAsync("/members");
        Assert.Contains("Welcome, Dana Fan", members);
        Assert.Contains("New York Cosmos", await browser.GetStringAsync("/legends/pele"));
        Assert.Equal("Member", await site.ScalarAsync<string>(
            "SELECT r.name FROM roles r JOIN user_roles ur ON ur.role_id = r.id JOIN users u ON u.id = ur.user_id WHERE u.email = @email", new { email }));

        var token = SiteBrowser.TokenIn(members);
        await browser.PostAsync("/account/logout", new FormUrlEncodedContent([new("__RequestVerificationToken", token)]));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/members")).StatusCode);
    }

    [Fact]
    public async Task Members_area_needs_sign_in()
    {
        var response = await Browser().GetAsync("/members");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Unconfirmed_account_cannot_sign_in_and_is_only_revealed_to_the_password_holder()
    {
        var email = NewEmail();
        await RegisterAsync(Browser(), email);

        var right = await (await LoginAsync(Browser(), email)).Content.ReadAsStringAsync();
        var wrong = await (await LoginAsync(Browser(), email, "not the password")).Content.ReadAsStringAsync();

        Assert.Contains("not confirmed yet", right);
        Assert.DoesNotContain("not confirmed yet", wrong);
        Assert.Contains("incorrect", wrong);
    }

    [Fact]
    public async Task Registering_a_taken_address_looks_the_same_and_emails_the_owner()
    {
        var email = await ConfirmedMemberAsync();

        var response = await RegisterAsync(Browser(), email.ToUpperInvariant());

        Assert.Equal("/account/check-email", response.Headers.Location?.OriginalString);
        Assert.Equal("You already have an account", site.LastEmailTo(email).Subject);
        Assert.Equal(1, await site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE email = @email", new { email }));
    }

    [Fact]
    public async Task A_weak_password_gets_the_same_answer_for_new_and_taken_addresses()
    {
        var taken = await (await RegisterAsync(Browser(), await ConfirmedMemberAsync(), "short")).Content.ReadAsStringAsync();
        var free = await (await RegisterAsync(Browser(), NewEmail(), "short")).Content.ReadAsStringAsync();

        Assert.Contains("Use at least 10 characters", taken);
        Assert.Contains("Use at least 10 characters", free);
    }

    [Fact]
    public async Task Filled_honeypot_creates_nothing()
    {
        var email = NewEmail();

        var response = await PostAsync(Browser(), "/account/register", new()
        {
            ["Input.DisplayName"] = "Bot", ["Input.Email"] = email, ["Input.Password"] = Password,
            ["Input.AcceptTerms"] = "true", ["Website"] = "https://spam.example",
        });

        Assert.Equal("/account/check-email", response.Headers.Location?.OriginalString);
        Assert.Equal(0, await site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE email = @email", new { email }));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_and_a_reset_unlocks_it()
    {
        var email = await ConfirmedMemberAsync();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(Browser(), email, "wrong password");
        }

        var locked = await (await LoginAsync(Browser(), email)).Content.ReadAsStringAsync();
        Assert.Contains("Too many failed attempts", locked);

        var browser = Browser();
        await PostAsync(browser, "/account/forgot-password", new() { ["Input.Email"] = email });
        var link = LinkIn(email);
        var query = System.Web.HttpUtility.ParseQueryString(link[link.IndexOf('?')..]);
        Dictionary<string, string> Form() => new()
        {
            ["UserId"] = query["userId"]!, ["Code"] = query["code"]!, ["Input.Password"] = "a brand new password",
        };
        var reset = await PostAsync(browser, link, Form());
        Assert.Equal("/account/login?reset=done", reset.Headers.Location?.OriginalString);
        Assert.Equal("/members", (await LoginAsync(browser, email, "a brand new password")).Headers.Location?.OriginalString);

        // The link works once.
        var again = await PostAsync(Browser(), link, Form());
        Assert.Contains("invalid or has expired", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Forgot_password_does_not_reveal_unknown_addresses()
    {
        var email = NewEmail();

        var response = await PostAsync(Browser(), "/account/forgot-password", new() { ["Input.Email"] = email });

        Assert.Equal("/account/check-email?reason=reset", response.Headers.Location?.OriginalString);
        Assert.DoesNotContain(site.Outbox, m => m.To == email);
    }

    [Fact]
    public async Task Sign_in_does_not_redirect_to_another_site()
    {
        var email = await ConfirmedMemberAsync();

        var response = await LoginAsync(Browser(), email, query: "?returnUrl=https%3A%2F%2Fevil.example");

        Assert.Equal("/members", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Contact_message_is_stored_and_forwarded()
    {
        var email = NewEmail();
        var browser = Browser();

        var response = await PostAsync(browser, "/contact", new()
        {
            ["Input.Name"] = "דנה", ["Input.Email"] = email, ["Input.Topic"] = "press", ["Input.Message"] = "שלום <b>לכם</b>",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Message received", await browser.GetStringAsync("/contact"));
        Assert.Equal("שלום <b>לכם</b>", await site.ScalarAsync<string>("SELECT message FROM contact_requests WHERE email = @email", new { email }));
        var forwarded = site.Outbox.Last(m => m.To == "admin@legends.test");
        Assert.DoesNotContain("<b>", forwarded.HtmlBody);
    }

    [Fact]
    public async Task Emails_follow_the_language_of_the_site()
    {
        var email = NewEmail();
        var browser = Browser();
        await browser.GetAsync("/culture/he");

        await RegisterAsync(browser, email);

        Assert.Equal("אימות כתובת המייל", site.LastEmailTo(email).Subject);
        Assert.Contains("dir=\"rtl\"", site.LastEmailTo(email).HtmlBody);
        Assert.Equal("he", await site.ScalarAsync<string>("SELECT preferred_culture FROM users WHERE email = @email", new { email }));
    }

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Link();
}
