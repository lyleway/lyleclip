using System.Windows;
using System.Windows.Interop;
using LyleClip.Platform.Input;

namespace LyleClip.App.Dialogs;

/// <summary>
/// 应用没有主窗口,设置、查看器等窗口都是按需弹出的:同一种窗口只开一个,再次打开就是把已有的带到前面。
/// </summary>
internal sealed class WindowCoordinator
{
    private readonly Dictionary<string, Window> _singletons = [];

    /// <summary>打开 <paramref name="id"/> 对应的窗口;已经开着就把它带到前面,不再创建第二个。</summary>
    public void Present(string id, Func<Window> create)
    {
        if (_singletons.TryGetValue(id, out var existing))
        {
            Show(existing);
            return;
        }
        var window = create();
        _singletons[id] = window;
        window.Closed += (_, _) => _singletons.Remove(id);
        Show(window);
    }

    /// <summary>已经打开的单例窗口,没开着时为 null。给由它发起的文件对话框当所有者,对话框才会盖在它上面。</summary>
    public Window? Find(string id) => _singletons.GetValueOrDefault(id);

    /// <summary>打开一个用完即关的窗口(编辑器等),可以同时开多个。</summary>
    public static void Show(Window window)
    {
        if (!window.IsVisible) window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        Raise(window);
    }

    /// <summary>
    /// 把窗口带到最前并获得键盘焦点。窗口常常是全局快捷键或再次启动时弹出的,
    /// 此时本进程并不在前台,单靠 Activate 会被系统拒绝而只在任务栏闪烁。
    /// </summary>
    public static void Raise(Window window)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        if (!WindowActivation.Take(handle)) window.Activate();
    }
}
