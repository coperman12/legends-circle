using System.Net;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Members;
using Microsoft.Extensions.DependencyInjection;

namespace LegendsCircle.Tests;

public class ExperienceTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private IExperienceCatalog Catalog => site.Services.GetRequiredService<IExperienceCatalog>();

    private async Task<string[]> SlugsAsync(ExperienceFilter filter) =>
        (await Catalog.ListAsync(filter, "en")).Select(e => e.Slug).ToArray();

    [Fact]
    public async Task Upcoming_starts_with_the_soonest_and_ends_with_the_ones_without_a_date()
    {
        var upcoming = await Catalog.ListAsync(new ExperienceFilter(), "en");

        Assert.Equal(10, upcoming.Count);
        Assert.Equal(["new-york-screening", "cape-town-match"], upcoming.Where(e => e.IsComingSoon).Select(e => e.Slug));
        Assert.All(upcoming.TakeLast(2), e => Assert.True(e.IsComingSoon));
        var dates = upcoming.SkipLast(2).Select(e => e.StartsAtUtc!.Value).ToArray();
        Assert.Equal(dates.Order(), dates);
        Assert.All(dates, d => Assert.True(d > DateTime.UtcNow));
    }

    [Fact]
    public async Task Past_shows_the_latest_first() =>
        Assert.Equal(["lisbon-by-the-water", "turin-stadium-walk"], await SlugsAsync(new ExperienceFilter(Past: true)));

    [Fact]
    public async Task Filters_combine()
    {
        Assert.Equal(["maracana-morning"], await SlugsAsync(new ExperienceFilter(Kind: "tour", City: "rio")));
        Assert.Empty(await SlugsAsync(new ExperienceFilter(Kind: "dinner", City: "rio")));
    }

    [Theory]
    [InlineData("a-quiet-evening-in-kobe", "18:30")]
    [InlineData("asado-in-la-boca", "20:00")]
    [InlineData("north-london-legends", "15:00")]
    public async Task Start_time_is_the_clock_in_the_host_city(string slug, string time)
    {
        var experience = await Catalog.FindAsync(slug, "en");

        Assert.Equal(time, experience!.StartsAtLocal!.Value.ToString("HH:mm"));
    }

    [Fact]
    public async Task Guests_see_the_teaser_but_not_the_time_venue_or_programme()
    {
        var html = await site.Browser().GetStringAsync("/experiences/the-back-line-dinner");

        Assert.Contains("Paolo Maldini", html);
        Assert.Contains("open to members", html);
        Assert.DoesNotContain("19:30", html);
        Assert.DoesNotContain("The Glass Room", html);
        Assert.DoesNotContain("aperitivo", html);
    }

    [Fact]
    public async Task Members_see_everything()
    {
        var html = await (await site.SignedInAsync()).GetStringAsync("/experiences/the-back-line-dinner");

        Assert.Contains("19:30", html);
        Assert.Contains("The Glass Room", html);
        Assert.Contains("aperitivo", html);
    }

    [Fact]
    public async Task Inner_circle_details_stay_hidden_from_other_members()
    {
        const string url = "/experiences/asado-in-la-boca";

        var member = await (await site.SignedInAsync()).GetStringAsync(url);
        var inner = await (await site.SignedInAsync(AppRole.InnerCircle)).GetStringAsync(url);

        Assert.Contains("open to the Inner Circle", member);
        Assert.DoesNotContain("Patio de la Ribera", member);
        Assert.Contains("Patio de la Ribera", inner);
    }

    [Fact]
    public async Task List_page_ignores_unknown_filters_and_gives_the_globe_its_cities()
    {
        var html = await site.Browser().GetStringAsync("/experiences?kind=opera&city=atlantis&when=never");

        Assert.Contains("Experiences: 10", html);
        Assert.Contains("id=\"globe-pins\"", html);
        Assert.Contains("\"url\":\"/experiences?city=kobe#list\"", html);
        // Lisbon only has a past experience.
        Assert.DoesNotContain("\"url\":\"/experiences?city=lisbon#list\"", html);
    }

    [Fact]
    public async Task Hebrew_pages_render()
    {
        var list = WebUtility.HtmlDecode(await site.Browser().GetStringAsync("/experiences?culture=he"));
        var soon = WebUtility.HtmlDecode(await site.Browser().GetStringAsync("/experiences/cape-town-match?culture=he"));

        Assert.Contains("ארוחת הקו האחורי", list);
        Assert.Contains("למרגלות הר השולחן", soon);
    }

    [Fact]
    public async Task Unknown_experience_is_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound, (await site.Browser().GetAsync("/experiences/nothing")).StatusCode);

    [Fact]
    public async Task A_player_page_links_to_the_experiences_he_hosts()
    {
        var html = await site.Browser().GetStringAsync("/legends/zico");

        Assert.Contains("/experiences/maracana-morning", html);
        Assert.DoesNotContain("/experiences/the-back-line-dinner", html);
    }
}
