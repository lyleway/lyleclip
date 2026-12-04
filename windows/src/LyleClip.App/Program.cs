using LyleClip.App.Hosting;
using LyleClip.Core;
using LyleClip.Core.Settings;
using LyleClip.Platform.Shell;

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

        var app = new App(new Launch(instance, paths, settings, command));
        app.InitializeComponent();
        return app.Run();
    }

    /// <summary>
    /// 已经有实例在运行:把命令转交给它,本进程退出。不带命令地再次启动就是回到设置:
    /// 托盘图标被隐藏时,这是找回设置的入口。
    /// </summary>
    private static int HandOver(AppCommand? command) =>
        SingleInstance.SendAsync(InstanceName, $"--{(command ?? AppCommand.Settings).Name()}").GetAwaiter().GetResult() ? 0 : 1;
}
