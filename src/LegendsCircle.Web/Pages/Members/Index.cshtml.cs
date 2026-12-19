using LegendsCircle.Core.Club;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Members;

public class IndexModel(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IExperienceCatalog experiences,
    IPartnerCatalog partners,
    IJournal journal,
    IMemberProfiles profiles) : PageModel
{
    private const int PerSection = 3;

    public AppUser Member { get; private set; } = null!;
    public IReadOnlyList<ExperienceCard> Experiences { get; private set; } = [];
    public IReadOnlyList<Benefit> Benefits { get; private set; } = [];
    public IReadOnlyList<ArticleCard> Articles { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        // The cookie can outlive the account (the demo data is reset every night).
        var member = await users.GetUserAsync(User);
        if (member is null)
        {
            await signIn.SignOutAsync();
            return RedirectToPage("/Account/Login");
        }

        Member = member;
        var culture = this.CurrentCulture();

        // What the member is interested in comes first, each group still in order of date.
        var interests = (await profiles.GetAsync(member.Id, cancellationToken)).Interests;
        var upcoming = await experiences.ListAsync(new ExperienceFilter(), culture, cancellationToken);
        Experiences = upcoming.OrderByDescending(e => interests.Contains(e.Kind)).Take(PerSection).ToList();
        Benefits = await partners.BenefitsAsync(User.BenefitAccess(), culture, PerSection, cancellationToken);
        Articles = await journal.ListAsync(culture, take: PerSection, cancellationToken: cancellationToken);
        return Page();
    }
}
