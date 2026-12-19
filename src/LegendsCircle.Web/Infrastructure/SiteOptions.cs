namespace LegendsCircle.Web.Infrastructure;

public sealed class SiteOptions
{
    /// <summary>Where contact form messages are forwarded. Empty: stored in the database only.</summary>
    public string? AdminEmail { get; set; }

    /// <summary>Buttons that open a demo account without signing up, with a nightly clean-up.</summary>
    public bool DemoAccounts { get; set; }

    /// <summary>Off while there is no mail server: an address could not be confirmed, so the account would be useless.</summary>
    public bool RegistrationOpen { get; set; } = true;
}
