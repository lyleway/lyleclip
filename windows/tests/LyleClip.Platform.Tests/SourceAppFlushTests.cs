using System.Globalization;
using LyleClip.Platform.Clipboard;

namespace LyleClip.Platform.Tests;

/// <summary>
/// 不少应用写入剪贴板时先声明格式,隔一会儿才把数据整体刷新进去(.NET 的 <c>Clipboard.SetText</c> 即如此)。
/// 刷新要先打开剪贴板:监听器若已经打开它、正等着这个应用生成数据,应用的刷新就一次次打不开,
/// 重试一秒后抛出异常,复制随之失败。
/// </summary>
public class SourceAppFlushTests
{
    private const int Copies = 5;

    /// <summary>没有监听器时整个复制只要几毫秒;被挡住的刷新至少要等满一秒的重试。</summary>
    private const int HeldUpMs = 500;

    [Theory]
    [InlineData("sleep", 5)]
    [InlineData("sleep", 150)]
    [InlineData("spin", 5)]
    [InlineData("spin", 150)]
    [InlineData("pump", 20)]
    public Task AnApplicationThatFlushesAfterAPauseIsNotHeldUpAndItsCopyIsStillCaptured(string busy, int pauseMs) => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Flush");
        HashSet<string?> captured = [];
        using var monitor = new ClipboardMonitor(window, snapshot => captured.Add(snapshot.Text));
        monitor.Start();
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);

        for (var copy = 0; copy < Copies; copy++)
        {
            var text = $"{busy} {pauseMs} {copy}";
            var result = (await target.SendAsync("copy-text-flushed-after", $"{busy}:{pauseMs}:{text}")).Split(';');
            var spent = double.Parse(result[0], CultureInfo.InvariantCulture) - pauseMs;

            Assert.True(result[1] == "ok" && spent < HeldUpMs, $"Copy {copy} was held up: {result[1]} after {spent:F0} ms beyond the pause");
            await UiThread.WaitUntilAsync(() => captured.Contains(text), $"'{text}' to be captured", 10_000);
        }
    });
}
