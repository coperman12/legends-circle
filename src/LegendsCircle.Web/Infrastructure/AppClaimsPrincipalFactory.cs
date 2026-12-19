using System.Security.Claims;
using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>Adds to the auth cookie what every page asks about: the display name, and whether this is a demo account.</summary>
public sealed class AppClaimsPrincipalFactory(
    UserManager<AppUser> users, RoleManager<AppRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser, AppRole>(users, roles, options)
{
    public const string DisplayNameClaim = "display_name";

    public const string DemoClaim = "demo";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(DisplayNameClaim, user.DisplayName));
        if (user.IsDemo)
        {
            identity.AddClaim(new Claim(DemoClaim, "true"));
        }

        return identity;
    }
}
