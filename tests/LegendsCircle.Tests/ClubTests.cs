using System.Net;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Members;
using LegendsCircle.Data.Club;
using Microsoft.Extensions.DependencyInjection;

namespace LegendsCircle.Tests;

/// <summary>Partners, benefits, memorabilia and the journal.</summary>
public class ClubTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    [Fact]
    public async Task Partners_filter_by_category()
    {
        var html = await site.Browser().GetStringAsync("/partners?category=culture");

        Assert.Contains("Extra Time Baths", html);
        Assert.DoesNotContain("Hotel Tribuna", html);
    }

    [Fact]
    public async Task Benefit_codes_follow_the_circle_of_the_viewer()
    {
        const string url = "/partners/hotel-tribuna";

        var guest = await site.Browser().GetStringAsync(url);
        var member = await (await site.SignedInAsync()).GetStringAsync(url);
        var inner = await (await site.SignedInAsync(AppRole.InnerCircle)).GetStringAsync(url);

        Assert.Contains("Third night free", guest);
        Assert.DoesNotContain("LC-TRIBUNA", guest);
        Assert.Contains("LC-TRIBUNA-3", member);
        Assert.DoesNotContain("LC-TRIBUNA-IC", member);
        Assert.Contains("LC-TRIBUNA-IC", inner);
    }

    [Fact]
    public async Task Expired_benefits_are_not_listed()
    {
        var partners = site.Services.GetRequiredService<IPartnerCatalog>();
        Assert.Contains(await partners.BenefitsAsync(BenefitAccess.Member, "en"), b => b.PartnerSlug == "the-long-pool");

        await site.ScalarAsync<int>("UPDATE benefits SET valid_until = '2020-01-01' WHERE slug = 'long-pool-day'");

        Assert.DoesNotContain(await partners.BenefitsAsync(BenefitAccess.Member, "en"), b => b.PartnerSlug == "the-long-pool");
    }

    [Theory]
    [InlineData("/members/benefits")]
    [InlineData("/members/memorabilia")]
    public async Task Member_pages_need_sign_in_and_render_in_both_languages(string url)
    {
        Assert.Equal(HttpStatusCode.Redirect, (await site.Browser().GetAsync(url)).StatusCode);

        var member = await site.SignedInAsync();
        Assert.Contains("dir=\"ltr\"", await member.GetStringAsync(url + "?culture=en"));
        Assert.Contains("dir=\"rtl\"", await member.GetStringAsync(url + "?culture=he"));
    }

    [Fact]
    public async Task Member_home_shows_what_is_coming_up()
    {
        var html = await (await site.SignedInAsync()).GetStringAsync("/members");

        Assert.Contains("The Back Line Dinner", html);
        Assert.Contains("The Afternoon Wembley Learned a New Game", html);
    }

    [Fact]
    public async Task Memorabilia_request_is_stored_once()
    {
        const string url = "/members/memorabilia";
        const string count = """
            SELECT COUNT(*) FROM memorabilia_requests r JOIN memorabilia i ON i.id = r.item_id WHERE i.slug = 'laced-boots'
            """;
        var member = await site.SignedInAsync();

        var first = await member.PostFormAsync(url, new() { ["item"] = "laced-boots" });
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Contains("You asked about this", await member.GetStringAsync(url));

        await member.PostFormAsync(url, new() { ["item"] = "laced-boots" });
        Assert.Equal(1, await site.ScalarAsync<int>(count));
        Assert.Single(site.Outbox, m => m.Subject == "Memorabilia request: laced-boots");

        var unknown = await member.PostFormAsync(url, new() { ["item"] = "the-world-cup" });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Partner_request_is_stored_and_forwarded()
    {
        var browser = site.Browser();

        var response = await browser.PostFormAsync("/partners/join", PartnerForm("Dana & Sons"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Request received", await browser.GetStringAsync("/partners/join"));
        Assert.Equal("dining", await site.ScalarAsync<string>("SELECT category FROM partner_requests WHERE company = 'Dana & Sons'"));
        var mail = site.Outbox.Last(m => m.Subject.StartsWith("Partner request", StringComparison.Ordinal));
        Assert.DoesNotContain("<b>", mail.HtmlBody);
    }

    [Fact]
    public async Task Partner_form_drops_bots_and_made_up_categories()
    {
        var bot = PartnerForm("Bot Ltd");
        bot["Website"] = "https://spam.example";
        var tampered = PartnerForm("Tampered Ltd");
        tampered["Input.Category"] = "casinos";

        Assert.Equal(HttpStatusCode.Redirect, (await site.Browser().PostFormAsync("/partners/join", bot)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await site.Browser().PostFormAsync("/partners/join", tampered)).StatusCode);
        Assert.Equal(0, await site.ScalarAsync<int>("SELECT COUNT(*) FROM partner_requests WHERE company IN ('Bot Ltd', 'Tampered Ltd')"));
    }

    [Fact]
    public async Task Guests_get_the_opening_of_an_article_and_members_all_of_it()
    {
        const string url = "/journal/seventeen-in-stockholm";

        var guest = await site.Browser().GetStringAsync(url);
        var member = await (await site.SignedInAsync()).GetStringAsync(url);

        Assert.Contains("a record that still stands", guest);
        Assert.DoesNotContain("Liedholm", guest);
        Assert.DoesNotContain("youtube.com", guest);
        Assert.Contains("Liedholm", member);
        Assert.Contains("https://www.youtube.com/watch?v=JE2xPzeSiBc", member);
    }

    [Fact]
    public async Task Videos_load_on_click_and_only_where_the_channel_allows_it()
    {
        var member = await site.SignedInAsync();

        var allowed = await member.GetStringAsync("/journal/the-volley-at-hampden");
        var blocked = await member.GetStringAsync("/journal/seventeen-in-stockholm");

        Assert.Contains("data-video=\"7bXAZfRTZQk\"", allowed);
        Assert.DoesNotContain("<iframe", allowed);
        Assert.DoesNotContain("data-video", blocked);
        Assert.Contains("Watch it on the FIFA channel", blocked);
    }

    [Theory]
    [InlineData("/partners")]
    [InlineData("/partners/join")]
    [InlineData("/partners/bar-mezzala")]
    [InlineData("/journal")]
    [InlineData("/journal/a-turn-with-a-name")]
    public async Task Public_pages_render_in_hebrew(string url) =>
        Assert.Contains("dir=\"rtl\"", await site.Browser().GetStringAsync(url + "?culture=he"));

    [Theory]
    [InlineData("/partners/nobody")]
    [InlineData("/journal/nothing")]
    public async Task Unknown_pages_are_not_found(string url) =>
        Assert.Equal(HttpStatusCode.NotFound, (await site.Browser().GetAsync(url)).StatusCode);

    [Fact]
    public async Task Reloading_changed_content_keeps_ids_and_requests()
    {
        const string ids = "SELECT GROUP_CONCAT(CONCAT(id, ':', slug) ORDER BY id) FROM memorabilia";
        await (await site.SignedInAsync()).PostFormAsync("/members/memorabilia", new() { ["item"] = "winners-medal" });
        var before = await site.ScalarAsync<string>(ids);
        await site.ScalarAsync<int>("UPDATE data_snapshots SET content_hash = 'old' WHERE name = 'club'");

        await site.Services.GetRequiredService<ClubSnapshotLoader>().LoadAsync();

        Assert.Equal(before, await site.ScalarAsync<string>(ids));
        Assert.Equal(1, await site.ScalarAsync<int>(
            "SELECT COUNT(*) FROM memorabilia_requests r JOIN memorabilia i ON i.id = r.item_id WHERE i.slug = 'winners-medal'"));
        Assert.Equal(12, await site.ScalarAsync<int>("SELECT COUNT(*) FROM experiences"));
    }

    private static Dictionary<string, string> PartnerForm(string company) => new()
    {
        ["Input.Company"] = company, ["Input.Category"] = "dining", ["Input.Name"] = "Dana",
        ["Input.Email"] = "dana@partner.test", ["Input.Message"] = "A table <b>for two</b>",
    };
}
