using System.Net;
using System.Text;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Email;
using LegendsCircle.Core.Members;
using Microsoft.Extensions.DependencyInjection;

namespace LegendsCircle.Tests;

public class BookingTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private IBookings Bookings => site.Services.GetRequiredService<IBookings>();

    private static Dictionary<string, string> Empty => [];

    private Task<int> ExperienceIdAsync(string slug) =>
        site.ScalarAsync<int>("SELECT id FROM experiences WHERE slug = @slug", new { slug });

    private async Task<string> UserIdAsync(string email) =>
        (await site.ScalarAsync<string>("SELECT id FROM users WHERE email = @email", new { email }))!;

    private Task<int> BookingIdAsync(string slug, string email) => site.ScalarAsync<int>("""
        SELECT b.id FROM bookings b JOIN users u ON u.id = b.user_id JOIN experiences e ON e.id = b.experience_id
        WHERE e.slug = @slug AND u.email = @email
        """, new { slug, email });

    private Task<string?> StatusAsync(string slug, string email) => site.ScalarAsync<string>("""
        SELECT b.status FROM bookings b JOIN users u ON u.id = b.user_id JOIN experiences e ON e.id = b.experience_id
        WHERE e.slug = @slug AND u.email = @email
        """, new { slug, email });

    private async Task<string> StatusesAsync(string slug, string[] emails)
    {
        var statuses = new List<string?>();
        foreach (var email in emails)
        {
            statuses.Add(await StatusAsync(slug, email));
        }

        return string.Join(", ", statuses);
    }

    private static Task<HttpResponseMessage> JoinAsync(HttpClient browser, string slug, string note = "") =>
        PostAsync(browser, slug, "join", new() { ["note"] = note });

    private static Task<HttpResponseMessage> CancelAsync(HttpClient browser, string slug) => PostAsync(browser, slug, "cancel", Empty);

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string slug, string handler, Dictionary<string, string> form)
    {
        form["__RequestVerificationToken"] = SiteBrowser.TokenIn(await browser.GetStringAsync("/members/profile"));
        return await browser.PostAsync($"/experiences/{slug}?handler={handler}", new FormUrlEncodedContent(form));
    }

    private async Task DecideAsync(HttpClient admin, string slug, string email, string decision)
    {
        var response = await admin.PostFormAsync("/admin/bookings", new()
        {
            ["id"] = (await BookingIdAsync(slug, email)).ToString(), ["decision"] = decision,
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private EmailMessage[] EmailsTo(string email) => site.Outbox.Where(m => m.To == email).ToArray();

    [Fact]
    public async Task A_request_is_approved_and_the_member_hears_about_it_in_their_language()
    {
        const string slug = "the-back-line-dinner";
        var email = await site.NewMemberAsync("נועה", "he");
        var member = await site.SignInAsync(email);
        var admin = await site.SignedInAsync(AppRole.Admin);

        Assert.Contains("Ask to join", await member.ReadAsync($"/experiences/{slug}"));
        await JoinAsync(member, slug, "  My father's favourite defence  ");

        Assert.Contains("Your request is with the team", await member.ReadAsync($"/experiences/{slug}"));
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/experiences/{slug}/calendar.ics")).StatusCode);
        Assert.Contains(site.Outbox, m => m.To == "admin@legends.test" && m.Subject == $"Participation request: {slug}");
        Assert.Contains("My father's favourite defence", await admin.ReadAsync("/admin/bookings"));

        await DecideAsync(admin, slug, email, "approved");

        Assert.Contains("The member has been told", await admin.ReadAsync("/admin/bookings"));
        var update = Assert.Single(EmailsTo(email));
        Assert.Equal("המקום שלכם שמור: ארוחת הקו האחורי", update.Subject);
        Assert.Contains("dir=\"rtl\"", update.HtmlBody);
        Assert.Equal($"{slug}.ics", update.Attachment!.FileName);

        Assert.Contains("You are on the guest list", await member.ReadAsync($"/experiences/{slug}"));
        Assert.Contains(slug, await member.ReadAsync("/members/experiences"));
        var calendar = await member.GetAsync($"/experiences/{slug}/calendar.ics");
        Assert.Equal("text/calendar", calendar.Content.Headers.ContentType?.MediaType);
        Assert.Contains("BEGIN:VEVENT", await calendar.Content.ReadAsStringAsync());

        Assert.Contains("class=\"unread\"", await member.ReadAsync("/members"));
        Assert.Contains("You are on the guest list for “The Back Line Dinner”", await member.ReadAsync("/members/notifications?show=important"));
        await member.PostFormAsync("/members/notifications", Empty);
        Assert.DoesNotContain("class=\"unread\"", await member.ReadAsync("/members"));
    }

    [Fact]
    public async Task A_freed_place_goes_to_the_first_on_the_waiting_list()
    {
        const string slug = "a-quiet-evening-in-kobe";
        await site.ScalarAsync<int>("UPDATE experiences SET capacity = 1 WHERE slug = @slug", new { slug });
        var admin = await site.SignedInAsync(AppRole.Admin);
        string[] emails = [await site.NewMemberAsync(), await site.NewMemberAsync(), await site.NewMemberAsync()];
        var browsers = new List<HttpClient>();
        foreach (var email in emails)
        {
            browsers.Add(await site.SignInAsync(email));
            await JoinAsync(browsers[^1], slug);
        }

        await DecideAsync(admin, slug, emails[0], "approved");
        await DecideAsync(admin, slug, emails[2], "approved");
        await DecideAsync(admin, slug, emails[1], "approved");

        Assert.Equal("approved, waitlisted, waitlisted", await StatusesAsync(slug, emails));
        Assert.Contains("You are number 2 on the waiting list", await browsers[1].ReadAsync($"/experiences/{slug}"));
        await DecideAsync(admin, slug, emails[2], "approved");
        Assert.Contains("stays on the waiting list", await admin.ReadAsync("/admin/bookings"));

        await CancelAsync(browsers[0], slug);

        // The third member was waitlisted before the second.
        Assert.Equal("cancelled, waitlisted, approved", await StatusesAsync(slug, emails));
        Assert.StartsWith("A place opened up", EmailsTo(emails[2])[^1].Subject);
        Assert.NotNull(EmailsTo(emails[2])[^1].Attachment);
        Assert.Contains("System", await admin.ReadAsync("/admin/audit"));
        Assert.Contains("You are number 1 on the waiting list", await browsers[1].ReadAsync($"/experiences/{slug}"));
    }

    [Fact]
    public async Task Approvals_at_the_same_moment_never_exceed_the_capacity()
    {
        const string slug = "north-london-legends";
        await site.ScalarAsync<int>("UPDATE experiences SET capacity = 3 WHERE slug = @slug", new { slug });
        var adminId = await UserIdAsync(await site.NewMemberAsync(roles: AppRole.Admin));
        var experienceId = await ExperienceIdAsync(slug);
        var ids = new List<int>();
        for (var i = 0; i < 10; i++)
        {
            var email = await site.NewMemberAsync();
            Assert.Equal(BookingRequestResult.Requested, await Bookings.RequestAsync(experienceId, await UserIdAsync(email), null));
            ids.Add(await BookingIdAsync(slug, email));
        }

        var results = await Task.WhenAll(ids.Select(id => Task.Run(() => Bookings.DecideAsync(id, "approved", adminId, DeskScope.Everyone))));

        Assert.Equal(3, results.Count(r => r == BookingDecisionResult.Approved));
        Assert.Equal(7, results.Count(r => r == BookingDecisionResult.Waitlisted));
        Assert.Equal(3, await site.ScalarAsync<int>(
            "SELECT COUNT(*) FROM bookings WHERE experience_id = @experienceId AND status = 'approved'", new { experienceId }));
    }

    [Fact]
    public async Task A_saved_place_cannot_be_cancelled_at_the_last_moment()
    {
        const string slug = "maracana-morning";
        var email = await site.NewMemberAsync();
        var member = await site.SignInAsync(email);
        await JoinAsync(member, slug);
        await DecideAsync(await site.SignedInAsync(AppRole.Admin), slug, email, "approved");
        await site.ScalarAsync<int>(
            "UPDATE experiences SET starts_at_utc = UTC_TIMESTAMP() + INTERVAL 47 HOUR WHERE slug = @slug", new { slug });

        var page = await member.ReadAsync($"/experiences/{slug}");
        await CancelAsync(member, slug);

        Assert.DoesNotContain("Yes, cancel", page);
        Assert.Equal("approved", await StatusAsync(slug, email));
        Assert.Contains("in the last 48 hours", await member.ReadAsync($"/experiences/{slug}"));
    }

    [Fact]
    public async Task A_cancelled_request_can_be_sent_again_but_a_declined_one_cannot()
    {
        const string slug = "the-back-line-dinner";
        var email = await site.NewMemberAsync();
        var member = await site.SignInAsync(email);
        var experienceId = await ExperienceIdAsync(slug);

        await JoinAsync(member, slug);
        await CancelAsync(member, slug);
        Assert.Equal("cancelled", await StatusAsync(slug, email));
        await JoinAsync(member, slug);
        Assert.Equal("requested", await StatusAsync(slug, email));
        Assert.Equal(BookingRequestResult.Exists, await Bookings.RequestAsync(experienceId, await UserIdAsync(email), null));

        await DecideAsync(await site.SignedInAsync(AppRole.Admin), slug, email, "declined");
        await JoinAsync(member, slug);

        Assert.Equal("declined", await StatusAsync(slug, email));
        Assert.Contains("Not this time", await member.ReadAsync($"/experiences/{slug}"));
        Assert.Null(EmailsTo(email)[^1].Attachment);
    }

    [Theory]
    [InlineData("asado-in-la-boca", BookingRequestResult.NotAllowed)]
    [InlineData("cape-town-match", BookingRequestResult.Closed)]
    [InlineData("turin-stadium-walk", BookingRequestResult.Closed)]
    public async Task The_database_refuses_what_the_page_does_not_offer(string slug, BookingRequestResult expected)
    {
        var email = await site.NewMemberAsync();

        var result = await Bookings.RequestAsync(await ExperienceIdAsync(slug), await UserIdAsync(email), null);
        var member = await site.SignInAsync(email);
        await JoinAsync(member, slug);

        Assert.Equal(expected, result);
        Assert.Null(await StatusAsync(slug, email));
        Assert.DoesNotContain("id=\"booking\"", await member.ReadAsync($"/experiences/{slug}"));
    }

    [Fact]
    public async Task Guests_are_sent_to_sign_in_for_the_calendar_and_see_no_form()
    {
        var guest = site.Browser();

        Assert.DoesNotContain("id=\"booking\"", await guest.ReadAsync("/experiences/the-back-line-dinner"));
        Assert.Contains("/account/login", (await guest.GetAsync("/experiences/the-back-line-dinner/calendar.ics")).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_profile_decides_about_emails_and_the_guest_list()
    {
        const string slug = "the-back-line-dinner";
        var admin = await site.SignedInAsync(AppRole.Admin);
        var (shown, hidden) = (await site.NewMemberAsync("Visible Vera"), await site.NewMemberAsync("Private Pablo"));
        foreach (var email in new[] { shown, hidden })
        {
            var member = await site.SignInAsync(email);
            await member.PostFormAsync("/members/profile", new()
            {
                ["Input.DisplayName"] = email == shown ? "Visible Vera" : "Private Pablo", ["Input.Language"] = "en",
                ["Input.EmailUpdates"] = email == shown ? "false" : "true", ["Input.ShowToMembers"] = email == shown ? "true" : "false",
            });
            await JoinAsync(member, slug);
            await DecideAsync(admin, slug, email, "approved");
        }

        var page = await (await site.SignedInAsync()).ReadAsync($"/experiences/{slug}");

        Assert.Contains("Visible Vera", page);
        Assert.DoesNotContain("Private Pablo", page);
        Assert.Empty(EmailsTo(shown));
        Assert.Single(EmailsTo(hidden));
        Assert.Equal(1, await site.ScalarAsync<int>(
            "SELECT COUNT(*) FROM notifications n JOIN users u ON u.id = n.user_id WHERE u.email = @shown", new { shown }));
    }

    [Fact]
    public async Task Nobody_can_mark_the_notifications_of_another_member()
    {
        var owner = await UserIdAsync(await site.NewMemberAsync());
        var other = await UserIdAsync(await site.NewMemberAsync());
        var notifications = site.Services.GetRequiredService<INotifications>();
        await notifications.AddAsync(owner, NotificationKinds.InnerCircleGranted, true);
        var id = Assert.Single(await notifications.ListAsync(owner, NotificationFilter.All, "en")).Id;

        await notifications.MarkReadAsync(other, id);

        Assert.Equal(1, await notifications.UnreadCountAsync(owner));
    }
}

public class CalendarFileTests
{
    private static string[] Lines(string title)
    {
        var experience = new Experience
        {
            Slug = "a-dinner", Title = title, Summary = "First line\nsecond line", Venue = "Room 1; floor 2", City = "Milan",
            StartsAtUtc = new DateTime(2027, 3, 4, 17, 30, 0), DurationMinutes = 150,
        };
        var file = CalendarFile.Create(experience, "https://legends.test/experiences/a-dinner", new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        return Encoding.UTF8.GetString(file).Split("\r\n");
    }

    [Fact]
    public void Times_are_utc_and_text_is_escaped()
    {
        var lines = Lines("Dinner, wine");

        Assert.Contains("DTSTART:20270304T173000Z", lines);
        Assert.Contains("DTEND:20270304T200000Z", lines);
        Assert.Contains("SUMMARY:Dinner\\, wine", lines);
        Assert.Contains("LOCATION:Room 1\\; floor 2\\, Milan", lines);
        Assert.Contains("DESCRIPTION:First line\\nsecond line", lines);
        Assert.Equal("", lines[^1]);
    }

    [Fact]
    public void Long_lines_are_folded_without_breaking_a_letter()
    {
        var title = string.Concat(Enumerable.Repeat("ערב עם אגדות ", 20)).Trim();

        var lines = Lines(title);

        Assert.All(lines, line => Assert.True(Encoding.UTF8.GetByteCount(line) <= 75));
        Assert.Contains($"SUMMARY:{title}", string.Join("\r\n", lines).Replace("\r\n ", ""));
    }
}
