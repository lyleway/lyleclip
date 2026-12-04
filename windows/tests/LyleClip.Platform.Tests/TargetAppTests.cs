using System.Diagnostics;

namespace LyleClip.Platform.Tests;

/// <summary>测试用的另一个应用若中途退出,命令不能一直等到超时才失败:退出码要当场报出来。</summary>
public class TargetAppTests
{
    [Fact]
    public async Task ATargetThatDiedIsReportedWithItsExitCodeInsteadOfATimeout()
    {
        using var target = await TargetApp.StartAsync();
        using (var process = Process.GetProcessById(target.ProcessId))
        {
            process.Kill();
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        }

        var started = Stopwatch.GetTimestamp();
        var failure = await Assert.ThrowsAnyAsync<Exception>(() => target.SendAsync("copy-text", "never delivered"));

        Assert.Contains("exited with code", failure.Message, StringComparison.Ordinal);
        Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(5), "The failure must not wait for the command timeout");
    }
}
