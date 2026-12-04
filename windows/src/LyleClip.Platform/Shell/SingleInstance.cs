using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using LyleClip.Core;

namespace LyleClip.Platform.Shell;

/// <summary>
/// 同一个登录会话里只运行一个实例:后启动的实例把命令交给先启动的,然后退出。
/// 命令经命名管道传递,管道只允许当前用户连接。
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const int MaxCommandBytes = 64;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    /// <summary>命令一次写完,正常的客户端立刻就发完;比连接的等待短得多,卡住的客户端拖不垮后面的命令。</summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMilliseconds(500);

    private readonly Mutex _mutex;
    private readonly string _pipeName;
    private readonly CancellationTokenSource _stop = new();
    private Task? _listener;

    private SingleInstance(Mutex mutex, string pipeName)
    {
        _mutex = mutex;
        _pipeName = pipeName;
    }

    /// <summary>
    /// 成为唯一实例;已有实例在运行时返回 null。<paramref name="name"/> 区分不同用途(测试用独立名称,不干扰真实实例)。
    /// </summary>
    public static SingleInstance? TryAcquire(string name)
    {
        // 靠"名字是否已存在"判断,不需要持有互斥体:释放时也就不要求在创建它的线程上进行
        var mutex = new Mutex(initiallyOwned: false, $@"Local\{name}", out var isFirst);
        if (isFirst) return new SingleInstance(mutex, PipeName(name));
        mutex.Dispose();
        return null;
    }

    /// <summary>把命令交给正在运行的实例。对方没有响应(正在退出或卡住)时返回 false。</summary>
    public static async Task<bool> SendAsync(string name, string command)
    {
        try
        {
            await using var pipe = new NamedPipeClientStream(".", PipeName(name), PipeDirection.Out, PipeOptions.CurrentUserOnly);
            using var timeout = new CancellationTokenSource(ConnectTimeout);
            await pipe.ConnectAsync(timeout.Token);
            await pipe.WriteAsync(Encoding.UTF8.GetBytes(command), timeout.Token);
            return true;
        }
        catch (Exception error) when (error is IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            Log.Error("Sending a command to the running instance failed", error);
            return false;
        }
    }

    /// <summary>开始接收其他实例发来的命令。<paramref name="onCommand"/> 在后台线程调用。</summary>
    public void Listen(Action<string> onCommand) => _listener ??= Task.Run(() => ListenAsync(onCommand, _stop.Token));

    public void Dispose()
    {
        _stop.Cancel();
        _listener?.Wait(ConnectTimeout);
        _stop.Dispose();
        _mutex.Dispose();
    }

    /// <summary>管道名带上登录会话与用户标识:同一个用户在另一个会话(远程桌面)里各有各的实例,不同用户也互不干扰。</summary>
    private static string PipeName(string name)
    {
        using var process = Process.GetCurrentProcess();
        return $"{name}.{process.SessionId}.{WindowsIdentity.GetCurrent().User?.Value}";
    }

    private async Task ListenAsync(Action<string> onCommand, CancellationToken stop)
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    await ReceiveOneAsync(onCommand, stop);
                }
                catch (IOException error)
                {
                    // 管道无法创建之类的持续性故障:退避之后重试,不要空转
                    Log.Error("Receiving a command failed", error);
                    await Task.Delay(RetryDelay, stop);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Dispose 要求停止监听
        }
    }

    private async Task ReceiveOneAsync(Action<string> onCommand, CancellationToken stop)
    {
        await using var pipe = new NamedPipeServerStream(_pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync(stop);
        var command = await ReadCommandAsync(pipe, stop);
        if (command.Length == 0) return;
        try
        {
            onCommand(command);
        }
        catch (Exception error)
        {
            // 处理一条命令出了错,不能让监听停下:之后再来的命令(再次点击图标要唤出面板)还要响应
            Log.Error($"Handling the command '{command}' failed", error);
        }
    }

    /// <summary>命令很短;限制长度与等待时间,畸形的客户端不能卡住监听。</summary>
    private static async Task<string> ReadCommandAsync(Stream pipe, CancellationToken stop)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(ReadTimeout);
        var buffer = new byte[MaxCommandBytes];
        var length = 0;
        try
        {
            int read;
            while (length < buffer.Length && (read = await pipe.ReadAsync(buffer.AsMemory(length), timeout.Token)) > 0) length += read;
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            // 客户端迟迟不发完:按目前收到的内容处理
        }
        return Encoding.UTF8.GetString(buffer, 0, length).Trim();
    }
}
