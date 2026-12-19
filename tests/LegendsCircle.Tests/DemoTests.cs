using System.Net;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Demo;
using LegendsCircle.Core.Email;
using LegendsCircle.Core.Members;
using LegendsCircle.Data.Club;
using LegendsCircle.Data.Demo;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace LegendsCircle.Tests;

/// <summary>The public demo: one-click accounts, what a demo admin must not reach, and the nightly clean-up.</summary>
public sealed class DemoTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>, IDisposable
{
    private readonly WebApplicationFactory<Program> _demo =
        site.WithWebHostBuilder(builder => builder.UseSetting("Site:DemoAccounts", "true"));

    private IDbConnectionFactory Connections => site.Services.GetRequiredService<IDbConnectionFactory>();

    public void Dispose() => _demo.Dispose();

    private async Task<(HttpClient Browser, string? Landed)> EnterAsync(string role, string culture = "en")
    {
        var browser = _demo.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = SiteBrowser.TokenIn(await browser.GetStringAsync($"/account/login?culture={culture}"));
        var response = await browser.PostAsync($"/account/demo?culture={culture}", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["role"] = role, ["__RequestVerificationToken"] = token }));
        return (browser, response.Headers.Location?.OriginalString);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string url, Dictionary<string, string> form)
    {
        form["__RequestVerificationToken"] = SiteBrowser.TokenIn(await browser.GetStringAsync(url));
        return await browser.PostAsync(url, new FormUrlEncodedContent(form));
    }

    [Fact]
    public async Task Without_the_setting_there_are_no_demo_accounts()
    {
        var browser = site.Browser();
        var login = await browser.ReadAsync("/account/login");
        var response = await browser.PostAsync("/account/demo", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["role"] = "admin", ["__RequestVerificationToken"] = SiteBrowser.TokenIn(login) }));

        Assert.DoesNotContain("Enter as an admin", login);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("en", "Demo account. Other visitors")]
    [InlineData("he", "חשבון הדגמה. מבקרים אחרים")]
    public async Task One_click_opens_a_furnished_member_account(string culture, string banner)
    {
        var (browser, landed) = await EnterAsync("member", culture);

        Assert.Equal("/members", landed);
        Assert.Contains(banner, await browser.ReadAsync($"/members?culture={culture}"));
        Assert.Contains("/experiences/maracana-morning", await browser.ReadAsync("/members/experiences"));
        Assert.Contains("north-london-legends", await browser.ReadAsync("/members/notifications"));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/admin")).StatusCode);
    }

    [Fact]
    public async Task Every_visitor_gets_a_separate_account()
    {
        await EnterAsync("member");
        var before = await site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE email LIKE 'visitor-%'");
        await EnterAsync("member");

        Assert.Equal(before + 1, await site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE email LIKE 'visitor-%'"));
        Assert.Equal(0, await site.ScalarAsync<int>("SELECT COUNT(*) FROM users WHERE is_demo = 1 AND password_hash IS NOT NULL"));
    }

    [Fact]
    public async Task A_demo_admin_sees_the_examples_and_nothing_real()
    {
        var mark = $"Real {Guid.NewGuid():N}";
        var email = await site.NewMemberAsync(mark);
        await AddRealRowsAsync(email, mark);
        var (demo, landed) = await EnterAsync("admin");
        var real = await site.SignedInAsync(AppRole.Admin);

        Assert.Equal("/admin", landed);
        Assert.Contains("Oliver Grant", await demo.ReadAsync("/admin/bookings"));
        foreach (var page in new[]
        {
            "/admin", "/admin/bookings", "/admin/members", $"/admin/members?q={Uri.EscapeDataString(mark)}",
            "/admin/inbox", "/admin/donations", "/admin/audit",
        })
        {
            var html = await demo.ReadAsync(page);
            // The search box repeats what was typed.
            Assert.DoesNotContain(mark, html.Replace($"value=\"{mark}\"", ""));
            Assert.DoesNotContain(email, html);
        }

        foreach (var page in new[] { "/admin/bookings", "/admin/members", "/admin/inbox", "/admin/donations", "/admin/audit" })
        {
            Assert.Contains(mark, await real.ReadAsync(page));
        }
    }

    [Fact]
    public async Task A_demo_admin_cannot_change_anything_real()
    {
        var mark = $"Real {Guid.NewGuid():N}";
        var email = await site.NewMemberAsync(mark);
        await AddRealRowsAsync(email, mark);
        var (demo, _) = await EnterAsync("admin");
        var userId = await site.ScalarAsync<string>("SELECT id FROM users WHERE email = @email", new { email });
        var booking = await site.ScalarAsync<int>("SELECT id FROM bookings WHERE user_id = @userId", new { userId });

        await PostAsync(demo, "/admin/bookings", new() { ["id"] = $"{booking}", ["decision"] = "approved" });
        var grant = await PostAsync(demo, "/admin/members", new() { ["id"] = userId!, ["inner"] = "true" });
        foreach (var (source, table) in new[]
        {
            ("contact", "contact_requests"), ("partner", "partner_requests"), ("memorabilia", "memorabilia_requests"),
        })
        {
            var owner = source == "memorabilia" ? "user_id = @userId" : "email = @email";
            var id = await site.ScalarAsync<int>($"SELECT id FROM {table} WHERE {owner}", new { userId, email });
            await PostAsync(demo, "/admin/inbox", new() { ["source"] = source, ["id"] = $"{id}" });
            Assert.Equal("new", await site.ScalarAsync<string>($"SELECT status FROM {table} WHERE id = @id", new { id }));
        }

        Assert.Equal(HttpStatusCode.NotFound, grant.StatusCode);
        Assert.Equal("requested", await site.ScalarAsync<string>("SELECT status FROM bookings WHERE id = @booking", new { booking }));
    }

    [Fact]
    public async Task A_demo_admin_can_answer_a_demo_request_and_no_email_is_sent()
    {
        var (demo, _) = await EnterAsync("admin");
        var id = await site.ScalarAsync<int>("""
            SELECT b.id FROM bookings b JOIN users u ON u.id = b.user_id JOIN experiences e ON e.id = b.experience_id
            WHERE u.display_name = 'Amina Diallo' AND e.slug = 'abidjan-legends-day'
            """);
        await PostAsync(demo, "/admin/bookings", new() { ["id"] = $"{id}", ["decision"] = "approved" });

        Assert.Equal("approved", await site.ScalarAsync<string>("SELECT status FROM bookings WHERE id = @id", new { id }));
        Assert.DoesNotContain(site.Outbox, m => m.To.EndsWith(DemoAccounts.EmailDomain, StringComparison.Ordinal));
        // No server is listening there, so a real attempt to send would throw.
        await new SmtpEmailSender(new SmtpOptions { Host = "127.0.0.1", Port = 1 }, NullLogger<SmtpEmailSender>.Instance)
            .SendAsync(new EmailMessage(DemoAccounts.NewVisitorEmail(), "Subject", "Html", "Text"));
    }

    [Fact]
    public async Task The_next_demo_admin_finds_open_requests_again()
    {
        await EnterAsync("admin");
        await site.ScalarAsync<int>("""
            UPDATE bookings b JOIN users u ON u.id = b.user_id SET b.status = 'declined' WHERE u.is_demo = 1; SELECT 1;
            """);
        await EnterAsync("admin");

        Assert.True(await site.ScalarAsync<int>("""
            SELECT COUNT(*) FROM bookings b JOIN users u ON u.id = b.user_id WHERE u.is_demo = 1 AND b.status = 'requested'
            """) >= DemoRules.MinOpenRequests);
    }

    [Fact]
    public async Task The_nightly_reset_clears_the_demo_and_keeps_what_is_real()
    {
        await EnterAsync("member");
        var mark = $"Kept {Guid.NewGuid():N}";
        var active = await site.NewMemberAsync(mark);
        await AddRealRowsAsync(active, mark);
        var idle = await site.NewMemberAsync();
        var idleAdmin = await site.NewMemberAsync(roles: AppRole.Admin);
        await site.ScalarAsync<int>(
            "UPDATE users SET created_at = '2020-01-01' WHERE email IN (@idle, @idleAdmin); SELECT 1;", new { idle, idleAdmin });

        var data = new DemoData(Connections, new FixedClock(DateTimeOffset.UtcNow.AddDays(1)));
        Assert.True(await data.NeedsResetAsync());
        await data.ResetAsync();

        Assert.False(await data.NeedsResetAsync());
        Assert.Equal(0, await CountAsync("SELECT COUNT(*) FROM users WHERE email LIKE 'visitor-%'"));
        Assert.Equal(0, await CountAsync("SELECT COUNT(*) FROM users WHERE email = @idle", new { idle }));
        Assert.Equal(2, await CountAsync("SELECT COUNT(*) FROM users WHERE email IN (@active, @idleAdmin)", new { active, idleAdmin }));
        Assert.Equal(1, await CountAsync("SELECT COUNT(*) FROM contact_requests WHERE email = @active", new { active }));
        Assert.Equal(1, await CountAsync("SELECT COUNT(*) FROM bookings b JOIN users u ON u.id = b.user_id WHERE u.email = @active", new { active }));
        Assert.Equal(DemoData.ReadSnapshot().Members.Count + 1, await CountAsync("SELECT COUNT(*) FROM users WHERE is_demo = 1"));
    }

    [Fact]
    public async Task Dates_move_forward_once_an_experience_is_over()
    {
        async Task<DateTime> NextAsync() => await site.ScalarAsync<DateTime>("SELECT starts_at_utc FROM experiences WHERE slug = 'the-back-line-dinner'");
        ClubSnapshotLoader At(int days) => new(Connections, new FixedClock(DateTimeOffset.UtcNow.AddDays(days)), NullLogger<ClubSnapshotLoader>.Instance);
        var first = await NextAsync();

        await At(10).RefreshDatesAsync();
        Assert.Equal(first, await NextAsync());

        await At(40).RefreshDatesAsync();
        Assert.True(await NextAsync() > DateTime.UtcNow.AddDays(40));
    }

    [Fact]
    public async Task Registration_can_be_closed()
    {
        await using var closed = site.WithWebHostBuilder(builder => builder.UseSetting("Site:RegistrationOpen", "false"));
        var browser = closed.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var html = await browser.ReadAsync("/account/register");
        var token = SiteBrowser.TokenIn(await browser.GetStringAsync("/account/login"));
        var email = $"fan-{Guid.NewGuid():N}@legends.test";
        await browser.PostAsync("/account/register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.DisplayName"] = "Dana", ["Input.Email"] = email, ["Input.Password"] = SiteBrowser.Password,
            ["Input.AcceptTerms"] = "true", ["__RequestVerificationToken"] = token,
        }));

        Assert.Contains("Registration is closed", html);
        Assert.DoesNotContain("Input.Password", html);
        Assert.Equal(0, await CountAsync("SELECT COUNT(*) FROM users WHERE email = @email", new { email }));
    }

    [Theory]
    [InlineData("2026-12-19T02:59:00", "2026-12-18T03:00:00")]
    [InlineData("2026-12-19T03:00:00", "2026-12-19T03:00:00")]
    [InlineData("2026-12-19T23:00:00", "2026-12-19T03:00:00")]
    public void The_last_reset_is_the_latest_three_o_clock(string now, string expected) =>
        Assert.Equal(DateTime.Parse(expected), DemoRules.LastReset(DateTime.Parse(now)));

    [Fact]
    public void Examples_point_at_content_that_exists()
    {
        var demo = DemoData.ReadSnapshot();
        var club = ClubSnapshotLoader.ReadClub();
        var experiences = club.Experiences.ToDictionary(e => e.Slug);

        Assert.All(demo.Members, member =>
        {
            Assert.All(member.Bookings, b =>
            {
                Assert.Contains(b.Status, BookingStatuses.All);
                Assert.True(!experiences[b.Experience].InnerCircleOnly || member.InnerCircle);
                Assert.True(b.Status == BookingStatuses.Approved || experiences[b.Experience].Schedule!.InDays > 0);
            });
            Assert.True(member.Item is null || club.Memorabilia.Any(m => m.Slug == member.Item));
        });
        Assert.True(demo.Members.SelectMany(m => m.Bookings).Count(b => b.Status == BookingStatuses.Requested) >= DemoRules.MinOpenRequests);
        Assert.All(demo.Partners, p => Assert.Contains(p.Category, club.Partners.Select(c => c.Category)));
        Assert.All(demo.Contact, c => Assert.Contains(c.Topic, new[] { "general", "membership", "partnership", "press" }));
    }

    private Task<int> CountAsync(string sql, object? parameters = null) => site.ScalarAsync<int>(sql, parameters);

    /// <summary>One row of every kind an admin can see, all carrying the mark.</summary>
    private Task<int> AddRealRowsAsync(string email, string mark) => site.ScalarAsync<int>("""
        SET @user = (SELECT id FROM users WHERE email = @email);
        INSERT INTO bookings (experience_id, user_id, status, note, requested_at)
            SELECT id, @user, 'requested', @mark, UTC_TIMESTAMP(3) FROM experiences WHERE slug = 'final-night-munich';
        INSERT INTO memorabilia_requests (item_id, user_id) SELECT id, @user FROM memorabilia WHERE slug = 'laced-boots';
        INSERT INTO contact_requests (name, email, topic, message, culture) VALUES (@mark, @email, 'general', @mark, 'en');
        INSERT INTO partner_requests (company, name, email, category, message, culture) VALUES (@mark, @mark, @email, 'hotels', @mark, 'en');
        INSERT INTO donations (public_id, user_id, donor_name, donor_email, amount_cents, currency, status, culture, created_at, paid_at)
            VALUES (UUID(), @user, @mark, @email, 2500, 'eur', 'paid', 'en', UTC_TIMESTAMP(3), UTC_TIMESTAMP(3));
        INSERT INTO audit_log (actor_id, action, member_id, created_at) VALUES (NULL, 'admin_granted', @user, UTC_TIMESTAMP(3));
        SELECT 1;
        """, new { email, mark });

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
