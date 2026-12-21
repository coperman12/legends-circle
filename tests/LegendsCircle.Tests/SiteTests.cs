using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LegendsCircle.Tests;

public class SiteTests(SiteTests.NoDatabaseFactory factory) : IClassFixture<SiteTests.NoDatabaseFactory>
{
    /// <summary>Runs the site without a database, whatever the machine's environment says.</summary>
    public sealed class NoDatabaseFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:LegendsCircle", "");
            builder.UseSetting("Stripe:SecretKey", "");
        }
    }

    private HttpClient CreateClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Home_renders_with_demo_banner_and_noindex()
    {
        var response = await CreateClient().GetAsync("/");

        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Not affiliated with any player, club or league", html);
        Assert.Contains("noindex", html);
        Assert.Equal("noindex, nofollow", response.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    public async Task Pages_have_a_link_preview_with_an_image_that_exists()
    {
        var client = CreateClient();
        var html = await client.GetStringAsync("/styleguide");

        Assert.Contains("<meta property=\"og:image\" content=\"http://localhost/img/og-image.jpg\" />", html);
        Assert.Contains("<meta property=\"og:url\" content=\"http://localhost/styleguide\" />", html);
        Assert.Contains("<meta name=\"twitter:card\" content=\"summary_large_image\" />", html);
        var image = await client.GetAsync("/img/og-image.jpg");
        image.EnsureSuccessStatusCode();
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Hebrew_renders_right_to_left()
    {
        var html = await CreateClient().GetStringAsync("/?culture=he");

        Assert.Contains("dir=\"rtl\"", html);
        Assert.Contains("lang=\"he\"", html);
        Assert.Contains("המקום שבו אוהדים פוגשים את האגדות", html);
    }

    [Fact]
    public async Task English_is_the_default()
    {
        var html = await CreateClient().GetStringAsync("/");

        Assert.Contains("dir=\"ltr\"", html);
        Assert.Contains("Where fans meet the legends", html);
    }

    [Fact]
    public async Task Culture_switch_sets_cookie_and_redirects_back()
    {
        var response = await CreateClient().GetAsync("/culture/he?returnUrl=%2Fstyleguide");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/styleguide", response.Headers.Location?.OriginalString);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.Contains("c%3Dhe"));
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    public async Task Culture_switch_ignores_external_return_urls(string returnUrl)
    {
        var response = await CreateClient().GetAsync($"/culture/en?returnUrl={Uri.EscapeDataString(returnUrl)}");

        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Unknown_culture_is_not_found()
    {
        var response = await CreateClient().GetAsync("/culture/fr");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Style_guide_renders()
    {
        var response = await CreateClient().GetAsync("/styleguide");

        response.EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData("/about")]
    [InlineData("/contact")]
    [InlineData("/privacy")]
    [InlineData("/terms")]
    [InlineData("/account/register")]
    [InlineData("/account/login")]
    [InlineData("/account/forgot-password")]
    [InlineData("/account/resend-confirmation")]
    [InlineData("/account/check-email")]
    public async Task Public_pages_render_in_both_languages(string path)
    {
        foreach (var culture in new[] { "en", "he" })
        {
            var response = await CreateClient().GetAsync($"{path}?culture={culture}");

            response.EnsureSuccessStatusCode();
            Assert.Contains($"lang=\"{culture}\"", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public void Both_languages_have_the_same_texts()
    {
        static string[] Keys(string file) => System.Xml.Linq.XDocument.Load(file).Root!
            .Elements("data").Select(d => d.Attribute("name")!.Value).Order().ToArray();
        var resources = Path.Combine(RepositoryRoot.Path, "src", "LegendsCircle.Web", "Resources");
        Assert.Equal(Keys(Path.Combine(resources, "SharedResource.resx")), Keys(Path.Combine(resources, "SharedResource.he.resx")));
    }

    [Fact]
    public async Task Missing_page_returns_designed_404()
    {
        var response = await CreateClient().GetAsync("/no-such-page");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("This page is offside", await response.Content.ReadAsStringAsync());
    }
}
