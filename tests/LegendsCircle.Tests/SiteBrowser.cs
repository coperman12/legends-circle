using System.Text.RegularExpressions;
using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace LegendsCircle.Tests;

/// <summary>What a visitor does with a browser.</summary>
internal static partial class SiteBrowser
{
    public const string Password = "eleven players";

    public static HttpClient Browser(this MySqlSiteFactory site) =>
        site.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Opens the page, then posts its form with the antiforgery token from it.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient browser, string url, Dictionary<string, string> form)
    {
        form["__RequestVerificationToken"] = TokenIn(await browser.GetStringAsync(url));
        return await browser.PostAsync(url, new FormUrlEncodedContent(form));
    }

    public static string TokenIn(string html) => AntiforgeryToken().Match(html).Groups[1].Value;

    /// <summary>A browser signed in as a new member, with extra roles if asked.</summary>
    public static async Task<HttpClient> SignedInAsync(this MySqlSiteFactory site, params string[] roles) =>
        await site.SignInAsync(await site.NewMemberAsync(roles: roles));

    /// <summary>A confirmed account. Returns its email.</summary>
    public static async Task<string> NewMemberAsync(this MySqlSiteFactory site, string name = "Dana Fan", string culture = "en", params string[] roles)
    {
        var email = $"fan-{Guid.NewGuid():N}@legends.test";
        using var scope = site.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { Email = email, DisplayName = name, PreferredCulture = culture, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        Assert.True((await users.AddToRolesAsync(user, [AppRole.Member, .. roles])).Succeeded);
        return email;
    }

    public static async Task<HttpClient> SignInAsync(this MySqlSiteFactory site, string email)
    {
        var browser = site.Browser();
        var response = await browser.PostFormAsync("/account/login", new() { ["Input.Email"] = email, ["Input.Password"] = Password });
        Assert.Equal("/members", response.Headers.Location?.OriginalString);
        return browser;
    }

    /// <summary>The page as a reader sees it, without HTML entities.</summary>
    public static async Task<string> ReadAsync(this HttpClient browser, string url) =>
        System.Net.WebUtility.HtmlDecode(await browser.GetStringAsync(url));

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
