using LyleClip.Core.Updates;

namespace LyleClip.Core.Tests;

public sealed class ReleaseVersionTests
{
    private static ReleaseVersion Version(string text) =>
        ReleaseVersion.TryParse(text, out var version) ? version : throw new InvalidOperationException($"'{text}' should be a valid version");

    [Theory]
    [InlineData("0.1.1")]
    [InlineData("1.1.1")]
    [InlineData("20")]
    [InlineData("1.2.0.1")]
    public void ParsesDottedNumbersAndKeepsTheOriginalText(string text) => Assert.Equal(text, Version(text).Text);

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("1.")]
    [InlineData(".1")]
    [InlineData("1..2")]
    [InlineData("v1.2")]
    [InlineData("1.2-beta")]
    [InlineData("1.2.x")]
    [InlineData(" 1.2")]
    [InlineData("1.2 ")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1,2")]
    [InlineData("１.２")]
    [InlineData("١.٢")]
    [InlineData("99999999999999999999.1")]
    public void RejectsAnythingThatIsNotPlainDottedNumbers(string text) => Assert.False(ReleaseVersion.TryParse(text, out _), text);

    [Theory]
    [InlineData("1.10", "1.9")]
    [InlineData("1.1.1", "1.1")]
    [InlineData("2", "1.99.99")]
    [InlineData("0.1.1", "0.1.0")]
    [InlineData("10.0", "9.9")]
    [InlineData("1.2.0.1", "1.2")]
    public void ComparesSegmentsAsNumbersNotAsText(string newer, string older)
    {
        Assert.True(Version(newer).IsNewerThan(Version(older)));
        Assert.False(Version(older).IsNewerThan(Version(newer)));
    }

    [Theory]
    [InlineData("1.2", "1.2.0")]
    [InlineData("1.2", "1.2.0.0")]
    [InlineData("1.2.0", "1.2")]
    public void MissingTrailingSegmentsCountAsZero(string first, string second)
    {
        Assert.Equal(Version(first), Version(second));
        Assert.Equal(Version(first).GetHashCode(), Version(second).GetHashCode());
        Assert.False(Version(first).IsNewerThan(Version(second)));
        Assert.False(Version(second).IsNewerThan(Version(first)));
    }

    [Fact]
    public void LeadingZerosDoNotChangeTheNumber() => Assert.Equal(Version("1.2"), Version("01.002"));
}
