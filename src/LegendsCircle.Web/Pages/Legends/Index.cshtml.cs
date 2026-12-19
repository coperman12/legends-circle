using LegendsCircle.Core.Players;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Legends;

public class IndexModel(IPlayerDirectory directory, TimeProvider clock) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Text { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Position { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Country { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? Decade { get; set; }

    // "page" is a reserved route value in Razor Pages.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public string Culture { get; private set; } = "";
    public IReadOnlyList<PlayerCard> Players { get; private set; } = [];
    public IReadOnlyList<CountryOption> Countries { get; private set; } = [];
    public IReadOnlyList<int> Decades { get; private set; } = [];
    public int Total { get; private set; }
    public int PageCount => (Total + PlayerFilter.PageSize - 1) / PlayerFilter.PageSize;
    public bool IsFiltered => !string.IsNullOrWhiteSpace(Text) || Position is not null || Country is not null || Decade is not null;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Culture = this.CurrentCulture();
        Decades = Enumerable.Range(0, (clock.GetUtcNow().Year - PlayerFilter.FirstDecade) / 10 + 1)
            .Select(i => PlayerFilter.FirstDecade + i * 10).ToList();
        Countries = (await directory.CountriesAsync(cancellationToken)).OrderBy(c => c.Name(Culture), StringComparer.CurrentCulture).ToList();

        // Values that are not on offer are ignored rather than answered with an empty page.
        Position = Positions.All.Contains(Position) ? Position : null;
        Country = Countries.Any(c => c.Code == Country) ? Country : null;
        Decade = Decade is { } decade && Decades.Contains(decade) ? decade : null;
        PageNumber = Math.Clamp(PageNumber, 1, 1000);
        Text = Text is { Length: > 60 } ? Text[..60] : Text;

        (Players, Total) = await directory.SearchAsync(new PlayerFilter(Text, Position, Country, Decade, PageNumber), cancellationToken);
    }

    public string PageUrl(int page) => Url.Page("/Legends/Index", new
    {
        q = string.IsNullOrWhiteSpace(Text) ? null : Text,
        position = Position,
        country = Country,
        decade = Decade,
        p = page == 1 ? (int?)null : page,
    })!;
}
