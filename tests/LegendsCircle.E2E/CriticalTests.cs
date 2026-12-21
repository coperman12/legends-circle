namespace LegendsCircle.E2E;

/// <summary>
/// The site is up and every public page opens, in both languages. When one of these fails after a deploy,
/// deploy/check.sh puts the previous version back. Looks only: layout and script errors are for PagesTests.
/// </summary>
[Collection(BrowserCollection.Name)]
[Trait("Category", "Deploy")]
[Trait("Category", "Regression")]
[Trait("Severity", "Critical")]
public sealed class CriticalTests(BrowserFixture browser)
{
    private static readonly string[] Pages =
    [
        "/", "/experiences", "/legends", "/journal", "/partners", "/donate", "/about", "/contact", "/privacy", "/terms",
        "/credits", "/account/login", "/account/register",
    ];

    [Fact]
    public async Task The_site_is_healthy()
    {
        await using var visit = await browser.VisitAsync();
        var health = await visit.Page.APIRequest.GetAsync("/health");

        Assert.Equal(200, health.Status);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("he")]
    public async Task Every_public_page_opens(string culture)
    {
        await using var visit = await browser.VisitAsync(culture);

        foreach (var path in Pages)
        {
            var response = await visit.Page.GotoAsync(path);
            Assert.True(response is { Status: < 400 }, $"{path} answered {response?.Status}");
            Assert.Equal(1, await visit.Page.Locator("main h1").CountAsync());
        }

        await visit.Page.GotoAsync("/account/login");
        Assert.Equal(1, await visit.Page.Locator("#Input_Email").CountAsync());
    }
}
