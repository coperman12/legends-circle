using LegendsCircle.Core.Localization;
using Microsoft.AspNetCore.Localization;

namespace LegendsCircle.Web.Infrastructure;

public static class CultureEndpoints
{
    /// <summary>GET /culture/{culture}?returnUrl=... stores the language in a cookie and goes back.</summary>
    public static void MapCultureSwitch(this IEndpointRouteBuilder app)
    {
        app.MapGet("/culture/{culture}", (string culture, string? returnUrl, HttpContext context) =>
        {
            if (!SupportedCultures.IsSupported(culture))
            {
                return Results.NotFound();
            }

            context.Response.RememberCulture(culture.ToLowerInvariant());

            // Only local paths, so the switcher cannot be used as an open redirect.
            var target = IsLocalUrl(returnUrl) ? returnUrl! : "/";
            return Results.LocalRedirect(target);
        });
    }

    public static void RememberCulture(this HttpResponse response, string culture) =>
        response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, HttpOnly = true, SameSite = SameSiteMode.Lax });

    private static bool IsLocalUrl(string? url) =>
        !string.IsNullOrEmpty(url)
        && url[0] == '/'
        && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'));
}
