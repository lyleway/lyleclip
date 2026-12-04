using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using LyleClip.Platform.Shell;

namespace LyleClip.Platform.Tests;

public class SingleInstanceTests
{
    /// <summary>每个测试用自己的名字:互不干扰,也不会碰到真实运行着的应用。</summary>
    private static string UniqueName() => $"LyleClipTest-{Guid.NewGuid():N}";

    private static List<string> Collect(SingleInstance instance)
    {
        List<string> received = [];
        instance.Listen(command =>
        {
            lock (received) received.Add(command);
        });
        return received;
    }

    private static string[] Snapshot(List<string> received)
    {
        lock (received) return [.. received];
    }

    [Fact]
    public void OnlyTheFirstInstanceCanStartUntilItExits()
    {
        var name = UniqueName();

        var first = SingleInstance.TryAcquire(name);
        Assert.NotNull(first);
        Assert.Null(SingleInstance.TryAcquire(name));

        first.Dispose();
        using var next = SingleInstance.TryAcquire(name);
        Assert.NotNull(next);
    }

    [Fact]
    public async Task CommandsReachTheRunningInstanceInOrder()
    {
        var name = UniqueName();
        using var instance = SingleInstance.TryAcquire(name)!;
        var received = Collect(instance);

        for (var index = 0; index < 10; index++) Assert.True(await SingleInstance.SendAsync(name, $"--command-{index}"));

        await UiThread.WaitUntilAsync(() => Snapshot(received).Length == 10, "all commands to arrive");
        Assert.Equal(Enumerable.Range(0, 10).Select(index => $"--command-{index}"), Snapshot(received));
    }

    [Fact]
    public async Task SendingWhenNobodyListensFailsInsteadOfHanging()
    {
        var timer = Stopwatch.StartNew();

        var delivered = await SingleInstance.SendAsync(UniqueName(), "--show");

        Assert.False(delivered);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(5), $"Gave up only after {timer.Elapsed}");
    }

    [Fact]
    public async Task AnOversizedCommandIsCutOff()
    {
        var name = UniqueName();
        using var instance = SingleInstance.TryAcquire(name)!;
        var received = Collect(instance);

        // 监听端读够长度就放弃了这个客户端,写入端因此可能收到管道已断开:是否送达不重要,重要的是只处理被截断的部分
        _ = await SingleInstance.SendAsync(name, new string('x', 10_000));

        await UiThread.WaitUntilAsync(() => Snapshot(received).Length == 1, "the command to arrive");
        Assert.Equal(64, Snapshot(received)[0].Length);
    }

    [Fact]
    public async Task AClientThatConnectsAndSaysNothingDoesNotBlockTheNextCommand()
    {
        var name = UniqueName();
        using var instance = SingleInstance.TryAcquire(name)!;
        var received = Collect(instance);
        var pipeName = $"{name}.{Process.GetCurrentProcess().SessionId}.{WindowsIdentity.GetCurrent().User?.Value}";
        await using var silent = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        await silent.ConnectAsync(2000, TestContext.Current.CancellationToken);

        Assert.True(await SingleInstance.SendAsync(name, "--show"));

        await UiThread.WaitUntilAsync(() => Snapshot(received).Contains("--show"), "the real command to arrive after the silent client was dropped", 8000);
    }

    [Fact]
    public async Task AFailingHandlerDoesNotStopTheListener()
    {
        var name = UniqueName();
        using var instance = SingleInstance.TryAcquire(name)!;
        List<string> received = [];
        instance.Listen(command =>
        {
            lock (received) received.Add(command);
            if (command == "--boom") throw new InvalidOperationException("handler failure");
        });

        Assert.True(await SingleInstance.SendAsync(name, "--boom"));
        await UiThread.WaitUntilAsync(() => Snapshot(received).Contains("--boom"), "the failing command to be handled");
        Assert.True(await SingleInstance.SendAsync(name, "--show"));

        await UiThread.WaitUntilAsync(() => Snapshot(received).Contains("--show"), "the listener to keep working");
    }

    [Fact]
    public async Task DisposingStopsListeningPromptly()
    {
        var name = UniqueName();
        var instance = SingleInstance.TryAcquire(name)!;
        _ = Collect(instance);
        Assert.True(await SingleInstance.SendAsync(name, "--show"));

        var timer = Stopwatch.StartNew();
        instance.Dispose();

        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(2), $"Dispose took {timer.Elapsed}");
        Assert.False(await SingleInstance.SendAsync(name, "--show"));
    }
}
