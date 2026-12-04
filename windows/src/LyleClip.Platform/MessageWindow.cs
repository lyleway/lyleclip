using System.Windows.Interop;
using Windows.Win32.Foundation;

namespace LyleClip.Platform;

/// <summary>返回 true 表示消息已处理。</summary>
public delegate bool MessageHandler(nuint wParam, nint lParam);

/// <summary>
/// 不可见的窗口,承接全局热键、剪贴板变化与托盘图标的消息。它必须在界面线程创建,并随应用一直存在:
/// 热键和剪贴板监听都绑定在这个窗口的句柄上。
/// </summary>
public sealed class MessageWindow : IDisposable
{
    /// <summary>HWND_MESSAGE:作为父窗口时,窗口只参与消息收发,不出现在任何窗口枚举里。</summary>
    private static readonly nint MessageOnlyParent = new(-3);

    /// <summary>WS_EX_NOACTIVATE:窗口永远不会被激活。</summary>
    private const int NoActivate = 0x0800_0000;

    /// <summary>WS_EX_TOOLWINDOW:不出现在任务栏与 Alt+Tab 里。</summary>
    private const int ToolWindow = 0x80;

    /// <summary>WS_POPUP:不带标题栏和边框;没有 WS_VISIBLE,窗口始终不可见。</summary>
    private const int Popup = unchecked((int)0x8000_0000);

    private readonly HwndSource _source;
    private readonly Dictionary<uint, MessageHandler> _handlers = [];

    /// <param name="name">窗口名,只用于调试时辨认。</param>
    /// <param name="receivesBroadcasts">
    /// 系统向所有顶层窗口广播的消息(任务栏重建、系统设置变化)不会送到只收消息的窗口,
    /// 需要这些广播时窗口必须是不可见的顶层窗口。
    /// </param>
    public MessageWindow(string name, bool receivesBroadcasts = false)
    {
        // WPF 默认的窗口样式带 WS_VISIBLE | WS_OVERLAPPEDWINDOW:这样的窗口即使挂在 HWND_MESSAGE 下也能成为前台窗口,
        // 面板收起后系统会把键盘焦点交给它,用户的应用就拿不回焦点。样式清零并禁止激活,它就只是个收消息的壳
        _source = new HwndSource(new HwndSourceParameters(name)
        {
            ParentWindow = receivesBroadcasts ? 0 : MessageOnlyParent,
            WindowStyle = receivesBroadcasts ? Popup : 0,
            ExtendedWindowStyle = receivesBroadcasts ? NoActivate | ToolWindow : NoActivate,
        });
        _source.AddHook(Dispatch);
    }

    /// <summary>原生窗口句柄,公开成 <c>nint</c>:互操作类型不对外暴露。</summary>
    public nint Handle => _source.Handle;

    internal HWND Window => new(_source.Handle);

    /// <summary>同一条消息只有一个处理者,后订阅的会替换先前的。</summary>
    public void Subscribe(uint message, MessageHandler handler) => _handlers[message] = handler;

    public void Dispose()
    {
        _source.RemoveHook(Dispatch);
        _source.Dispose();
    }

    private nint Dispatch(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (_handlers.TryGetValue((uint)message, out var handler)) handled = handler((nuint)wParam, lParam);
        return 0;
    }
}
