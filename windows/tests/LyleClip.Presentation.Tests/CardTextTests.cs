using LyleClip.Core.Clips;

namespace LyleClip.Presentation.Tests;

public sealed class CardTextTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("UTC+8", TimeSpan.FromHours(8), "UTC+8", "UTC+8");
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 15, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void TodayShowsTheTime()
    {
        Assert.Equal("09:05", CardText.Date(new DateTimeOffset(2026, 12, 3, 9, 5, 0, TimeSpan.FromHours(8)), Now, Zone));
        Assert.Equal("00:00", CardText.Date(new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.FromHours(8)), Now, Zone));
    }

    [Fact]
    public void EarlierDaysShowTheDate()
    {
        Assert.Equal("2026/12/2", CardText.Date(new DateTimeOffset(2026, 12, 2, 23, 59, 0, TimeSpan.FromHours(8)), Now, Zone));
        Assert.Equal("2025/1/9", CardText.Date(new DateTimeOffset(2025, 1, 9, 12, 0, 0, TimeSpan.FromHours(8)), Now, Zone));
    }

    [Fact]
    public void TheDayIsDecidedInTheGivenZoneNotInUtc()
    {
        // 16:30 UTC 在 UTC+8 已经是第二天的 00:30,与随后的 01:00 同一天
        var date = new DateTimeOffset(2026, 12, 3, 16, 30, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 12, 4, 1, 0, 0, TimeSpan.FromHours(8));
        Assert.Equal("00:30", CardText.Date(date, now, Zone));
    }

    [Fact]
    public void DigitsDoNotFollowTheUiCulture()
    {
        using var _ = UiCulture.Use("ar-SA");
        Assert.Equal("09:05", CardText.Date(new DateTimeOffset(2026, 12, 3, 9, 5, 0, TimeSpan.FromHours(8)), Now, Zone));
        Assert.Equal("2026/12/2", CardText.Date(new DateTimeOffset(2026, 12, 2, 9, 5, 0, TimeSpan.FromHours(8)), Now, Zone));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData(@"C:\Users\me\a.txt", "a.txt")]
    [InlineData("C:\\a.txt\nC:\\b.txt\nD:\\c.txt", "a.txt +2")]
    [InlineData("C:\\a.txt\n\nC:\\b.txt\n", "a.txt +1")]
    [InlineData(@"C:\Projects\LyleClip\", "LyleClip")]
    public void FileSummaryShowsTheFirstNameAndTheRest(string paths, string expected) => Assert.Equal(expected, CardText.FileSummary(paths));

    [Fact]
    public void FilePathsSkipBlankLines() =>
        Assert.Equal(["C:\\a", "C:\\b"], CardText.FilePaths("C:\\a\n\nC:\\b\n"));

    [Fact]
    public void ColorValueKeepsTheWayItWasWritten() => Assert.Equal("#5F2eEA", CardText.ColorValue("  #5F2eEA \n"));

    [Fact]
    public void RgbDescriptionRoundsEachChannel()
    {
        Assert.Equal("RGB 95, 46, 234", CardText.RgbDescription(new RgbaColor(95 / 255.0, 46 / 255.0, 234 / 255.0)));
        Assert.Equal("RGB 128, 128, 128", CardText.RgbDescription(new RgbaColor(0.5, 0.5, 0.5)));
        Assert.Equal("RGB 255, 0, 255", CardText.RgbDescription(new RgbaColor(1, 0, 1, 0.5)));
    }

    [Fact]
    public void RgbDescriptionIsNotLocalised()
    {
        using var _ = UiCulture.Use("ar-SA");
        Assert.Equal("RGB 1, 2, 3", CardText.RgbDescription(new RgbaColor(1 / 255.0, 2 / 255.0, 3 / 255.0)));
    }
}

public sealed class PathTextTests
{
    [Theory]
    [InlineData(@"C:\Users\me\a.txt", "a.txt")]
    [InlineData("C:/x/y.png", "y.png")]
    [InlineData(@"C:\Folder\", "Folder")]
    [InlineData(@"C:\Folder\\", "Folder")]
    [InlineData(@"C:\", @"C:\")]
    [InlineData("D:", "D:")]
    [InlineData(@"\\server\share\f.txt", "f.txt")]
    [InlineData(@"\\server\share\", "share")]
    [InlineData("plain", "plain")]
    [InlineData("", "")]
    public void FileNameIsTheLastSegment(string path, string expected) => Assert.Equal(expected, PathText.FileName(path));

    [Fact]
    public void AnExcerptKeepsShortTextAndCutsLongTextAtTheLimit()
    {
        Assert.Equal("abc", CardText.Excerpt("abc", 3));
        Assert.Equal("ab", CardText.Excerpt("abcdef", 2));
        Assert.Equal("", CardText.Excerpt("", 5));
    }

    [Fact]
    public void AnExcerptNeverEndsInTheMiddleOfAnEmoji()
    {
        // 😀 占两个 UTF-16 单元:从中间切开会留下半个字符,界面里显示成乱码
        const string text = "ab😀cd";
        Assert.Equal("ab", CardText.Excerpt(text, 3));
        Assert.Equal("ab😀", CardText.Excerpt(text, 4));
    }
}
