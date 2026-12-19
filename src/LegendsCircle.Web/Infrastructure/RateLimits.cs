namespace LegendsCircle.Web.Infrastructure;

public static class RateLimits
{
    /// <summary>Policy for pages with forms. Only what is sent counts, viewing the page does not.</summary>
    public const string Forms = "forms";
}
