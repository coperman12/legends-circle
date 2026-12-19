using LegendsCircle.Core.Localization;

namespace LegendsCircle.Core.Members;

/// <summary>Optional details a member adds. The defaults are what a member without a saved profile gets.</summary>
public sealed class MemberProfile
{
    public string? City { get; set; }
    public string? FavouriteTeamId { get; set; }
    public int? FavouritePlayerId { get; set; }

    /// <summary>Off: booking updates appear on the site only. Account emails are always sent.</summary>
    public bool EmailUpdates { get; set; } = true;

    /// <summary>On: other members see the name on the guest list of an experience.</summary>
    public bool ShowToMembers { get; set; }

    /// <summary>Experience kinds to show first.</summary>
    public IReadOnlyList<string> Interests { get; set; } = [];
}

public sealed record NamedOption(string Id, string NameEn, string NameHe)
{
    public string Name(string culture) => culture == SupportedCultures.Hebrew ? NameHe : NameEn;
}

public interface IMemberProfiles
{
    Task<MemberProfile> GetAsync(string userId, CancellationToken cancellationToken = default);

    Task SaveAsync(string userId, MemberProfile profile, CancellationToken cancellationToken = default);

    /// <summary>Clubs from the players' careers, without national teams.</summary>
    Task<IReadOnlyList<NamedOption>> ClubsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NamedOption>> PlayersAsync(CancellationToken cancellationToken = default);
}
