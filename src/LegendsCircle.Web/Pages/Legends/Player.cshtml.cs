using LegendsCircle.Core.Localization;
using LegendsCircle.Core.Players;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Legends;

public class PlayerModel(IPlayerDirectory directory) : PageModel
{
    public PlayerProfile Player { get; private set; } = null!;
    public string Culture { get; private set; } = "";
    public bool IsMember => User.Identity?.IsAuthenticated == true;

    public string ArticleUrl => Culture == SupportedCultures.Hebrew && Player.ArticleHe is not null ? Player.ArticleHe : Player.ArticleEn;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        if (await directory.FindAsync(slug, cancellationToken) is not { } player)
        {
            return NotFound();
        }

        Player = player;
        Culture = this.CurrentCulture();
        return Page();
    }

    /// <summary>"1956–1974", "2023–", or one year for a stay within a season.</summary>
    public static string Years(CareerRow row) =>
        row.FromYear == row.ToYear ? $"{row.FromYear}" : $"{row.FromYear}–{row.ToYear}";
}
