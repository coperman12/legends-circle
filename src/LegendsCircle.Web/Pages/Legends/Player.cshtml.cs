using LegendsCircle.Core.Club;
using LegendsCircle.Core.Localization;
using LegendsCircle.Core.Players;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Legends;

public class PlayerModel(IPlayerDirectory directory, IExperienceCatalog experiences, IJournal journal) : PageModel
{
    public PlayerProfile Player { get; private set; } = null!;
    public string Culture { get; private set; } = "";
    public IReadOnlyList<ExperienceCard> Experiences { get; private set; } = [];
    public IReadOnlyList<ArticleCard> Articles { get; private set; } = [];

    public string ArticleUrl => Culture == SupportedCultures.Hebrew && Player.ArticleHe is not null ? Player.ArticleHe : Player.ArticleEn;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        if (await directory.FindAsync(slug, cancellationToken) is not { } player)
        {
            return NotFound();
        }

        Player = player;
        Culture = this.CurrentCulture();
        Experiences = await experiences.ListAsync(new ExperienceFilter(PlayerId: player.Id), Culture, cancellationToken);
        Articles = await journal.ListAsync(Culture, player.Id, cancellationToken: cancellationToken);
        return Page();
    }

    /// <summary>"1956–1974", "2023–", or one year for a stay within a season.</summary>
    public static string Years(CareerRow row) =>
        row.FromYear == row.ToYear ? $"{row.FromYear}" : $"{row.FromYear}–{row.ToYear}";
}
