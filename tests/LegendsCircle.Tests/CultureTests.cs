using System.Globalization;
using LegendsCircle.Core.Localization;

namespace LegendsCircle.Tests;

public class CultureTests
{
    [Theory]
    [InlineData("en", false)]
    [InlineData("he", true)]
    public void Direction_follows_the_culture(string culture, bool rtl) =>
        Assert.Equal(rtl, SupportedCultures.IsRightToLeft(new CultureInfo(culture)));

    [Theory]
    [InlineData("en", true)]
    [InlineData("HE", true)]
    [InlineData("fr", false)]
    [InlineData(null, false)]
    public void Only_english_and_hebrew_are_supported(string? culture, bool expected) =>
        Assert.Equal(expected, SupportedCultures.IsSupported(culture));
}
