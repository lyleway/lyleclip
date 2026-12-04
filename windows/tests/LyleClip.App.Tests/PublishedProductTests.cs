using System.Diagnostics;
using LyleClip.App.Hosting;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Platform;
using LyleClip.Platform.Input;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Tests;

/// <summary>
/// 发布出来的程序本身:自包含的 exe 在没有开发环境的机器上要能启动、记下别的应用的复制、
/// 响应默认的全局快捷键,并把选中的内容粘贴回去。只在环境变量 LYLECLIP_EXE 指向发布产物时运行。
/// </summary>
public class PublishedProductTests
{
    private const string ExecutableVariable = "LYLECLIP_EXE";
    private const string Copied = "copied for the published program";

    [Fact]
    public async Task ThePublishedProgramRecordsACopyAndPastesItBack()
    {
        var executable = Environment.GetEnvironmentVariable(ExecutableVariable);
        Assert.SkipUnless(!string.IsNullOrEmpty(executable), $"Set {ExecutableVariable} to the published LyleClip.exe to run this test");

        var directory = Path.Combine(Path.GetTempPath(), $"lyleclip-published-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        // 欢迎窗口是全新安装的第一件事,会抢走前台;这里验证的是日常使用
        File.WriteAllBytes(new AppPaths(directory).WelcomeMarker, []);
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);
        var chords = DefaultChordsAvailability();
        using var program = Start(executable!, directory);
        try
        {
            var timer = Stopwatch.StartNew();
            await WaitUntilRunningAsync(program);
            Measurements.Record("published.startToListeningMs", timer.ElapsedMilliseconds);
            await target.SendAsync("copy-text", Copied);
            await WaitUntilRecordedAsync(directory);

            timer.Restart();
            Desktop.Chord(VirtualKey.LeftWin, VirtualKey.Alt, VirtualKey.V);
            await UiThread.WaitUntilAsync(() => Desktop.ProcessIdOf(Desktop.Foreground) == program.Id, "the default hot key to bring up the panel", 10_000);
            Measurements.Record("published.firstHotKeyToPanelMs", timer.ElapsedMilliseconds);
            Desktop.Chord(VirtualKey.Enter);

            await UiThread.WaitUntilAsync(() => target.Text == Copied, "the copied text to be pasted back into the other application", 10_000);
            Assert.False(program.HasExited, "the program must keep running after a paste");
            program.Refresh();
            Measurements.Record("published.privateMemoryAfterFirstPasteMB", program.PrivateMemorySize64 / 1_048_576.0);
            Measurements.Record("published.workingSetAfterFirstPasteMB", program.WorkingSet64 / 1_048_576.0);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            Assert.Fail(
                $"{error.Message}{Environment.NewLine}Foreground window: {Desktop.Describe(Desktop.Foreground)}{Environment.NewLine}"
                + $"Default chords before the program started: {chords}{Environment.NewLine}Running programs: {RunningPrograms()}{Environment.NewLine}"
                + $"Program log:{Environment.NewLine}{ReadLog(directory)}");
        }
        finally
        {
            Stop(program);
            DeleteQuietly(directory);
        }
    }

    private static Process Start(string executable, string directory)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false };
        info.Environment[AppPaths.DirectoryVariable] = directory;
        return Process.Start(info) ?? throw new InvalidOperationException($"{executable} did not start");
    }

    /// <summary>
    /// 默认快捷键此刻能不能注册。被别的程序占用时发布的程序也注册不上,失败信息里带上这个结果,
    /// 才分得清是环境里有程序占着,还是程序自己的问题。
    /// </summary>
    private static string DefaultChordsAvailability()
    {
        using var window = new MessageWindow("LyleClip.Tests.PublishedProbe");
        using var center = new HotKeyCenter(window);
        return $"panel {center.Register(1, HotKeySpec.DefaultPanel, () => { })}, cursor {center.Register(2, HotKeySpec.DefaultCursor, () => { })}";
    }

    private static string RunningPrograms()
    {
        var processes = Process.GetProcesses();
        try
        {
            return string.Join(", ", processes.Select(process => process.ProcessName).Distinct().Order());
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    /// <summary>空命令什么也不做,只要连得上,就说明程序已经在监听。</summary>
    private static async Task WaitUntilRunningAsync(Process program)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!await SingleInstance.SendAsync(Program.InstanceName, ""))
        {
            Assert.False(program.HasExited, $"The program exited with code {program.ExitCode} while starting");
            Assert.True(DateTime.UtcNow < deadline, "The program did not start listening within 30 seconds");
            await Task.Delay(200);
        }
    }

    /// <summary>剪贴板变化是异步送达的:等程序把这次复制连同来源应用一起存进数据库,之后按快捷键才一定看得到它。</summary>
    private static async Task WaitUntilRecordedAsync(string directory)
    {
        using var store = ClipStore.Open(directory);
        await UiThread.WaitUntilAsync(
            () => store.Items(new ItemQuery()).Any(item => item.Preview == Copied && item.SourceAppId == TargetApp.ExecutableName),
            "the program to record the copy together with the application it came from",
            10_000);
    }

    private static string ReadLog(string directory)
    {
        var log = new AppPaths(directory).Log;
        return File.Exists(log) ? File.ReadAllText(log) : "(no log file)";
    }

    private static void Stop(Process program)
    {
        if (!program.HasExited) program.Kill(entireProcessTree: true);
        program.WaitForExit();
    }

    private static void DeleteQuietly(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录残留不影响结果
        }
    }
}
