using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace LyleClip.TestTarget;

/// <summary>
/// 命令协议(都在 <c>args[0]</c> 指定的目录里,以文件交换):
/// <c>cmd.txt</c> 第一行是命令名,其余是参数;处理完先写 <c>result.txt</c>,再写 <c>ack.txt</c>。
/// 启动后写 <c>ready.txt</c>(窗口句柄);文本框内容持续写入 <c>text.txt</c>;意外崩溃时把原因写入 <c>crash.txt</c>。
/// </summary>
internal static class App
{
    /// <summary>文件被别的程序占着时,最多等这么久。</summary>
    private const int FileRetrySeconds = 10;

    [STAThread]
    private static int Main(string[] args)
    {
        var directory = args[0];
        AppDomain.CurrentDomain.UnhandledException += (_, e) => RecordCrash(directory, e.ExceptionObject.ToString() ?? "");
        var box = new TextBox { AcceptsReturn = true, FontSize = 20 };
        var window = new Window { Title = "LyleClip test target", Width = 500, Height = 300, Left = 500, Top = 60, Content = box };
        Journal.Attach(window, box);
        window.Loaded += (_, _) =>
        {
            window.Activate();
            box.Focus();
            Publish(Path.Combine(directory, "ready.txt"), new WindowInteropHelper(window).Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (_, _) => Poll(directory, window, box);
        timer.Start();
        return new Application().Run(window);
    }

    private static void Poll(string directory, Window window, TextBox box)
    {
        Publish(Path.Combine(directory, "text.txt"), box.Text);
        var command = Path.Combine(directory, "cmd.txt");
        if (!File.Exists(command)) return;
        var lines = Retrying(() => File.ReadAllText(command)).Split('\n', 2);
        Retrying(() => File.Delete(command));
        if (lines[0].Trim() == "stop")
        {
            window.Close();
            return;
        }
        Publish(Path.Combine(directory, "result.txt"), Run(lines[0].Trim(), lines.Length > 1 ? lines[1] : ""));
        Publish(Path.Combine(directory, "ack.txt"), lines[0].Trim());
    }

    /// <summary>目标应用不能因为一次失败的剪贴板操作崩掉,否则测试只会看到超时;失败原样回传给测试。</summary>
    private static string Run(string command, string argument)
    {
        try
        {
            return Commands.Execute(command, argument);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.Runtime.InteropServices.ExternalException or IOException)
        {
            return "error: " + exception;
        }
    }

    /// <summary>先写临时文件再改名,读取方不会读到写了一半的内容。</summary>
    private static void Publish(string path, string content)
    {
        var staging = path + ".tmp";
        Retrying(() => File.WriteAllText(staging, content));
        Retrying(() => File.Move(staging, path, overwrite: true));
    }

    /// <summary>
    /// 对方正打开着文件、杀毒软件或搜索索引正在扫描刚写出的文件时,读写、改名与删除都会被拒绝。稍等重试,
    /// 而不是让整个目标应用崩掉:崩掉之后测试只看得到命令没有回应。
    /// </summary>
    private static T Retrying<T>(Func<T> operation)
    {
        var deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency * FileRetrySeconds;
        while (true)
        {
            try
            {
                return operation();
            }
            catch (Exception exception) when ((exception is IOException or UnauthorizedAccessException) && Stopwatch.GetTimestamp() < deadline)
            {
                Thread.Sleep(5);
            }
        }
    }

    private static void Retrying(Action operation) => Retrying(() =>
    {
        operation();
        return 0;
    });

    private static void RecordCrash(string directory, string reason)
    {
        try
        {
            File.WriteAllText(Path.Combine(directory, "crash.txt"), reason);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 已经在崩溃途中:写下原因最好,写不下来也不必再添乱
        }
    }
}
