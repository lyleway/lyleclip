using System.Windows;
using LyleClip.App.Hosting;
using LyleClip.Core;
using LyleClip.Core.Settings;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App;

internal static class Program
{
    /// <summary>区分本程序的单实例标识,命令也经由它转交给正在运行的实例。</summary>
    internal const string InstanceName = "LyleClip";

    [STAThread]
    private static int Main(string[] arguments)
    {
        var command = AppCommands.FromArguments(arguments);
        using var instance = SingleInstance.TryAcquire(InstanceName);
        if (instance is null) return HandOver(command);

        var paths = AppPaths.FromEnvironment();
        LogFile.Attach(paths.Log);
        var settings = new SettingsStore(paths.Settings);
        // 界面文字在创建时读取,界面语言必须在创建任何界面之前确定
        UiCulture.Apply(settings.Current.Language);

        var app = new App();
        app.InitializeComponent();
        var launch = new Launch(instance, paths, settings, command);
        AppHost? host = null;
        // 运行时对象在消息循环里装配:启动时发起的异步工作靠循环的同步上下文回到界面线程,循环起来之前这个上下文还不存在
        app.Startup += (_, _) =>
        {
            host = StartHost(() => AppHost.Start(app, launch), ShowStartupFailure);
            if (host is null) app.Shutdown(1);
        };
        app.Exit += (_, _) => host?.Dispose();
        return app.Run();
    }

    /// <summary>
    /// 启动失败时继续运行没有意义:数据库打不开(磁盘已满、数据目录没有写权限)就没有历史可用;
    /// 装配中任何别的环节出了意外,留下的也只是一个占着单实例名、没有任何界面的进程,再次启动还唤不出它。
    /// 所以不论哪一种错误都记入日志并告知用户,由调用方退出。
    /// </summary>
    internal static AppHost? StartHost(Func<AppHost> start, Action notifyFailure)
    {
        try
        {
            return start();
        }
        catch (Exception error)
        {
            Log.Error("Starting LyleClip failed", error);
            notifyFailure();
            return null;
        }
    }

    private static void ShowStartupFailure() =>
        MessageBox.Show(Strings.StartupFailedMessage, Strings.StartupFailedTitle, MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>
    /// 已经有实例在运行:把命令转交给它,本进程退出。不带命令地再次启动就是回到设置:
    /// 托盘图标被隐藏时,这是找回设置的入口。
    /// </summary>
    private static int HandOver(AppCommand? command) =>
        SingleInstance.SendAsync(InstanceName, $"--{(command ?? AppCommand.Settings).Name()}").GetAwaiter().GetResult() ? 0 : 1;
}
