using Microsoft.Playwright;

namespace LegendsCircle.E2E;

/// <summary>One Chrome for all the tests. It uses the Chrome installed on the machine, so nothing is downloaded.</summary>
public sealed class BrowserFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;

    public IBrowser Browser { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new() { Channel = "chrome", Headless = !Settings.Headed });
    }

    public async Task DisposeAsync()
    {
        await Browser.DisposeAsync();
        _playwright?.Dispose();
    }

    /// <summary>A fresh visitor: no cookies, the given screen width and language.</summary>
    public async Task<Visit> VisitAsync(string culture = "en", int width = 1280)
    {
        var context = await Browser.NewContextAsync(new()
        {
            BaseURL = Settings.BaseUrl,
            ViewportSize = new() { Width = width, Height = width < 700 ? 850 : 900 },
            IsMobile = width < 700,
            HasTouch = width < 700,
            Locale = culture,
        });
        var page = await context.NewPageAsync();
        var visit = new Visit(context, page);
        await page.GotoAsync($"/culture/{culture}?returnUrl=%2F");
        return visit;
    }
}

[CollectionDefinition(Name)]
public sealed class BrowserCollection : ICollectionFixture<BrowserFixture>
{
    public const string Name = "browser";
}

/// <summary>A browser tab that remembers every script error and failed request it saw.</summary>
public sealed class Visit : IAsyncDisposable
{
    private readonly IBrowserContext _context;

    public Visit(IBrowserContext context, IPage page)
    {
        _context = context;
        Page = page;
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                Problems.Add($"console: {message.Text}");
            }
        };
        page.PageError += (_, error) => Problems.Add($"script: {error}");
        page.Response += (_, response) =>
        {
            // Only our own site: fonts and videos come from other hosts.
            if (response.Status >= 500 && response.Url.StartsWith(Settings.BaseUrl, StringComparison.Ordinal))
            {
                Problems.Add($"{response.Status}: {response.Url}");
            }
        };
    }

    public IPage Page { get; }

    public List<string> Problems { get; } = [];

    /// <summary>Opens a page and checks the basics: it loads, nothing breaks, and nothing is wider than the screen.</summary>
    public async Task OpenAsync(string path)
    {
        var response = await Page.GotoAsync(path);
        Assert.True(response is { Status: < 400 }, $"{path} answered {response?.Status}");
        await AssertHealthyAsync(path);
    }

    public async Task AssertHealthyAsync(string what)
    {
        var overflow = await Page.EvaluateAsync<int>("document.documentElement.scrollWidth - window.innerWidth");
        Assert.True(overflow <= 1, $"{what} is {overflow}px wider than the screen");
        Assert.True(Problems.Count == 0, $"{what}: {string.Join(" | ", Problems)}");
    }

    public async Task<string> TextAsync() => await Page.Locator("main").InnerTextAsync();

    public async ValueTask DisposeAsync() => await _context.DisposeAsync();
}
