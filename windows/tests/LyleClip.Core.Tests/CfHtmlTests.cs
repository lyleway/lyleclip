using System.Text;
using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

public class CfHtmlTests
{
    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    [Fact]
    public void EncodedHtmlHasOffsetsThatPointAtTheDocumentAndTheFragment()
    {
        var encoded = CfHtml.Encode(Encoding.UTF8.GetBytes("<b>héllo 世界</b>"));

        int Offset(string key) => int.Parse(Text(encoded).Split(key, 2)[1].Split('\r', 2)[0], System.Globalization.CultureInfo.InvariantCulture);
        var document = encoded[Offset("StartHTML:")..Offset("EndHTML:")];
        var fragment = encoded[Offset("StartFragment:")..Offset("EndFragment:")];

        Assert.Equal("<html><body><!--StartFragment--><b>héllo 世界</b><!--EndFragment--></body></html>", Text(document));
        Assert.Equal("<b>héllo 世界</b>", Text(fragment));
        Assert.Equal(0, encoded[^1]);
    }

    [Fact]
    public void ADocumentThatAlreadyMarksItsFragmentIsNotWrappedAgain()
    {
        const string Document = "<html><body>before<!--StartFragment-->picked<!--EndFragment-->after</body></html>";
        var encoded = CfHtml.Encode(Encoding.UTF8.GetBytes(Document));

        var decoded = Assert.IsType<byte[]>(CfHtml.Decode(encoded));

        Assert.Equal(Document, Text(decoded).TrimEnd('\0'));
        Assert.Equal(Document, Text(CfHtml.Decode(CfHtml.Encode(decoded))!).TrimEnd('\0'));
    }

    [Fact]
    public void DecodingAWebBrowsersClipboardKeepsTheHtmlWithoutTheHeader()
    {
        // 与产品的 Encode 无关,按浏览器的写法手工拼出:头部固定 105 字节,偏移指向头部之后的文档
        const string Document = "<html><body><!--StartFragment-->x<!--EndFragment--></body></html>";
        var real = $"Version:0.9\r\nStartHTML:0000000105\r\nEndHTML:{105 + Document.Length:D10}\r\nStartFragment:0000000137\r\nEndFragment:0000000138\r\n{Document}\0";

        Assert.Equal(Document, Text(CfHtml.Decode(Encoding.UTF8.GetBytes(real))!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("just text")]
    [InlineData("Version:0.9\r\nStartHTML:0000000100\r\nEndHTML:0000000050\r\n")]
    [InlineData("Version:0.9\r\nStartHTML:0000009999\r\nEndHTML:0000009999\r\n")]
    [InlineData("Version:0.9\r\nStartHTML:abc\r\nEndHTML:def\r\n")]
    public void MalformedHeadersAreRejected(string data) => Assert.Null(CfHtml.Decode(Encoding.UTF8.GetBytes(data)));

    [Fact]
    public void HtmlFromAnotherPlatformWithoutMarkersRoundTrips()
    {
        var plain = Encoding.UTF8.GetBytes("<p>from a Mac</p>");
        var decoded = CfHtml.Decode(CfHtml.Encode(plain))!;
        Assert.Contains("<p>from a Mac</p>", Text(decoded), StringComparison.Ordinal);
    }
}
