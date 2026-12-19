using System.Text.RegularExpressions;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Players;
using LegendsCircle.Data.Club;
using LegendsCircle.Data.Players;

namespace LegendsCircle.Tests;

/// <summary>Checks on the committed club content, so a broken reference or a missing translation cannot be merged.</summary>
public partial class ClubDataTests
{
    private static readonly ClubSnapshot Club = ClubSnapshotLoader.ReadClub();
    private static readonly IReadOnlyDictionary<string, PhotoEntry> Media = ClubSnapshotLoader.ReadMedia();
    private static readonly IReadOnlyDictionary<string, PlayerEntry> Players =
        PlayerSnapshotLoader.Parse(PlayerSnapshotLoader.ReadEmbedded()).Players.ToDictionary(p => p.Slug);

    private static IEnumerable<LocalizedName> Texts() =>
    [
        .. Club.Cities.Select(c => c.Name),
        .. Club.Experiences.SelectMany(e => new[] { e.Title, e.Summary, e.Body.Joined }),
        .. Club.Experiences.Select(e => e.Schedule?.Venue).OfType<LocalizedName>(),
        .. Club.Partners.SelectMany(p => new[] { p.Name, p.Place, p.Summary, p.Body.Joined }),
        .. Club.Partners.SelectMany(p => p.Benefits).SelectMany(b => new[] { b.Title, b.Details }),
        .. Club.Memorabilia.SelectMany(m => new[] { m.Title, m.Body }),
        .. Club.Articles.SelectMany(a => new[] { a.Title, a.Summary, a.Body.Joined }),
    ];

    [Fact]
    public void Every_text_exists_in_both_languages() =>
        Assert.All(Texts(), t =>
        {
            Assert.NotEmpty(t.En);
            Assert.DoesNotMatch(Hebrew(), t.En);
            Assert.Matches(Hebrew(), t.He);
        });

    [Fact]
    public void Long_texts_have_the_same_paragraphs_in_both_languages() =>
        Assert.All(
            Club.Experiences.Select(e => e.Body).Concat(Club.Partners.Select(p => p.Body)).Concat(Club.Articles.Select(a => a.Body)),
            b => Assert.Equal(b.En.Count, b.He.Count));

    [Fact]
    public void Slugs_are_unique_and_fit_a_url()
    {
        string[][] groups =
        [
            [.. Club.Cities.Select(c => c.Slug)], [.. Club.Experiences.Select(e => e.Slug)], [.. Club.Partners.Select(p => p.Slug)],
            [.. Club.Partners.SelectMany(p => p.Benefits).Select(b => b.Slug)], [.. Club.Memorabilia.Select(m => m.Slug)],
            [.. Club.Articles.Select(a => a.Slug)],
        ];
        Assert.All(groups, slugs =>
        {
            Assert.Equal(slugs.Length, slugs.Distinct().Count());
            Assert.All(slugs, s => Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", s));
        });

        // /partners/join is the form.
        Assert.DoesNotContain(Club.Partners, p => p.Slug == "join");
    }

    [Fact]
    public void Hosts_are_living_players_from_the_directory() =>
        Assert.All(Club.Experiences.SelectMany(e => e.Hosts), host => Assert.Null(Players[host].Died));

    [Fact]
    public void Articles_are_about_players_from_the_directory() =>
        Assert.All(Club.Articles, a => Assert.True(Players.ContainsKey(a.Player), a.Player));

    [Fact]
    public void Kinds_categories_cities_and_time_zones_are_known()
    {
        Assert.All(Club.Experiences, e =>
        {
            Assert.Contains(e.Kind, ExperienceKinds.All);
            Assert.Contains(Club.Cities, c => c.Slug == e.City);
        });
        Assert.All(Club.Partners, p => Assert.Contains(p.Category, PartnerCategories.All));
        Assert.All(Club.Cities, c => Assert.NotNull(TimeZoneInfo.FindSystemTimeZoneById(c.TimeZone)));
    }

    [Fact]
    public void Every_photo_is_used_on_disk_and_under_a_free_licence()
    {
        var used = Club.Experiences.Select(e => e.Photo).Concat(Club.Partners.Select(p => p.Photo))
            .Concat(Club.Memorabilia.Select(m => m.Photo)).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(used, Club.Media.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Club.Media.Keys.Order(StringComparer.Ordinal), Media.Keys.Order(StringComparer.Ordinal));

        var folder = Path.Combine(RepositoryRoot.Path, "src", "LegendsCircle.Web", "wwwroot", "media", "club");
        Assert.Equal(
            Media.Values.Select(m => m.File).Order(StringComparer.Ordinal),
            Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
        Assert.All(Media.Values, m =>
        {
            Assert.NotEmpty(m.Author);
            Assert.Matches("^(CC0|CC BY(-SA)? |Public domain)", m.License);
            Assert.StartsWith("https://commons.wikimedia.org/", m.SourceUrl);
        });
    }

    [GeneratedRegex(@"[\u05D0-\u05EA]")]
    private static partial Regex Hebrew();
}
