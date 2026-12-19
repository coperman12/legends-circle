using System.Net;
using LegendsCircle.Core.Players;
using LegendsCircle.Data.Club;
using LegendsCircle.Data.Players;
using Microsoft.Extensions.DependencyInjection;

namespace LegendsCircle.Tests;

public class LegendsTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private IPlayerDirectory Directory => site.Services.GetRequiredService<IPlayerDirectory>();

    private async Task<string[]> SlugsAsync(PlayerFilter filter) =>
        (await Directory.SearchAsync(filter)).Players.Select(p => p.Slug).ToArray();

    [Theory]
    [InlineData("pele", "pele")]
    [InlineData("PELÉ", "pele")]
    [InlineData("פלה", "pele")]
    [InlineData("modric", "luka-modric")]
    public async Task Search_ignores_case_and_accents_in_both_languages(string text, string slug) =>
        Assert.Equal([slug], await SlugsAsync(new PlayerFilter(text)));

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("\\")]
    [InlineData("' OR 1=1 -- ")]
    public async Task Search_treats_special_characters_as_text(string text) => Assert.Empty(await SlugsAsync(new PlayerFilter(text)));

    [Fact]
    public async Task Filters_combine()
    {
        var slugs = await SlugsAsync(new PlayerFilter(Position: "GK", Country: "DE", Decade: 1970));

        Assert.Equal(["sepp-maier"], slugs);
    }

    [Fact]
    public async Task Decade_means_playing_not_being_born()
    {
        var now = await SlugsAsync(new PlayerFilter(Country: "BR", Decade: 2020));
        var fifties = await SlugsAsync(new PlayerFilter(Country: "BR", Decade: 1950));

        Assert.Contains("neymar", now);
        Assert.DoesNotContain("pele", now);
        Assert.Contains("pele", fifties);
    }

    [Fact]
    public async Task Pages_cover_every_player_once()
    {
        var all = new List<string>();
        for (var page = 1; page <= 5; page++)
        {
            all.AddRange(await SlugsAsync(new PlayerFilter(Page: page)));
        }

        Assert.Equal(100, all.Count);
        Assert.Equal(100, all.Distinct().Count());
    }

    [Fact]
    public async Task Directory_page_renders_and_ignores_unknown_filter_values()
    {
        var html = await site.CreateClient().GetStringAsync("/legends?position=XX&country=ZZ&decade=1234&p=-5");

        Assert.Contains("Players: 100", html);
        Assert.Contains("rel=\"license noopener\"", html);
    }

    [Fact]
    public async Task Hebrew_player_page_renders()
    {
        var html = WebUtility.HtmlDecode(await site.CreateClient().GetStringAsync("/legends/lionel-messi?culture=he"));

        Assert.Contains("ליונל מסי", html);
        Assert.Contains("2009, 2010, 2011, 2012, 2015, 2019, 2021, 2023", html);
    }

    [Fact]
    public async Task Career_is_not_sent_to_guests()
    {
        var html = await site.CreateClient().GetStringAsync("/legends/pele");

        Assert.Contains("open to members", html);
        Assert.DoesNotContain("Cosmos", html);
    }

    [Fact]
    public async Task Unknown_player_is_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound, (await site.CreateClient().GetAsync("/legends/nobody")).StatusCode);

    [Theory]
    [InlineData("en")]
    [InlineData("he")]
    public async Task Credits_list_every_photo(string culture)
    {
        var html = await site.CreateClient().GetStringAsync($"/credits?culture={culture}");

        Assert.Equal(100 + ClubSnapshotLoader.ReadMedia().Count, html.Split("class=\"photo-credit\"").Length - 1);
    }

    [Fact]
    public async Task Reloading_changed_data_keeps_player_ids()
    {
        const string ids = "SELECT GROUP_CONCAT(CONCAT(id, ':', slug) ORDER BY id) FROM players WHERE id <= 20";
        var loader = site.Services.GetRequiredService<PlayerSnapshotLoader>();
        var before = await site.ScalarAsync<string>(ids);
        await site.ScalarAsync<int>("UPDATE data_snapshots SET content_hash = 'old' WHERE name = 'players'");

        await loader.LoadAsync();

        Assert.Equal(before, await site.ScalarAsync<string>(ids));
        Assert.Equal(100, await site.ScalarAsync<int>("SELECT COUNT(*) FROM players"));
    }
}
