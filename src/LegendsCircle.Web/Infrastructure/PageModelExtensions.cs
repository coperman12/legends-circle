using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Infrastructure;

public static class PageModelExtensions
{
    public static string CurrentCulture(this PageModel _) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    /// <summary>Absolute link to a page, for emails.</summary>
    public static string AbsolutePage(this PageModel page, string pageName, object? values = null) =>
        page.Url.Page(pageName, pageHandler: null, values: values, protocol: page.Request.Scheme)
        ?? throw new InvalidOperationException($"No route for page {pageName}");
}
