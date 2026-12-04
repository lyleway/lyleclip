using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows;
using LyleClip.App.Panel;
using LyleClip.App.Preview;
using LyleClip.Core.Clips;
using LyleClip.Platform.Input;

namespace LyleClip.App.Tests;

/// <summary>
/// 预览按段落虚拟化:再长的文本打开预览也不该让界面卡住。耗时记入实测文件;
/// 上限留得很宽,只用来拦住数量级的退化(比如有人把整段文字塞进一个控件)。
/// </summary>
public class PreviewPerformanceTests
{
    private const int OpenLimitMs = 3_000;

    [Fact]
    public Task TwoMegabytesInManyLinesOpenWithoutWaiting() => Wpf.RunAsync(() =>
        MeasureOpenAsync("manyLines2MB", string.Join('\n', Enumerable.Range(0, 25_000).Select(line => $"{line:D6} The quick brown fox jumps over the lazy dog, then reads the clipboard history once more."))));

    /// <summary>压缩过的 JSON、base64 整篇只有一行,中间没有任何可以折行的空白。</summary>
    [Fact]
    public Task OneMegabyteInOneLineOpensWithoutWaiting() => Wpf.RunAsync(() =>
        MeasureOpenAsync("oneLine1MB", Convert.ToBase64String(RandomNumberGenerator.GetBytes(750_000))));

    private static async Task MeasureOpenAsync(string name, string text)
    {
        using var scenario = new Scenario();
        scenario.Store.Save(Make.Draft(text, ClipKind.Text));
        scenario.Model.Reload();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        await Wpf.IdleAsync();

        var timer = Stopwatch.StartNew();
        scenario.Model.IsPreviewing = true;
        await Wpf.IdleAsync();
        var bubble = Application.Current.Windows.OfType<PreviewWindow>().Single();
        await UiThread.WaitUntilAsync(() => bubble.IsVisible, "the preview to be on screen");
        await Wpf.IdleAsync();
        var elapsed = timer.ElapsedMilliseconds;

        Measurements.Record($"preview.{name}.openMs", elapsed);
        Assert.True(elapsed < OpenLimitMs, $"Opening the preview of {name} took {elapsed} ms (limit {OpenLimitMs} ms)");
    }
}
