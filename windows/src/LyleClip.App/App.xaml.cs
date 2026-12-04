using System.Windows;
using System.Windows.Threading;
using LyleClip.Core;

namespace LyleClip.App;

/// <summary>
/// 应用外壳:资源、主题与兜底的错误记录。WPF 在 Application 的构造函数里就排好了 OnStartup,
/// 外壳因此不装配任何运行时对象,那是 <see cref="Program"/> 的事;测试也就能只创建外壳,而不会连带启动一个完整的应用。
/// </summary>
internal sealed partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error($"Unhandled exception (terminating: {e.IsTerminating}): {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => Log.Error("A background task failed", e.Exception);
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
