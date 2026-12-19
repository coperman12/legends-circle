using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Experiences;

public class DetailsModel(IExperienceCatalog catalog, TimeProvider clock) : PageModel
{
    public Experience Experience { get; private set; } = null!;
    public string Culture { get; private set; } = "";
    public bool IsPast => Experience.IsPast(clock.GetUtcNow());
    public bool DetailsOpen => Experience.DetailsOpenTo(User.IsMember(), User.IsInnerCircle());

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        Culture = this.CurrentCulture();
        if (await catalog.FindAsync(slug, Culture, cancellationToken) is not { } experience)
        {
            return NotFound();
        }

        Experience = experience;
        return Page();
    }
}
