using System.Windows.Threading;

// 全局热键、剪贴板与前台窗口都是进程级的共享资源,测试必须逐个运行
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace LyleClip.Platform.Tests;

/// <summary>
/// 在一个带消息循环的 STA 线程上运行测试主体,与产品的界面线程一致:消息窗口、热键、剪贴板通知都依赖它的消息循环,
/// <c>await</c> 之后也回到这个线程。
/// </summary>
internal static class UiThread
{
    public static Task RunAsync(Func<Task> body)
    {
        var completion = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            _ = dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await body();
                    completion.SetResult();
                }
                catch (Exception error)
                {
                    completion.SetException(error);
                }
                finally
                {
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    /// <summary>每隔一小会儿检查一次条件(检查期间消息循环照常运行);超时则失败并给出说明。</summary>
    public static async Task WaitUntilAsync(Func<bool> condition, string description, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Timed out after {timeoutMs} ms waiting for: {description}");
            await Task.Delay(15);
        }
    }

    /// <summary>用于证明"没有发生":等一段时间,期间条件始终不成立。</summary>
    public static async Task AssertStaysAsync(Func<bool> violation, string description, int durationMs = 600)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(durationMs);
        while (DateTime.UtcNow < deadline)
        {
            Assert.False(violation(), description);
            await Task.Delay(15);
        }
    }
}
