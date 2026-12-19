using System.Text.RegularExpressions;
using System.Xml.Linq;
using LegendsCircle.Data.Players;

namespace LegendsCircle.Tests;

/// <summary>House rules for the Hebrew texts: translated, addressed to the reader in the plural, and with plain dashes.</summary>
public partial class HebrewTextTests
{
    /// <summary>Names that stay in English on purpose.</summary>
    private static readonly string[] KeptInEnglish = ["Home.QuoteSource", "Members.InnerCircle"];

    private static readonly Dictionary<string, string> English = Texts("SharedResource.resx");
    private static readonly Dictionary<string, string> Hebrew = Texts("SharedResource.he.resx");

    private static Dictionary<string, string> Texts(string file) =>
        XDocument.Load(Path.Combine(RepositoryRoot.Path, "src", "LegendsCircle.Web", "Resources", file)).Root!
            .Elements("data").ToDictionary(d => d.Attribute("name")!.Value, d => d.Element("value")!.Value);

    [Fact]
    public void Every_interface_text_is_translated() =>
        Assert.All(Hebrew.Where(t => !KeptInEnglish.Contains(t.Key)), t => Assert.Matches(HebrewLetter(), t.Value));

    [Fact]
    public void Both_languages_use_the_same_placeholders()
    {
        static IEnumerable<string> Placeholders(string text) => Placeholder().Matches(text).Select(m => m.Value).Distinct().Order();
        Assert.All(English, t => Assert.Equal(Placeholders(t.Value), Placeholders(Hebrew[t.Key])));
    }

    [Theory]
    [InlineData("data/club.json")]
    [InlineData("src/LegendsCircle.Web/Resources/SharedResource.he.resx")]
    [InlineData("src/LegendsCircle.Web/Pages/Content/_About.he.cshtml")]
    [InlineData("src/LegendsCircle.Web/Pages/Content/_Credits.he.cshtml")]
    [InlineData("src/LegendsCircle.Web/Pages/Content/_Privacy.he.cshtml")]
    [InlineData("src/LegendsCircle.Web/Pages/Content/_Terms.he.cshtml")]
    public void Texts_speak_to_the_reader_in_the_plural(string file)
    {
        var lines = File.ReadAllLines(Path.Combine(RepositoryRoot.Path, file)).Where(l => HebrewLetter().IsMatch(l));

        Assert.All(lines, l =>
        {
            Assert.DoesNotMatch(SingularAddress(), l);
            Assert.DoesNotMatch(WideDash(), l);
        });
    }

    [Fact]
    public void Team_names_are_the_ones_fans_use() =>
        Assert.All(PlayerSnapshotLoader.Parse(PlayerSnapshotLoader.ReadEmbedded()).Teams.Values, t =>
        {
            Assert.Matches(HebrewLetter(), t.He);
            Assert.DoesNotMatch("^מועדון|קלאב|קלצ'ו", t.He);
        });

    [GeneratedRegex("[א-ת]")]
    private static partial Regex HebrewLetter();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex("(?<![א-ת])(שלך|לך|אליך|לפניך|אותך|אתה)(?![א-ת])")]
    private static partial Regex SingularAddress();

    [GeneratedRegex("[\u2013\u2014]")]
    private static partial Regex WideDash();
}
