using System.Security.Claims;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Members;

namespace LegendsCircle.Web.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    public static string DisplayName(this ClaimsPrincipal user) =>
        user.FindFirstValue(AppClaimsPrincipalFactory.DisplayNameClaim) ?? user.Identity?.Name ?? "";

    public static bool IsMember(this ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(AppRole.Admin);

    /// <summary>Signed in with a demo button.</summary>
    public static bool IsDemo(this ClaimsPrincipal user) => user.HasClaim(AppClaimsPrincipalFactory.DemoClaim, "true");

    public static DeskScope DeskScope(this ClaimsPrincipal user) =>
        user.IsDemo() ? Core.Admin.DeskScope.DemoOnly : Core.Admin.DeskScope.Everyone;

    /// <summary>The team sees everything an Inner Circle member sees.</summary>
    public static bool IsInnerCircle(this ClaimsPrincipal user) =>
        user.IsInRole(AppRole.InnerCircle) || user.IsAdmin();

    public static BenefitAccess BenefitAccess(this ClaimsPrincipal user) =>
        user.IsInnerCircle() ? Core.Club.BenefitAccess.InnerCircle
        : user.IsMember() ? Core.Club.BenefitAccess.Member
        : Core.Club.BenefitAccess.None;

    public static string MemberId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("Not signed in.");
}
