using LegendsCircle.Core.Media;
using LegendsCircle.Core.Players;

namespace LegendsCircle.Core.Club;

public static class ExperienceKinds
{
    public static readonly IReadOnlyList<string> All = ["dinner", "match", "tour", "screening"];
}

public sealed record ExperienceFilter(string? Kind = null, string? City = null, bool Past = false, int? PlayerId = null, int Take = 100);

public class ExperienceCard : CreditedPhoto
{
    public int Id { get; init; }
    public string Slug { get; init; } = "";
    public string Kind { get; init; } = "";
    public string City { get; init; } = "";
    public string TimeZone { get; init; } = "";
    public string Title { get; init; } = "";
    public string Summary { get; init; } = "";
    public bool InnerCircleOnly { get; init; }
    public DateTime? StartsAtUtc { get; init; }

    /// <summary>Announced, with the details still to come.</summary>
    public bool IsComingSoon => StartsAtUtc is null;

    /// <summary>The start on a clock in the host city, which is the time guests need.</summary>
    public DateTime? StartsAtLocal => StartsAtUtc is { } utc
        ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById(TimeZone))
        : null;

    public bool IsPast(DateTimeOffset now) => StartsAtUtc < now.UtcDateTime;

    /// <summary>Time, venue and programme. Guests and members of another circle see the rest.</summary>
    public bool DetailsOpenTo(bool isMember, bool isInnerCircle) => isMember && (isInnerCircle || !InnerCircleOnly);
}

public sealed class Experience : ExperienceCard
{
    public string Body { get; init; } = "";
    public string? Venue { get; init; }
    public int? DurationMinutes { get; init; }
    public int? Capacity { get; init; }
    public IReadOnlyList<PlayerCard> Hosts { get; set; } = [];
}

/// <summary>A city on the globe, with how many upcoming experiences it has.</summary>
public sealed class CityPoint
{
    public string Slug { get; init; } = "";
    public string Name { get; init; } = "";
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public int Upcoming { get; init; }
}

public interface IExperienceCatalog
{
    /// <summary>Upcoming: soonest first, then the ones with no date yet. Past: latest first.</summary>
    Task<IReadOnlyList<ExperienceCard>> ListAsync(ExperienceFilter filter, string culture, CancellationToken cancellationToken = default);

    Task<Experience?> FindAsync(string slug, string culture, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CityPoint>> CitiesAsync(string culture, CancellationToken cancellationToken = default);
}
