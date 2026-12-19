using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Members;

public class BenefitsModel(IPartnerCatalog partners) : PageModel
{
    public IReadOnlyList<Benefit> Benefits { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Benefits = await partners.BenefitsAsync(User.BenefitAccess(), this.CurrentCulture(), cancellationToken: cancellationToken);
}
