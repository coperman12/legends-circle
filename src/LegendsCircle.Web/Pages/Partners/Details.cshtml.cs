using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Partners;

public class DetailsModel(IPartnerCatalog catalog) : PageModel
{
    public Partner Partner { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        if (await catalog.FindAsync(slug, User.BenefitAccess(), this.CurrentCulture(), cancellationToken) is not { } partner)
        {
            return NotFound();
        }

        Partner = partner;
        return Page();
    }
}
