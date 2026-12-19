using System.ComponentModel.DataAnnotations;
using System.Globalization;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Localization;
using LegendsCircle.Core.Members;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.RateLimiting;

namespace LegendsCircle.Web.Pages.Members;

[EnableRateLimiting(RateLimits.Forms)]
public class ProfileModel(UserManager<AppUser> users, SignInManager<AppUser> signIn, IMemberProfiles profiles) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public IReadOnlyList<SelectListItem> Clubs { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Players { get; private set; } = [];

    [TempData]
    public bool Saved { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (await users.GetUserAsync(User) is not { } member)
        {
            return Challenge();
        }

        var profile = await profiles.GetAsync(member.Id, cancellationToken);
        Input = new InputModel
        {
            DisplayName = member.DisplayName,
            Language = member.PreferredCulture,
            City = profile.City,
            Club = profile.FavouriteTeamId,
            Player = profile.FavouritePlayerId?.ToString(CultureInfo.InvariantCulture),
            Interests = [.. profile.Interests],
            EmailUpdates = profile.EmailUpdates,
            ShowToMembers = profile.ShowToMembers,
        };
        await LoadOptionsAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (await users.GetUserAsync(User) is not { } member)
        {
            return Challenge();
        }

        await LoadOptionsAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Values that are not on the lists are dropped: only an edited form can send them.
        member.DisplayName = Input.DisplayName.Trim();
        member.PreferredCulture = SupportedCultures.IsSupported(Input.Language) ? Input.Language.ToLowerInvariant() : member.PreferredCulture;
        var player = Players.Any(p => p.Value == Input.Player) ? int.Parse(Input.Player!, CultureInfo.InvariantCulture) : (int?)null;
        var result = await users.UpdateAsync(member);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Errors.First().Description);
            return Page();
        }

        await profiles.SaveAsync(member.Id, new MemberProfile
        {
            City = string.IsNullOrWhiteSpace(Input.City) ? null : Input.City.Trim(),
            FavouriteTeamId = Clubs.Any(c => c.Value == Input.Club) ? Input.Club : null,
            FavouritePlayerId = player,
            Interests = [.. ExperienceKinds.All.Intersect(Input.Interests)],
            EmailUpdates = Input.EmailUpdates,
            ShowToMembers = Input.ShowToMembers,
        }, cancellationToken);

        // The name is in the sign-in cookie, the language in its own.
        await signIn.RefreshSignInAsync(member);
        Response.RememberCulture(member.PreferredCulture);
        Saved = true;
        return RedirectToPage();
    }

    private async Task LoadOptionsAsync(CancellationToken cancellationToken)
    {
        Clubs = Options(await profiles.ClubsAsync(cancellationToken));
        Players = Options(await profiles.PlayersAsync(cancellationToken));
    }

    private List<SelectListItem> Options(IReadOnlyList<NamedOption> options)
    {
        var culture = this.CurrentCulture();
        return options
            .Select(o => new SelectListItem(o.Name(culture), o.Id))
            .OrderBy(o => o.Text, StringComparer.CurrentCulture)
            .ToList();
    }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Validation.Required")]
        [StringLength(100, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Field.Name")]
        public string DisplayName { get; set; } = "";

        [Display(Name = "Lang.Label")]
        public string Language { get; set; } = SupportedCultures.Default;

        [StringLength(100, ErrorMessage = "Validation.MaxLength")]
        [Display(Name = "Profile.City")]
        public string? City { get; set; }

        [Display(Name = "Profile.Club")]
        public string? Club { get; set; }

        [Display(Name = "Profile.Player")]
        public string? Player { get; set; }

        public List<string> Interests { get; set; } = [];

        public bool EmailUpdates { get; set; } = true;

        public bool ShowToMembers { get; set; }
    }
}
