using LegendsCircle.Core.Media;

namespace LegendsCircle.Core.Club;

public static class PartnerCategories
{
    public static readonly IReadOnlyList<string> All = ["hotels", "dining", "travel", "brands", "culture"];
}

public class PartnerCard : CreditedPhoto
{
    public int Id { get; init; }
    public string Slug { get; init; } = "";
    public string Category { get; init; } = "";
    public string Name { get; init; } = "";
    public string Place { get; init; } = "";
    public string Summary { get; init; } = "";
}

public sealed class Partner : PartnerCard
{
    public string Body { get; init; } = "";
    public IReadOnlyList<Benefit> Benefits { get; set; } = [];
}

public sealed class Benefit
{
    public string PartnerSlug { get; init; } = "";
    public string PartnerName { get; init; } = "";
    public string Title { get; init; } = "";
    public string Details { get; init; } = "";
    public bool InnerCircleOnly { get; init; }
    public DateTime ValidUntil { get; init; }

    /// <summary>Null when the viewer may not use it: the code never leaves the database in that case.</summary>
    public string? Code { get; init; }
}

/// <summary>What the viewer may redeem.</summary>
public enum BenefitAccess
{
    None,
    Member,
    InnerCircle,
}

public sealed record PartnerRequest(string Company, string Name, string Email, string Category, string Message, string Culture);

public interface IPartnerCatalog
{
    Task<IReadOnlyList<PartnerCard>> ListAsync(string? category, string culture, CancellationToken cancellationToken = default);

    Task<Partner?> FindAsync(string slug, BenefitAccess access, string culture, CancellationToken cancellationToken = default);

    /// <summary>Benefits that have not expired, the ones that end first on top.</summary>
    Task<IReadOnlyList<Benefit>> BenefitsAsync(BenefitAccess access, string culture, int take = 100, CancellationToken cancellationToken = default);

    Task<int> AddRequestAsync(PartnerRequest request, CancellationToken cancellationToken = default);
}
