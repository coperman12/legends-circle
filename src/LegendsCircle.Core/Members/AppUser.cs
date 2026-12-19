namespace LegendsCircle.Core.Members;

/// <summary>A site account. Plain class: Identity works with it through the Dapper stores.</summary>
public sealed class AppUser
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public bool EmailConfirmed { get; set; }
    public string? PasswordHash { get; set; }
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    public string DisplayName { get; set; } = "";
    public string PreferredCulture { get; set; } = "en";
    public bool LockoutEnabled { get; set; } = true;
    /// <summary>UTC. Identity sees it as a DateTimeOffset through the store.</summary>
    public DateTime? LockoutEndUtc { get; set; }
    public int AccessFailedCount { get; set; }
    /// <summary>Opened with a demo button. Set once, when the account is created.</summary>
    public bool IsDemo { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}
