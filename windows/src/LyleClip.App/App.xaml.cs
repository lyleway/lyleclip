using System.Windows;
using System.Windows.Threading;
using LyleClip.App.Hosting;
using LyleClip.Core;
using LyleClip.Core.Storage;
using LyleClip.Presentation;

namespace LyleClip.App;

internal sealed partial class App : Application
{
    private readonly Launch _launch;
    private AppHost? _host;

    public App(Launch launch)
    {
        _launch = launch;
        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error($"Unhandled exception (terminating: {e.IsTerminating}): {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => Log.Error("A background task failed", e.Exception);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            _host = AppHost.Start(this, _launch);
        }
        catch (Exception error) when (error is SqlException or IOException or UnauthorizedAccessException)
        {
            // 数据库打不开(磁盘已满、数据目录没有写权限):没有历史可用,继续运行没有意义
            Log.Error("Opening the clipboard history failed", error);
            MessageBox.Show(Strings.StartupFailedMessage, Strings.StartupFailedTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// 界面事件里的意外错误只记录、不让程序退出:剪贴板管理器在后台常驻,
    /// 因为某次点击出了错就中断剪贴板的记录,代价比继续运行大得多。
    /// </summary>
    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("An error occurred in the user interface", e.Exception);
        e.Handled = true;
    }
}
