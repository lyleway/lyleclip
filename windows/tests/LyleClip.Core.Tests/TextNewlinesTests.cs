using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

public class TextNewlinesTests
{
    [Theory]
    [InlineData("a\r\nb", "a\nb")]
    [InlineData("a\r\n\r\nb\r\n", "a\n\nb\n")]
    [InlineData("a\nb", "a\nb")]
    [InlineData("no newline", "no newline")]
    [InlineData("lone\rcarriage", "lone\rcarriage")]
    public void StoredTextUsesLineFeeds(string clipboard, string stored) => Assert.Equal(stored, TextNewlines.ToStored(clipboard));

    [Theory]
    [InlineData("a\nb", "a\r\nb")]
    [InlineData("\nstart", "\r\nstart")]
    [InlineData("a\r\nb", "a\r\nb")]
    [InlineData("mixed\r\nlines\nhere\n", "mixed\r\nlines\r\nhere\r\n")]
    [InlineData("none", "none")]
    [InlineData("", "")]
    public void ClipboardTextUsesCarriageReturnLineFeeds(string stored, string clipboard) => Assert.Equal(clipboard, TextNewlines.ToClipboard(stored));

    [Fact]
    public void ConvertingThereAndBackIsStable()
    {
        const string Original = "line one\nline two\n\nline four";
        Assert.Equal(Original, TextNewlines.ToStored(TextNewlines.ToClipboard(Original)));
    }
}
