using LegendsCircle.Core.Players;
using LegendsCircle.Data.Players;

namespace LegendsCircle.Tests;

/// <summary>Checks on the committed data file itself, so a bad import cannot be merged.</summary>
public class PlayerDataTests
{
    private static readonly PlayerSnapshot Data = PlayerSnapshotLoader.Parse(PlayerSnapshotLoader.ReadEmbedded());

    [Fact]
    public void There_are_one_hundred_different_players()
    {
        Assert.Equal(100, Data.Players.Count);
        Assert.Equal(100, Data.Players.Select(p => p.Slug).Distinct().Count());
        Assert.Equal(100, Data.Players.Select(p => p.WikidataId).Distinct().Count());
    }

    [Fact]
    public void Every_player_has_names_in_both_languages_and_a_career()
    {
        Assert.All(Data.Players, p =>
        {
            Assert.NotEmpty(p.NameEn);
            Assert.Matches(@"^[\u0590-\u05FF '""\-]+$", p.NameHe);
            Assert.Contains(p.Career, c => !Data.Teams[c.Team].National);
            Assert.True(Data.Countries.ContainsKey(p.Country));
        });
    }

    [Fact]
    public void Careers_fit_the_life_of_the_player()
    {
        Assert.All(Data.Players, p => Assert.All(p.Career, c =>
        {
            Assert.InRange(c.From!.Value, p.Born.Year + 15, (p.Died ?? DateOnly.MaxValue).Year);
            Assert.True(c.To is null || c.To >= c.From, $"{p.NameEn}: {c}");
            Assert.True(c.To is not null || p.Died is null, $"{p.NameEn} has died but still plays");
        }));
    }

    [Fact]
    public void Every_photo_is_on_disk_with_an_author_and_a_free_licence()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "LegendsCircle.slnx")))
        {
            root = root.Parent!;
        }

        var folder = Path.Combine(root.FullName, "src", "LegendsCircle.Web", "wwwroot", "media", "players");
        Assert.All(Data.Players, p =>
        {
            Assert.NotNull(p.Photo);
            Assert.True(File.Exists(Path.Combine(folder, p.Photo.File)), p.Photo.File);
            Assert.NotEmpty(p.Photo.Author);
            Assert.Matches("^(CC0|CC BY(-SA)? |Public domain)", p.Photo.License);
            Assert.StartsWith("https://commons.wikimedia.org/", p.Photo.SourceUrl);
        });
        Assert.Equal(
            Data.Players.Select(p => p.Photo!.File).Order(StringComparer.Ordinal),
            Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_award_has_one_winner_a_year() =>
        Assert.All(Data.Players.SelectMany(p => p.Awards).GroupBy(a => a), g => Assert.Single(g));
}
