using System.Diagnostics;
using System.Text;
using LyleClip.Platform.Clipboard;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

/// <summary>写入剪贴板的内容,要让别的应用(不只是本程序的读取逻辑)也能用起来。</summary>
public class ClipboardWriterTests
{
    private static readonly string[] OfferedInOrder = ["HTML Format", "Rich Text Format", "CF_UNICODETEXT", "PNG", "CF_DIBV5", "CF_HDROP", "LyleClip.Internal"];

    private static ClipboardPayload RichPayload() => new()
    {
        Text = "a\nb",
        Rtf = Encoding.UTF8.GetBytes(@"{\rtf1\ansi a b}"),
        Html = Encoding.UTF8.GetBytes("<b>a b</b>"),
        Png = TestImages.Png(2, 2, TestImages.Quadrants),
        DibV5 = ClipboardImages.ToDibV5(TestImages.Png(2, 2, TestImages.Quadrants)),
        Files = [@"C:\data\one.txt", @"D:\two 2.txt"],
    };

    [Fact]
    public Task EveryFormatIsOfferedRichestFirstAndTheTextUsesWindowsNewlines() => UiThread.RunAsync(() =>
    {
        using var owner = new MessageWindow("LyleClip.Tests.Writer");
        var payload = RichPayload();

        Assert.True(new ClipboardWriter(owner).Write(payload));
        var entries = ClipboardInspector.Read();

        var ownFormats = entries.Select(entry => entry.Format).Where(OfferedInOrder.Contains);
        Assert.Equal(OfferedInOrder, ownFormats);
        Assert.Equal("a\r\nb", entries.Single(entry => entry.Format == "CF_UNICODETEXT").TextPreview);
        Assert.Equal(@"C:\data\one.txt" + "\n" + @"D:\two 2.txt", entries.Single(entry => entry.Format == "CF_HDROP").TextPreview);
        Assert.Contains("<!--StartFragment--><b>a b</b><!--EndFragment-->", entries.Single(entry => entry.Format == "HTML Format").TextPreview, StringComparison.Ordinal);
        Assert.Equal(payload.Png, entries.Single(entry => entry.Format == "PNG").ImagePng);
        Assert.NotNull(entries.Single(entry => entry.Format == "CF_DIBV5").ImagePng);
        return Task.CompletedTask;
    });

    [Fact]
    public Task AnotherApplicationCanReadTextRichFormatsFilesAndTheImage() => UiThread.RunAsync(async () =>
    {
        using var owner = new MessageWindow("LyleClip.Tests.Writer");
        using var target = await TargetApp.StartAsync();

        Assert.True(new ClipboardWriter(owner).Write(RichPayload()));
        var seen = await target.DescribeClipboardAsync();

        Assert.Equal(@"a\r\nb", seen["text"]);
        Assert.Contains("<b>a b</b>", seen["html"], StringComparison.Ordinal);
        Assert.Contains(@"\rtf1", seen["rtf"], StringComparison.Ordinal);
        Assert.Equal(@"C:\data\one.txt|D:\two 2.txt", seen["files"]);
        // 红(左上)与白(右下):图片没有上下颠倒、红蓝也没有互换
        Assert.Equal("2x2;first=0,0,255,255;last=255,255,255,255", seen["image"]);
    });

    [Fact]
    public Task WritingReplacesWhateverWasThereBefore() => UiThread.RunAsync(() =>
    {
        using var owner = new MessageWindow("LyleClip.Tests.Writer");
        var writer = new ClipboardWriter(owner);
        Assert.True(writer.Write(RichPayload()));

        Assert.True(writer.Write(new ClipboardPayload { Text = "only text" }));

        var formats = ClipboardInspector.Read().Select(entry => entry.Format).ToList();
        Assert.Contains("CF_UNICODETEXT", formats);
        Assert.DoesNotContain("PNG", formats);
        Assert.DoesNotContain("CF_HDROP", formats);
        return Task.CompletedTask;
    });

    [Fact]
    public Task AClipboardHeldBrieflyByAnotherProgramIsRetriedUntilItIsFree() => UiThread.RunAsync(async () =>
    {
        using var owner = new MessageWindow("LyleClip.Tests.Writer");

        var held = HoldClipboard(TimeSpan.FromMilliseconds(80));
        var written = new ClipboardWriter(owner).Write(new ClipboardPayload { Text = "after the wait" });
        await held;

        Assert.True(written);
        Assert.Equal("after the wait", ClipboardInspector.Read().Single(entry => entry.Format == "CF_UNICODETEXT").TextPreview);
    });

    [Fact]
    public Task AClipboardHeldForGoodMakesTheWriteFailPromptlyAndLeavesTheOldContent() => UiThread.RunAsync(async () =>
    {
        using var owner = new MessageWindow("LyleClip.Tests.Writer");
        var writer = new ClipboardWriter(owner);
        Assert.True(writer.Write(new ClipboardPayload { Text = "old content" }));

        var held = HoldClipboard(TimeSpan.FromSeconds(1.5));
        var timer = Stopwatch.StartNew();
        var written = writer.Write(new ClipboardPayload { Text = "new content" });
        timer.Stop();
        await held;

        Assert.False(written);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(1.2), $"The write blocked for {timer.Elapsed}");
        Assert.Equal("old content", ClipboardInspector.Read().Single(entry => entry.Format == "CF_UNICODETEXT").TextPreview);
    });

    /// <summary>另一个线程(没有窗口)打开剪贴板并占着,效果与另一个进程占着相同。</summary>
    private static Task HoldClipboard(TimeSpan duration)
    {
        var acquired = new TaskCompletionSource();
        var finished = Task.Run(() =>
        {
            Assert.True(PInvoke.OpenClipboard(HWND.Null));
            acquired.SetResult();
            Thread.Sleep(duration);
            PInvoke.CloseClipboard();
        });
        acquired.Task.Wait();
        return finished;
    }
}
