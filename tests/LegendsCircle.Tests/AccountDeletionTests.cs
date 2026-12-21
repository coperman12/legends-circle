using System.Net;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LegendsCircle.Tests;

public sealed class AccountDeletionTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private const string Page = "/members/delete-account";

    private Task<int> AccountsAsync(string email) =>
        site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE email = @email", new { email });

    private Task<string?> StatusAsync(string slug, string email) => site.ScalarAsync<string>("""
        SELECT b.status FROM bookings b JOIN users u ON u.id = b.user_id JOIN experiences e ON e.id = b.experience_id
        WHERE e.slug = @slug AND u.email = @email
        """, new { slug, email });

    private static async Task JoinAsync(HttpClient browser, string slug)
    {
        var token = SiteBrowser.TokenIn(await browser.GetStringAsync("/members/profile"));
        await browser.PostAsync($"/experiences/{slug}?handler=join",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["note"] = "", ["__RequestVerificationToken"] = token }));
    }

    [Fact]
    public async Task Deleting_signs_out_and_gives_the_place_to_the_waiting_list()
    {
        const string slug = "a-quiet-evening-in-kobe";
        await site.ScalarAsync<int>("UPDATE experiences SET capacity = 1 WHERE slug = @slug", new { slug });
        var admin = await site.SignedInAsync(AppRole.Admin);
        string leaving = await site.NewMemberAsync(), waiting = await site.NewMemberAsync();
        var leaver = await site.SignInAsync(leaving);
        await JoinAsync(leaver, slug);
        await JoinAsync(await site.SignInAsync(waiting), slug);
        foreach (var email in new[] { leaving, waiting })
        {
            var id = await site.ScalarAsync<int>("""
                SELECT b.id FROM bookings b JOIN users u ON u.id = b.user_id WHERE u.email = @email
                """, new { email });
            await admin.PostFormAsync("/admin/bookings", new() { ["id"] = id.ToString(), ["decision"] = "approved" });
        }

        Assert.Equal("waitlisted", await StatusAsync(slug, waiting));
        Assert.Contains("Delete my account", await leaver.ReadAsync("/members/profile"));

        var response = await leaver.PostFormAsync(Page, new() { ["Password"] = SiteBrowser.Password, ["Confirm"] = "true" });

        Assert.Equal("/account/deleted", response.Headers.Location?.OriginalString);
        Assert.Equal(0, await AccountsAsync(leaving));
        Assert.Equal(0, await site.ScalarAsync<int>("SELECT COUNT(*) FROM bookings b LEFT JOIN users u ON u.id = b.user_id WHERE u.id IS NULL"));
        Assert.Equal("approved", await StatusAsync(slug, waiting));
        Assert.StartsWith("A place opened up", site.LastEmailTo(waiting).Subject);
        Assert.Equal(HttpStatusCode.Redirect, (await leaver.GetAsync("/members")).StatusCode);
        var again = await site.Browser().PostFormAsync("/account/login", new()
        {
            ["Input.Email"] = leaving, ["Input.Password"] = SiteBrowser.Password,
        });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_or_no_tick_keeps_the_account()
    {
        var email = await site.NewMemberAsync();
        var browser = await site.SignInAsync(email);

        var wrong = await browser.PostFormAsync(Page, new() { ["Password"] = "not my password", ["Confirm"] = "true" });
        var unticked = await browser.PostFormAsync(Page, new() { ["Password"] = SiteBrowser.Password });

        Assert.Contains("The password is not correct", System.Net.WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync()));
        Assert.Contains("Tick the box to confirm", await unticked.Content.ReadAsStringAsync());
        Assert.Equal(1, await AccountsAsync(email));
    }

    [Fact]
    public async Task An_admin_cannot_delete_their_account_here()
    {
        var email = await site.NewMemberAsync(roles: AppRole.Admin);
        var browser = await site.SignInAsync(email);

        Assert.Contains("cannot be deleted here", await browser.ReadAsync(Page));
        await browser.PostFormAsync(Page, new() { ["Password"] = SiteBrowser.Password, ["Confirm"] = "true" });

        Assert.Equal(1, await AccountsAsync(email));
    }

    [Fact]
    public async Task A_demo_account_has_no_password_to_ask_for()
    {
        using var demo = site.WithWebHostBuilder(builder => builder.UseSetting("Site:DemoAccounts", "true"));
        var browser = demo.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = SiteBrowser.TokenIn(await browser.GetStringAsync("/account/login"));
        await browser.PostAsync("/account/demo", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["role"] = "member", ["__RequestVerificationToken"] = token }));
        var before = await site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE is_demo = 1");

        Assert.DoesNotContain("type=\"password\"", await browser.GetStringAsync(Page));
        var response = await browser.PostFormAsync(Page, new() { ["Confirm"] = "true" });

        Assert.Equal("/account/deleted", response.Headers.Location?.OriginalString);
        Assert.Equal(before - 1, await site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE is_demo = 1"));
    }

    [Theory]
    [InlineData("check-1@deploy-check.invalid")]
    [InlineData("visitor-1@demo.invalid")]
    public async Task Nothing_is_sent_to_reserved_addresses(string address)
    {
        // A server that does not exist: connecting would throw.
        var sender = new SmtpEmailSender(new SmtpOptions { Host = "smtp.example.invalid", Port = 2525 },
            Microsoft.Extensions.Logging.Abstractions.NullLogger<SmtpEmailSender>.Instance);

        await sender.SendAsync(new LegendsCircle.Core.Email.EmailMessage(address, "Subject", "<p>Body</p>", "Body"));
    }

    [Fact]
    public async Task The_deploy_check_commands_touch_only_check_accounts()
    {
        var member = await site.NewMemberAsync();
        var output = new StringWriter();
        Assert.Equal(1, await CheckAccountCommands.LinkAsync(site.Services, member, output));
        Assert.Contains(CheckAccounts.EmailDomain, output.ToString());

        // A check account registers through the form, like the check does.
        var check = CheckAccounts.NewEmail();
        var browser = site.Browser();
        await browser.PostFormAsync("/account/register", new()
        {
            ["Input.DisplayName"] = "Deploy check", ["Input.Email"] = check, ["Input.Password"] = SiteBrowser.Password,
            ["Input.AcceptTerms"] = "true",
        });
        output = new StringWriter();
        Assert.Equal(0, await CheckAccountCommands.LinkAsync(site.Services, check, output));
        Assert.Contains("confirmed", await browser.ReadAsync(output.ToString().Trim()), StringComparison.OrdinalIgnoreCase);

        output = new StringWriter();
        Assert.Equal(0, await CheckAccountCommands.RemoveAsync(site.Services, output));
        Assert.Equal("Removed 1 check account(s).", output.ToString().Trim());
        Assert.Equal(0, await AccountsAsync(check));
        Assert.Equal(1, await AccountsAsync(member));
    }
}
