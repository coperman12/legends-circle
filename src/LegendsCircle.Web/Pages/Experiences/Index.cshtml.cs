using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Experiences;

public class IndexModel(IExperienceCatalog catalog) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Kind { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? City { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? When { get; set; }

    public bool IsPast => When == "past";
    public bool IsFiltered => Kind is not null || City is not null || IsPast;
    public IReadOnlyList<ExperienceCard> Experiences { get; private set; } = [];
    public IReadOnlyList<CityPoint> Cities { get; private set; } = [];

    /// <summary>What the globe script reads from the page.</summary>
    public object Pins => Cities.Where(c => c.Upcoming > 0).Select(c => new
    {
        name = c.Name,
        lat = c.Latitude,
        lng = c.Longitude,
        url = Url.Page("/Experiences/Index", null, new { city = c.Slug }, null, null, "list"),
        current = c.Slug == City,
    });

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var culture = this.CurrentCulture();
        Cities = await catalog.CitiesAsync(culture, cancellationToken);

        // Values that are not on offer are ignored rather than answered with an empty page.
        Kind = ExperienceKinds.All.Contains(Kind) ? Kind : null;
        City = Cities.Any(c => c.Slug == City) ? City : null;
        Experiences = await catalog.ListAsync(new ExperienceFilter(Kind, City, IsPast), culture, cancellationToken);
    }
}
