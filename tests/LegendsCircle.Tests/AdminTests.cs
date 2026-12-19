using System.Globalization;
using System.Net;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Donations;
using LegendsCircle.Core.Members;
using LegendsCircle.Web;
using LegendsCircle.Web.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace LegendsCircle.Tests;

public class AdminTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private static readonly string[] Pages = ["/admin", "/admin/bookings", "/admin/members", "/admin/inbox", "/admin/donations", "/admin/audit"];

    private async Task<string> UserIdAsync(string email) =>
        (await site.ScalarAsync<string>("SELECT id FROM users WHERE email = @email", new { email }))!;

    [Fact]
    public async Task Only_admins_get_in()
    {
        var guest = site.Browser();
        var inner = await site.SignedInAsync(AppRole.InnerCircle);
        var admin = await site.SignedInAsync(AppRole.Admin);

        foreach (var page in Pages)
        {
            Assert.Contains("/account/login", (await guest.GetAsync(page)).Headers.Location?.OriginalString);
            Assert.Contains("/account/access-denied", (await inner.GetAsync(page)).Headers.Location?.OriginalString);
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(page)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(page + "?culture=he")).StatusCode);
        }

        Assert.Contains("href=\"/admin\"", await admin.ReadAsync("/members"));
        Assert.DoesNotContain("href=\"/admin\"", await inner.ReadAsync("/members"));
    }

    [Fact]
    public async Task A_member_cannot_post_a_decision()
    {
        var member = await site.SignedInAsync();
        var token = SiteBrowser.TokenIn(await member.GetStringAsync("/members/profile"));

        var response = await member.PostAsync("/admin/bookings", new FormUrlEncodedContent(
            [new("__RequestVerificationToken", token), new("id", "1"), new("decision", "approved")]));

        Assert.Contains("/account/access-denied", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Joining_the_inner_circle_opens_it_in_the_session_that_is_already_open()
    {
        var email = await site.NewMemberAsync("Rita Regista");
        var member = await site.SignInAsync(email);
        var admin = await site.SignedInAsync(AppRole.Admin);
        Assert.DoesNotContain("Patio de la Ribera", await member.ReadAsync("/experiences/asado-in-la-boca"));
        var form = new Dictionary<string, string> { ["id"] = await UserIdAsync(email), ["inner"] = "true" };

        Assert.Contains("Rita Regista", await admin.ReadAsync($"/admin/members?q={email[..12]}"));
        await admin.PostFormAsync("/admin/members", form);

        Assert.Contains("Patio de la Ribera", await member.ReadAsync("/experiences/asado-in-la-boca"));
        Assert.Contains("Welcome to the Inner Circle", await member.ReadAsync("/members/notifications"));
        Assert.Contains("added to the Inner Circle", await admin.ReadAsync("/admin"));

        form["inner"] = "false";
        await admin.PostFormAsync("/admin/members", form);
        Assert.DoesNotContain("Patio de la Ribera", await member.ReadAsync("/experiences/asado-in-la-boca"));
    }

    [Fact]
    public async Task Member_search_takes_special_characters_literally()
    {
        await site.NewMemberAsync("100% Azzurro");
        var admin = await site.SignedInAsync(AppRole.Admin);

        var found = await admin.ReadAsync("/admin/members?q=" + Uri.EscapeDataString("0% A"));
        var none = await admin.ReadAsync("/admin/members?q=" + Uri.EscapeDataString("%Dana%Fan%"));

        Assert.Contains("100% Azzurro", found);
        Assert.Contains("Nothing here", none);
    }

    [Fact]
    public async Task Messages_from_every_form_reach_the_inbox_and_can_be_handled()
    {
        var member = await site.SignInAsync(await site.NewMemberAsync("Mia Memorabilia"));
        await member.PostFormAsync("/members/memorabilia", new()
        {
            ["item"] = (await site.ScalarAsync<string>("SELECT slug FROM memorabilia ORDER BY id LIMIT 1"))!,
        });
        await site.Browser().PostFormAsync("/contact", new()
        {
            ["Input.Name"] = "Carl Contact", ["Input.Email"] = "carl@legends.test", ["Input.Topic"] = "press",
            ["Input.Message"] = "<script>alert(1)</script>",
        });
        await site.Browser().PostFormAsync("/partners/join", new()
        {
            ["Input.Company"] = "Hotel Catenaccio", ["Input.Name"] = "Paula Partner", ["Input.Email"] = "paula@legends.test",
            ["Input.Category"] = "hotels", ["Input.Message"] = "Rooms with a view of the pitch",
        });
        var admin = await site.SignedInAsync(AppRole.Admin);

        var inbox = await admin.GetStringAsync("/admin/inbox");
        Assert.Contains("Mia Memorabilia", inbox);
        Assert.Contains("Hotel Catenaccio", inbox);
        Assert.Contains("&lt;script&gt;", inbox);
        Assert.DoesNotContain("<script>alert", inbox);

        var id = await site.ScalarAsync<int>("SELECT id FROM contact_requests WHERE email = 'carl@legends.test'");
        await admin.PostFormAsync("/admin/inbox", new() { ["source"] = "contact", ["id"] = id.ToString(), ["handled"] = "false" });

        Assert.DoesNotContain("Carl Contact", await admin.ReadAsync("/admin/inbox"));
        Assert.Contains("Carl Contact", await admin.ReadAsync("/admin/inbox?handled=true"));
        Assert.Contains($"contact #{id}", await admin.ReadAsync("/admin/audit"));

        await admin.PostFormAsync("/admin/inbox?handled=true", new() { ["source"] = "contact", ["id"] = id.ToString(), ["handled"] = "true" });
        Assert.Contains("Carl Contact", await admin.ReadAsync("/admin/inbox"));
    }

    [Fact]
    public async Task Profile_is_saved_and_values_that_are_not_on_offer_are_dropped()
    {
        var email = await site.NewMemberAsync();
        var member = await site.SignInAsync(email);
        var club = await site.ScalarAsync<string>("SELECT id FROM teams WHERE name_en LIKE '%Santos%' AND is_national = 0 LIMIT 1");
        var token = SiteBrowser.TokenIn(await member.GetStringAsync("/members/profile"));

        await member.PostAsync("/members/profile", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token), new("Input.DisplayName", "דנה"), new("Input.Language", "he"),
            new("Input.City", "חיפה"), new("Input.Club", club), new("Input.Player", "999999"),
            new("Input.Interests", "tour"), new("Input.Interests", "opera"), new("Input.EmailUpdates", "true"),
        ]));

        var profile = await site.Services.GetRequiredService<IMemberProfiles>().GetAsync(await UserIdAsync(email));
        Assert.Equal(("חיפה", club, null, true, false),
            (profile.City, profile.FavouriteTeamId, profile.FavouritePlayerId, profile.EmailUpdates, profile.ShowToMembers));
        Assert.Equal(["tour"], profile.Interests);
        var home = await member.ReadAsync("/members");
        Assert.Contains("dir=\"rtl\"", home);
        Assert.Contains("דנה", home);
        // A tour now comes before the dinner that starts sooner.
        Assert.Contains("/experiences/maracana-morning", home);
    }

    [Fact]
    public async Task The_first_admin_comes_from_the_command_line()
    {
        var email = await site.NewMemberAsync();
        var output = new StringWriter();

        Assert.Equal(1, await GrantAdminCommand.RunAsync(site.Services, "nobody@legends.test", output));
        Assert.Equal(1, await GrantAdminCommand.RunAsync(site.Services, null, output));
        Assert.Equal(0, await GrantAdminCommand.RunAsync(site.Services, email, output));

        Assert.Equal(HttpStatusCode.OK, (await (await site.SignInAsync(email)).GetAsync("/admin")).StatusCode);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("he")]
    public void Every_status_notification_and_action_has_a_text(string culture)
    {
        using var scope = new CultureScope(culture);
        var texts = site.Services.GetRequiredService<IStringLocalizer<SharedResource>>();
        string[] keys =
        [
            .. BookingStatuses.All.Select(s => $"Booking.Status.{s}"),
            .. BookingStatuses.Decisions.Append("promoted").SelectMany(s => new[] { $"Email.Booking.{s}.Subject", $"Email.Booking.{s}.Body" }),
            .. Enum.GetNames<BookingDecisionResult>().Select(r => $"Admin.Decision.{r}"),
            .. Enum.GetNames<NotificationFilter>().Select(f => $"Notifications.Filter.{f}"),
            .. NotificationKinds.All.Select(k => $"Notification.{k}"),
            .. DonationStatuses.All.Select(d => $"Donation.Status.{d}"),
            .. AuditActions.All.Select(a => $"Audit.{a}"),
            .. MessageSources.All.Select(s => $"Admin.Source.{s}"),
        ];

        Assert.All(keys, k => Assert.False(texts[k].ResourceNotFound, k));
        Assert.Equal(culture, CultureInfo.CurrentUICulture.Name);
    }
}
