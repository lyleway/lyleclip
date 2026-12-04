using System.Windows;
using LyleClip.App.Hosting;
using LyleClip.App.Panel;
using LyleClip.Core;
using LyleClip.Core.Settings;
using LyleClip.DesktopKit;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Tests;

/// <summary>
/// 完整的应用:数据库、剪贴板监听、全局快捷键、面板、托盘与各个窗口,装配方式与 <c>Program.Main</c> 相同,只是跑在测试进程里。
/// 快捷键换成不会被别的程序占用的 Ctrl+Alt+Shift+F13…F16。
/// </summary>
internal sealed class Product : IDisposable
{
    private const HotKeyModifiers Modifiers = HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift;

    private readonly SingleInstance _instance;
    private readonly AppHost _host;

    private Product(string directory, string instanceName)
    {
        Directory = directory;
        InstanceName = instanceName;
        _instance = SingleInstance.TryAcquire(instanceName) ?? throw new InvalidOperationException($"The instance name {instanceName} is taken");
        var paths = new AppPaths(directory);
        var settings = new SettingsStore(paths.Settings);
        settings.Update(current => current with
        {
            HotKey = Spec(VirtualKey.F13),
            CursorHotKey = Spec(VirtualKey.F14),
            PasteLatestPlainTextHotKey = Spec(VirtualKey.F15),
            PauseHotKey = Spec(VirtualKey.F16),
        });
        _host = AppHost.Start(Application.Current, new Launch(_instance, paths, settings, null));
    }

    public string Directory { get; }

    public string InstanceName { get; }

    public static HotKeySpec Spec(VirtualKey key) => new((uint)key, Modifiers);

    /// <summary>数据目录不给就是全新安装。调用方负责在不再需要时用 <see cref="Delete"/> 清理。</summary>
    public static Product Start(string? directory = null)
    {
        var path = directory ?? Path.Combine(Path.GetTempPath(), $"lyleclip-e2e-{Guid.NewGuid():N}");
        return new Product(path, $"LyleClip.E2E.{Guid.NewGuid():N}");
    }

    /// <summary>应用的面板窗口:同一时刻只有一个应用在运行,按窗口类型找到它。</summary>
    public static PanelWindow Panel => Application.Current.Windows.OfType<PanelWindow>().ToList() is [var panel]
        ? panel
        : throw new InvalidOperationException($"The application must have exactly one panel window; its windows are: {OpenWindows()}");

    private static string OpenWindows() =>
        string.Join(", ", Application.Current.Windows.OfType<Window>().Select(window => $"{window.GetType().Name} (visible: {window.IsVisible})"));

    /// <summary>像用户一样按下某个快捷键。</summary>
    public static void Press(VirtualKey key) => Desktop.Chord(VirtualKey.Control, VirtualKey.Alt, VirtualKey.Shift, key);

    public Task<bool> SendCommandAsync(AppCommand command) => SingleInstance.SendAsync(InstanceName, $"--{command.Name()}");

    public void Dispose()
    {
        _host.Dispose();
        _instance.Dispose();
        Assert.Empty(Application.Current.Windows.OfType<PanelWindow>());
    }

    /// <summary>删除这次运行的数据目录(只删我们自己创建的临时目录)。</summary>
    public void Delete() => System.IO.Directory.Delete(Directory, recursive: true);
}
