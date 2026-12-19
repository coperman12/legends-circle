using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages.Journal;

public class IndexModel(IJournal journal) : PageModel
{
    public IReadOnlyList<ArticleCard> Articles { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Articles = await journal.ListAsync(this.CurrentCulture(), cancellationToken: cancellationToken);
}
