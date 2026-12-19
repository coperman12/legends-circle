using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LegendsCircle.Web.Pages;

[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public class ErrorModel : PageModel
{
    public int? Code { get; private set; }

    public void OnGet(int? code)
    {
        Code = code;
        if (code is not null)
        {
            Response.StatusCode = code.Value;
        }
    }
}
