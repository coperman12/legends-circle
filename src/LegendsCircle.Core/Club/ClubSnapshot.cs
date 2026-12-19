using LegendsCircle.Core.Players;

namespace LegendsCircle.Core.Club;

/// <summary>
/// The club content as a file (data/club.json), written by hand and loaded into MySQL on startup.
/// Dates are days from the day of loading, so a freshly loaded demo always has something coming up.
/// </summary>
public sealed record ClubSnapshot(
    IReadOnlyDictionary<string, MediaChoice> Media,
    IReadOnlyList<CityEntry> Cities,
    IReadOnlyList<ExperienceEntry> Experiences,
    IReadOnlyList<PartnerEntry> Partners,
    IReadOnlyList<MemorabiliaEntry> Memorabilia,
    IReadOnlyList<ArticleEntry> Articles);

/// <summary>Which Wikimedia Commons file a photo comes from. Author replaces an unusable author text.</summary>
public sealed record MediaChoice(string Commons, string? Author = null);

public sealed record CityEntry(string Slug, LocalizedName Name, double Latitude, double Longitude, string TimeZone);

/// <summary>An experience without a schedule is announced only.</summary>
public sealed record ExperienceEntry(
    string Slug,
    string Kind,
    string City,
    string Photo,
    bool InnerCircleOnly,
    IReadOnlyList<string> Hosts,
    LocalizedName Title,
    LocalizedName Summary,
    LocalizedText Body,
    ScheduleEntry? Schedule);

public sealed record ScheduleEntry(int InDays, TimeOnly Time, int DurationMinutes, int Capacity, LocalizedName Venue);

public sealed record PartnerEntry(
    string Slug,
    string Category,
    string Photo,
    LocalizedName Name,
    LocalizedName Place,
    LocalizedName Summary,
    LocalizedText Body,
    IReadOnlyList<BenefitEntry> Benefits);

public sealed record BenefitEntry(string Slug, string Code, int ValidForDays, bool InnerCircleOnly, LocalizedName Title, LocalizedName Details);

public sealed record MemorabiliaEntry(string Slug, string Photo, string Era, LocalizedName Title, LocalizedName Body);

public sealed record ArticleEntry(
    string Slug,
    string Player,
    int DaysAgo,
    string Source,
    VideoEntry? Video,
    LocalizedName Title,
    LocalizedName Summary,
    LocalizedText Body);

/// <summary>A YouTube video from an official channel. Embeddable is false when the channel blocks other sites.</summary>
public sealed record VideoEntry(string Id, string Channel, bool Embeddable = true);

/// <summary>Longer text, one string per paragraph.</summary>
public sealed record LocalizedText(IReadOnlyList<string> En, IReadOnlyList<string> He)
{
    public const string ParagraphBreak = "\n\n";

    public LocalizedName Joined => new(string.Join(ParagraphBreak, En), string.Join(ParagraphBreak, He));
}
