using Microsoft.Playwright;

namespace LegendsCircle.E2E;

/// <summary>The two buttons that open a demo account. Each test deletes the account it opened.</summary>
[Collection(BrowserCollection.Name)]
[Trait("Category", "Deploy")]
[Trait("Category", "Regression")]
public sealed class DemoTests(BrowserFixture browser)
{
    [Theory]
    [InlineData("member", "/members", "en")]
    [InlineData("admin", "/admin", "he")]
    public async Task A_visitor_enters_without_signing_up_and_can_leave(string role, string landing, string culture)
    {
        await using var visit = await browser.VisitAsync(culture, culture == "he" ? 390 : 1280);
        await visit.OpenAsync("/account/login");
        var button = visit.Page.Locator($"button[name=role][value={role}]");
        Assert.True(await button.CountAsync() == 1, "No demo button. Locally, set DEMO_ACCOUNTS=true in .env.");

        await button.ClickAsync();
        await visit.Page.WaitForURLAsync($"**{landing}");
        await visit.AssertHealthyAsync(landing);
        foreach (var path in role == "admin"
                     ? new[] { "/admin/bookings", "/admin/members", "/admin/inbox", "/admin/audit", "/admin/donations" }
                     : new[] { "/members/experiences", "/members/benefits", "/members/memorabilia", "/members/notifications", "/members/profile" })
        {
            await visit.OpenAsync(path);
        }

        await visit.OpenAsync("/members/delete-account");
        Assert.Equal(0, await visit.Page.Locator("#Password").CountAsync());
        await visit.Page.CheckAsync("input[name=Confirm]");
        await visit.Page.Locator("main form button[type=submit]").ClickAsync();
        await visit.Page.WaitForURLAsync("**/account/deleted");
    }
}
