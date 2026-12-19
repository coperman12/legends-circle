namespace LegendsCircle.Web.Infrastructure;

public sealed class SiteOptions
{
    /// <summary>Where contact form messages are forwarded. Empty: stored in the database only.</summary>
    public string? AdminEmail { get; set; }
}
