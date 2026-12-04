using System.Diagnostics;
using System.Globalization;

namespace LyleClip.DesktopKit;

/// <summary>另一个应用(<c>LyleClip.TestTarget</c>)的遥控:它有自己的窗口、文本框与剪贴板持有人窗口。</summary>
public sealed class TargetApp : IDisposable
{
    /// <summary>共享的测试机偶尔会卡住几十秒;超时只在真的出了问题时才用上,放宽它不会拖慢通过的测试。</summary>
    private const int StartTimeoutMs = 60_000;

    private const int CommandTimeoutMs = 15_000;

    private readonly string _directory;
    private readonly Process _process;
    private bool _isDisposed;

    private TargetApp(string directory, Process process)
    {
        _directory = directory;
        _process = process;
    }

    public nint Window => (nint)long.Parse(Read("ready.txt"), CultureInfo.InvariantCulture);

    public int ProcessId => _process.Id;

    /// <summary>目标应用的可执行文件名(小写),即采集到的来源应用标识。</summary>
    public static string ExecutableName => "lyleclip.testtarget.exe";

    /// <summary>目标应用文本框里现在的内容。</summary>
    public string Text => Read("text.txt");

    public static async Task<TargetApp> StartAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"lyleclip-target-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var process = Process.Start(new ProcessStartInfo(ExecutablePath(), $"\"{directory}\"") { UseShellExecute = false })
            ?? throw new InvalidOperationException("The test target did not start");
        var target = new TargetApp(directory, process);
        try
        {
            await UiThread.WaitUntilAsync(() => process.HasExited || target.Read("ready.txt").Length > 0, "the test target to open its window", StartTimeoutMs);
            if (process.HasExited) Assert.Fail($"The test target exited with code {process.ExitCode} before it opened its window");
        }
        catch
        {
            // 没有起来的目标不能留在后台:它迟到的窗口会抢走之后各个测试的前台与剪贴板
            target.Dispose();
            throw;
        }
        return target;
    }

    /// <summary>发出命令并等对方执行完;返回命令的结果文本,对方执行失败则抛出。</summary>
    public async Task<string> SendAsync(string command, string argument = "")
    {
        var acknowledgement = Path.Combine(_directory, "ack.txt");
        File.Delete(acknowledgement);
        var staging = Path.Combine(_directory, "cmd.tmp");
        File.WriteAllText(staging, $"{command}\n{argument}");
        File.Move(staging, Path.Combine(_directory, "cmd.txt"), overwrite: true);
        try
        {
            // 目标应用已经退出就不必等到超时:退出码与崩溃原因本身就说明了出了什么事
            await UiThread.WaitUntilAsync(() => _process.HasExited || Read("ack.txt") == command, $"the test target to run '{command}'", CommandTimeoutMs);
        }
        catch (Xunit.Sdk.XunitException timeout)
        {
            throw new InvalidOperationException($"{timeout.Message}\nThe test target is still running; responding: {_process.Responding}", timeout);
        }
        if (_process.HasExited) Assert.Fail($"The test target exited with code {_process.ExitCode} while it was running '{command}'. Crash: {Read("crash.txt")}");
        var result = Read("result.txt");
        return result.StartsWith("error:", StringComparison.Ordinal) ? throw new InvalidOperationException($"The test target failed '{command}': {result}") : result;
    }

    /// <summary>目标应用以普通应用的视角读到的剪贴板,按键值返回(图片以 <c>宽x高;first=B,G,R,A;last=...</c> 描述)。</summary>
    public async Task<IReadOnlyDictionary<string, string>> DescribeClipboardAsync() =>
        (await SendAsync("describe-clipboard")).Split('\n').Select(line => line.Split('=', 2)).ToDictionary(parts => parts[0], parts => parts[1]);

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        if (!_process.HasExited) _process.Kill();
        _process.WaitForExit();
        _process.Dispose();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录残留不影响结果
        }
    }

    /// <summary>测试项目与目标项目并排构建(同一配置、同一目标框架),输出目录的路径只差在项目所在的目录。</summary>
    private static string ExecutablePath()
    {
        var output = AppContext.BaseDirectory;
        var separator = Path.DirectorySeparatorChar;
        var binStart = output.LastIndexOf($"{separator}bin{separator}", StringComparison.Ordinal);
        var testsRoot = Path.GetDirectoryName(output[..binStart])!;
        return $"{Path.Combine(testsRoot, "LyleClip.TestTarget")}{output[binStart..]}LyleClip.TestTarget.exe";
    }

    private string Read(string name)
    {
        try
        {
            // 允许对方在读取期间用改名的方式替换文件
            using var stream = new FileStream(Path.Combine(_directory, name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (IOException)
        {
            return "";
        }
    }
}
