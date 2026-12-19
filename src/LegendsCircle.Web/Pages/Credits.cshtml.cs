using LegendsCircle.Core.Media;
using LegendsCircle.Core.Players;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages;

public class CreditsModel(IPlayerDirectory directory, IMediaCredits media) : PageModel
{
    public IReadOnlyList<PlayerCard> Photos { get; private set; } = [];
    public IReadOnlyList<MediaCredit> OtherPhotos { get; private set; } = [];
    public string Culture { get; private set; } = "";

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Culture = this.CurrentCulture();
        Photos = await directory.PhotosAsync(cancellationToken);
        OtherPhotos = await media.ListAsync(cancellationToken);
    }
}
