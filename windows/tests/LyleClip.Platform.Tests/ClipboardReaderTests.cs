using System.Buffers.Binary;
using System.Text;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Platform.Clipboard;

namespace LyleClip.Platform.Tests;

/// <summary>把各种"别的应用的复制结果"直接放上剪贴板,检验读取出的快照。</summary>
public class ClipboardReaderTests
{
    private static Task WithOwner(Action<MessageWindow> body) => UiThread.RunAsync(() =>
    {
        using var owner = new MessageWindow("LyleClip.Tests.ClipboardOwner");
        body(owner);
        return Task.CompletedTask;
    });

    private static (uint, byte[]) Hdrop(params string[] paths)
    {
        var list = string.Concat(paths.Select(path => path + '\0')) + '\0';
        var bytes = new byte[20 + list.Length * 2];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 1);
        Encoding.Unicode.GetBytes(list, bytes.AsSpan(20));
        return (ClipboardFormat.Hdrop, bytes);
    }

    private static (uint, byte[]) Ascii(uint format, string text) => (format, [.. Encoding.UTF8.GetBytes(text), 0]);

    [Fact]
    public Task AnEmptyClipboardReadsAsNothing() => WithOwner(owner =>
    {
        RawClipboard.Clear(owner);

        Assert.Null(ClipboardReader.Read(owner.Window));
    });

    [Fact]
    public Task TextIsReadWithLineFeedsAndTheFormatNames() => WithOwner(owner =>
    {
        RawClipboard.Set(owner, RawClipboard.Text("first\r\nsecond 世界 😀"));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Equal("first\nsecond 世界 😀", snapshot.Text);
        Assert.Contains("CF_UNICODETEXT", snapshot.Formats);
        Assert.Null(snapshot.ImageData);
        Assert.Empty(snapshot.FilePaths);
    });

    [Fact]
    public Task RichFormatsAreReadAlongsideTextWithoutTheirHeadersOrPadding() => WithOwner(owner =>
    {
        const string Rtf = @"{\rtf1\ansi hello}";
        RawClipboard.Set(
            owner,
            Ascii(RawClipboard.Register("HTML Format"), Encoding.UTF8.GetString(CfHtml.Encode(Encoding.UTF8.GetBytes("<b>hello</b>"))).TrimEnd('\0')),
            Ascii(RawClipboard.Register("Rich Text Format"), Rtf),
            RawClipboard.Text("hello"));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Equal(Rtf, Encoding.UTF8.GetString(snapshot.Rtf!));
        Assert.Equal("<html><body><!--StartFragment--><b>hello</b><!--EndFragment--></body></html>", Encoding.UTF8.GetString(snapshot.Html!));
    });

    [Fact]
    public Task RichFormatsWithoutTextAreIgnored() => WithOwner(owner =>
    {
        RawClipboard.Set(owner, Ascii(RawClipboard.Register("Rich Text Format"), @"{\rtf1\ansi hello}"));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Null(snapshot.Rtf);
        Assert.Null(snapshot.Text);
    });

    [Fact]
    public Task TextOverTheSizeLimitIsNotRead() => WithOwner(owner =>
    {
        RawClipboard.Set(owner, RawClipboard.Text(new string('x', 4_500_000)));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Null(snapshot.Text);
    });

    [Fact]
    public Task FilesAreReadWithTheirFullPaths() => WithOwner(owner =>
    {
        RawClipboard.Set(owner, Hdrop(@"C:\data\报告 final.docx", @"D:\photos\a.png"));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Equal([@"C:\data\报告 final.docx", @"D:\photos\a.png"], snapshot.FilePaths);
        Assert.Contains("CF_HDROP", snapshot.Formats);
    });

    [Fact]
    public Task APngIsPreferredOverBitmapsAndLosesItsPadding() => WithOwner(owner =>
    {
        var png = TestImages.Png(2, 2, TestImages.Quadrants);
        var other = TestImages.Dib(1, 1, 24, 0, [0, 0, 0, 0]);
        RawClipboard.Set(owner, (ClipboardFormat.Png, [.. png, .. new byte[3000]]), (ClipboardFormat.Dib, other));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Equal(png, snapshot.ImageData);
        Assert.Equal("png", snapshot.ImageExtension);
    });

    [Fact]
    public Task ABitmapOnlyClipboardIsConvertedToAPng() => WithOwner(owner =>
    {
        byte[] pixels = [255, 0, 0, 255, 255, 255, 0, 0, 0, 0, 255, 0, 255, 0, 0, 0];
        RawClipboard.Set(owner, (ClipboardFormat.Dib, TestImages.Dib(2, 2, 24, 0, pixels)));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        var (width, height, bgra) = TestImages.Decode(Assert.IsType<byte[]>(snapshot.ImageData));
        Assert.Equal((2, 2), (width, height));
        TestImages.AssertPixel(TestImages.Red, bgra, 0);
        TestImages.AssertPixel(TestImages.White, bgra, 3);
    });

    [Fact]
    public Task TextWinsOverARenderedImageOfIt() => WithOwner(owner =>
    {
        RawClipboard.Set(owner, RawClipboard.Text("cells"), (ClipboardFormat.Png, TestImages.Png(2, 2, TestImages.Quadrants)));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Equal("cells", snapshot.Text);
        Assert.Null(snapshot.ImageData);
    });

    [Fact]
    public Task FilesAreReadEvenWhenTheyComeWithText() => WithOwner(owner =>
    {
        RawClipboard.Set(owner, Hdrop(@"C:\a.txt"), RawClipboard.Text(@"C:\a.txt"));

        var snapshot = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));

        Assert.Equal([@"C:\a.txt"], snapshot.FilePaths);
        Assert.Equal(@"C:\a.txt", snapshot.Text);
        Assert.Null(snapshot.ImageData);
    });

    [Fact]
    public Task ThePrivacyFlagsAreReportedToTheExclusionRules() => WithOwner(owner =>
    {
        RawClipboard.Set(owner, RawClipboard.Text("secret"), (RawClipboard.Register("ExcludeClipboardContentFromMonitorProcessing"), [1, 0, 0, 0]));
        var excluded = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));
        Assert.Contains("ExcludeClipboardContentFromMonitorProcessing", excluded.Formats);

        RawClipboard.Set(owner, RawClipboard.Text("secret"), RawClipboard.Dword(RawClipboard.Register("CanIncludeInClipboardHistory"), 0));
        var historyDisabled = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));
        Assert.Contains(ExclusionRules.HistoryDisabledFormat, historyDisabled.Formats);

        RawClipboard.Set(owner, RawClipboard.Text("fine"), RawClipboard.Dword(RawClipboard.Register("CanIncludeInClipboardHistory"), 1));
        var historyAllowed = Assert.IsType<ClipboardSnapshot>(ClipboardReader.Read(owner.Window));
        Assert.DoesNotContain(ExclusionRules.HistoryDisabledFormat, historyAllowed.Formats);
    });

    [Fact]
    public Task ContentWrittenByThisProgramIsSkipped() => WithOwner(owner =>
    {
        Assert.True(new ClipboardWriter(owner).Write(new ClipboardPayload { Text = "pasted by us" }));

        Assert.Null(ClipboardReader.Read(owner.Window));
    });
}
