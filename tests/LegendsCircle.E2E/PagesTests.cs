namespace LegendsCircle.E2E;

/// <summary>Every public page, in both languages, on a phone and on a computer. Read only.</summary>
[Collection(BrowserCollection.Name)]
[Trait("Category", "Deploy")]
[Trait("Category", "Regression")]
public sealed class PagesTests(BrowserFixture browser)
{
    private static readonly string[] Pages =
    [
        "/", "/experiences", "/legends", "/journal", "/partners", "/partners/join", "/donate", "/about", "/contact",
        "/privacy", "/terms", "/credits", "/account/login", "/account/register", "/account/forgot-password",
    ];

    public static TheoryData<string, int> Screens => new() { { "en", 1280 }, { "en", 390 }, { "he", 1280 }, { "he", 390 } };

    [Theory]
    [MemberData(nameof(Screens))]
    public async Task Public_pages_load_without_errors(string culture, int width)
    {
        await using var visit = await browser.VisitAsync(culture, width);

        foreach (var path in Pages)
        {
            await visit.OpenAsync(path);
            Assert.Equal(culture, await visit.Page.GetAttributeAsync("html", "lang"));
            Assert.Equal(culture == "he" ? "rtl" : "ltr", await visit.Page.GetAttributeAsync("html", "dir"));
        }

        // One of each kind of detail page, found the way a visitor finds it.
        foreach (var (list, prefix) in new[] { ("/legends", "/legends/"), ("/experiences", "/experiences/"), ("/journal", "/journal/"), ("/partners", "/partners/") })
        {
            await visit.OpenAsync(list);
            var href = await visit.Page.Locator($"main a[href^='{prefix}']:not([href='{prefix}join'])").First.GetAttributeAsync("href");
            Assert.False(string.IsNullOrEmpty(href), $"{list} links to no {prefix} page");
            await visit.OpenAsync(href!);
        }
    }

    [Fact]
    public async Task Unknown_pages_and_the_members_area_answer_correctly()
    {
        await using var visit = await browser.VisitAsync();

        var missing = await visit.Page.GotoAsync("/no-such-page");
        Assert.Equal(404, missing!.Status);
        await visit.Page.GotoAsync("/members");
        Assert.StartsWith($"{Settings.BaseUrl}/account/login", visit.Page.Url);
        var admin = await visit.Page.GotoAsync("/admin");
        Assert.StartsWith($"{Settings.BaseUrl}/account/login", visit.Page.Url);
        Assert.True(admin!.Ok);
        var health = await visit.Page.APIRequest.GetAsync("/health");
        Assert.Equal(200, health.Status);
    }
}
