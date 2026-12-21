using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace LegendsCircle.E2E;

/// <summary>
/// The life of an account: register, confirm, sign in, ask to join an experience, cancel, delete the account.
/// Signing up, in and out of existence is critical: when it breaks after a deploy, the previous version comes back.
/// It runs on the live site after each deploy too, with an address on a reserved domain that never gets mail,
/// and whatever happens the account is gone at the end.
/// </summary>
[Collection(BrowserCollection.Name)]
public sealed partial class AccountJourneyTests(BrowserFixture browser)
{
    private const string CheckDomain = "@deploy-check.invalid";

    [Fact]
    [Trait("Category", "Deploy")]
    [Trait("Category", "Regression")]
    [Trait("Severity", "Critical")]
    public async Task Register_confirm_sign_in_and_delete()
    {
        var (email, password) = NewCheckAccount();
        try
        {
            await using var visit = await browser.VisitAsync();
            await RegisterAndConfirmAsync(visit, email, password);
            await SignInAsync(visit, email, password);
            Assert.EndsWith("/members", visit.Page.Url);

            await DeleteAccountAsync(visit, password);
            await SignInAsync(visit, email, password);
            Assert.Contains("The email or password is incorrect", await visit.TextAsync());
        }
        finally
        {
            // A check that stopped half way must not leave an account on the live site.
            await Settings.RunAsync(Settings.CleanupCommand);
        }
    }

    [Fact]
    [Trait("Category", "Deploy")]
    [Trait("Category", "Regression")]
    public async Task Ask_to_join_an_experience_and_cancel()
    {
        var (email, password) = NewCheckAccount();
        try
        {
            await using var visit = await browser.VisitAsync();
            await RegisterAndConfirmAsync(visit, email, password);
            await SignInAsync(visit, email, password);

            var (slug, title) = await AskToJoinAsync(visit);
            Assert.Contains("Your request is with the team", await visit.TextAsync());
            await visit.OpenAsync("/members/experiences");
            Assert.Contains(title, await visit.TextAsync());

            await visit.OpenAsync($"/experiences/{slug}");
            await visit.Page.Locator("details.confirm summary").ClickAsync();
            await visit.Page.GetByRole(AriaRole.Button, new() { Name = "Yes, cancel" }).ClickAsync();
            Assert.Contains("Cancelled.", await visit.TextAsync());

            await DeleteAccountAsync(visit, password);
        }
        finally
        {
            await Settings.RunAsync(Settings.CleanupCommand);
        }
    }

    private static (string Email, string Password) NewCheckAccount() =>
        ($"check-{Guid.NewGuid():N}{CheckDomain}", $"Check-{Guid.NewGuid():N}");

    private static async Task RegisterAndConfirmAsync(Visit visit, string email, string password)
    {
        await RegisterAsync(visit, "Deploy Check", email, password);
        var link = (await Settings.RunAsync(Settings.LinkCommand.Replace("{email}", email)))
            .Split('\n').Single(l => l.StartsWith("/account/confirm-email", StringComparison.Ordinal));
        await visit.OpenAsync(link);
        Assert.Contains("Your email is confirmed", await visit.TextAsync());
    }

    private static async Task DeleteAccountAsync(Visit visit, string password)
    {
        await visit.OpenAsync("/members/profile");
        await visit.Page.GetByRole(AriaRole.Link, new() { Name = "Delete my account" }).ClickAsync();
        await visit.Page.FillAsync("#Password", password);
        await visit.Page.CheckAsync("input[name=Confirm]");
        await visit.Page.Locator("main form button[type=submit]").ClickAsync();
        await visit.Page.WaitForURLAsync("**/account/deleted");
        await visit.AssertHealthyAsync("/account/deleted");
    }

    [Fact]
    [Trait("Category", "Regression")]
    public async Task The_confirmation_email_arrives_and_its_link_works()
    {
        Assert.NotNull(Settings.MailpitUrl);
        var email = $"e2e-{Guid.NewGuid():N}@legends.test";
        var password = $"E2e-{Guid.NewGuid():N}";
        await using var visit = await browser.VisitAsync("he");
        await RegisterAsync(visit, "בדיקת מייל", email, password);

        var link = await ConfirmationLinkFromMailAsync(visit.Page.APIRequest, email);
        await visit.OpenAsync(link);
        await SignInAsync(visit, email, password);
        Assert.EndsWith("/members", visit.Page.Url);

        await visit.OpenAsync("/members/delete-account");
        await visit.Page.FillAsync("#Password", password);
        await visit.Page.CheckAsync("input[name=Confirm]");
        await visit.Page.Locator("main form button[type=submit]").ClickAsync();
        await visit.Page.WaitForURLAsync("**/account/deleted");
        Assert.Contains("החשבון נמחק", await visit.TextAsync());
    }

    private static async Task RegisterAsync(Visit visit, string name, string email, string password)
    {
        await visit.OpenAsync("/account/register");
        await visit.Page.FillAsync("#Input_DisplayName", name);
        await visit.Page.FillAsync("#Input_Email", email);
        await visit.Page.FillAsync("#Input_Password", password);
        await visit.Page.CheckAsync("#Input_AcceptTerms");
        await visit.Page.Locator("form:has(#Input_Email) button[type=submit]").ClickAsync();
        await visit.Page.WaitForURLAsync("**/account/check-email");
        await visit.AssertHealthyAsync("/account/check-email");
    }

    private static async Task SignInAsync(Visit visit, string email, string password)
    {
        await visit.OpenAsync("/account/login");
        await visit.Page.FillAsync("#Input_Email", email);
        await visit.Page.FillAsync("#Input_Password", password);
        await visit.Page.Locator("form:has(#Input_Email) button[type=submit]").ClickAsync();
        await visit.Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    /// <summary>Opens experiences in order until one takes requests, and asks to join it.</summary>
    private static async Task<(string Slug, string Title)> AskToJoinAsync(Visit visit)
    {
        await visit.OpenAsync("/experiences");
        var links = await visit.Page.Locator("main a[href^='/experiences/']")
            .EvaluateAllAsync<string[]>("links => [...new Set(links.map(a => a.getAttribute('href')))]");
        foreach (var href in links)
        {
            await visit.OpenAsync(href);
            var join = visit.Page.GetByRole(AriaRole.Button, new() { Name = "Ask to join", Exact = true });
            if (await join.CountAsync() == 0)
            {
                continue;
            }

            var title = (await visit.Page.Locator("h1").InnerTextAsync()).Trim();
            await join.ClickAsync();
            await visit.Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            return (href["/experiences/".Length..], title);
        }

        throw new InvalidOperationException("No experience takes requests right now.");
    }

    /// <summary>Mailpit's API: the newest message to the address, and the confirmation link in it.</summary>
    private static async Task<string> ConfirmationLinkFromMailAsync(IAPIRequestContext api, string email)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var search = await api.GetAsync($"{Settings.MailpitUrl}/api/v1/search?query={Uri.EscapeDataString("to:" + email)}");
            using var found = JsonDocument.Parse(await search.TextAsync());
            var messages = found.RootElement.GetProperty("messages");
            if (messages.GetArrayLength() > 0)
            {
                var id = messages[0].GetProperty("ID").GetString();
                var message = await api.GetAsync($"{Settings.MailpitUrl}/api/v1/message/{id}");
                using var body = JsonDocument.Parse(await message.TextAsync());
                var text = body.RootElement.GetProperty("Text").GetString()!;
                return new Uri(ConfirmLink().Match(text).Value).PathAndQuery;
            }

            await Task.Delay(500);
        }

        throw new InvalidOperationException($"No email reached {email}.");
    }

    [GeneratedRegex(@"https?://\S+/account/confirm-email\?\S+")]
    private static partial Regex ConfirmLink();
}
