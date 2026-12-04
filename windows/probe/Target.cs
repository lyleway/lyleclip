using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Probe;

/// 探针里的"另一个应用":带文本框的窗口,按命令文件改写剪贴板,并把文本框内容落盘。
internal static class Target
{
    public static int Run(string dir)
    {
        var box = new TextBox { AcceptsReturn = true, FontSize = 20 };
        var window = new Window { Title = "probe-target", Width = 500, Height = 300, Left = 500, Top = 60, Content = box };
        window.Loaded += (_, _) =>
        {
            window.Activate();
            box.Focus();
            File.WriteAllText(Path.Combine(dir, "ready.txt"), new WindowInteropHelper(window).Handle.ToInt64().ToString());
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            var staging = Path.Combine(dir, "text.tmp");
            File.WriteAllText(staging, box.Text);
            File.Move(staging, Path.Combine(dir, "text.txt"), overwrite: true);
            var command = Path.Combine(dir, "cmd.txt");
            if (!File.Exists(command)) return;
            var name = File.ReadAllText(command).Trim();
            File.Delete(command);
            Execute(name, window);
            File.WriteAllText(Path.Combine(dir, $"ack-{name}.txt"), "");
        };
        timer.Start();
        return new Application().Run(window);
    }

    private static void Execute(string command, Window window)
    {
        switch (command)
        {
            case "copy-plain":
                SetClipboard(new DataObject("Text", "from-target"));
                break;
            case "copy-secret":
                var secret = new DataObject();
                secret.SetText("s3cret");
                secret.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(BitConverter.GetBytes(1)));
                secret.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
                secret.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
                SetClipboard(secret);
                break;
            case "stop":
                window.Close();
                break;
        }
    }

    private static void SetClipboard(IDataObject data)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(data, true);
                return;
            }
            catch (COMException) when (attempt < 10)
            {
                System.Threading.Thread.Sleep(50);
            }
        }
    }
}

/// 父进程侧对目标进程的遥控。
internal sealed class TargetProcess : IDisposable
{
    private readonly string _dir;
    private readonly Process _process;

    private TargetProcess(string dir, Process process)
    {
        _dir = dir;
        _process = process;
    }

    public long Hwnd => long.Parse(File.ReadAllText(Path.Combine(_dir, "ready.txt")));

    public static TargetProcess Start(string dir, Func<Func<bool>, TimeSpan, bool> pumpUntil)
    {
        Directory.CreateDirectory(dir);
        var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--target \"{dir}\"") { UseShellExecute = false })!;
        var target = new TargetProcess(dir, process);
        if (!pumpUntil(() => File.Exists(Path.Combine(dir, "ready.txt")), TimeSpan.FromSeconds(20)))
        {
            target.Dispose();
            throw new TimeoutException("target did not become ready");
        }
        return target;
    }

    public void Command(string name, Func<Func<bool>, TimeSpan, bool> pumpUntil)
    {
        var ack = Path.Combine(_dir, $"ack-{name}.txt");
        File.Delete(ack);
        File.WriteAllText(Path.Combine(_dir, "cmd.txt"), name);
        if (!pumpUntil(() => File.Exists(ack), TimeSpan.FromSeconds(5))) throw new TimeoutException($"target ignored {name}");
    }

    public string ReadText()
    {
        try
        {
            return File.ReadAllText(Path.Combine(_dir, "text.txt"));
        }
        catch (IOException)
        {
            return "";
        }
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill();
        }
        _process.Dispose();
    }
}
