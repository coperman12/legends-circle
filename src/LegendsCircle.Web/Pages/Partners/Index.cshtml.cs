using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Partners;

public class IndexModel(IPartnerCatalog catalog) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Category { get; set; }

    public IReadOnlyList<PartnerCard> Partners { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Category = PartnerCategories.All.Contains(Category) ? Category : null;
        Partners = await catalog.ListAsync(Category, this.CurrentCulture(), cancellationToken);
    }
}
