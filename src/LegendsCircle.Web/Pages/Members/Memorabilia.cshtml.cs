using LegendsCircle.Core.Club;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace LegendsCircle.Web.Pages.Members;

[EnableRateLimiting(RateLimits.Forms)]
public class MemorabiliaModel(IMemorabiliaCatalog catalog, AdminNotifier notifier) : PageModel
{
    public IReadOnlyList<MemorabiliaItem> Items { get; private set; } = [];

    [TempData]
    public bool ItemRequested { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Items = await catalog.ListAsync(User.MemberId(), this.CurrentCulture(), cancellationToken);

    public async Task<IActionResult> OnPostAsync(string item, CancellationToken cancellationToken)
    {
        switch (await catalog.RequestAsync(item, User.MemberId(), cancellationToken))
        {
            case MemorabiliaRequestResult.UnknownItem:
                return NotFound();
            case MemorabiliaRequestResult.Added:
                await notifier.SendAsync($"Memorabilia request: {item}", $"{User.DisplayName()} <{User.Identity!.Name}> asked about {item}.", cancellationToken);
                break;
        }

        ItemRequested = true;
        return RedirectToPage();
    }
}
