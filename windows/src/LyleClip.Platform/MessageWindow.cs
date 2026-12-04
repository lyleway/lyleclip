using System.Windows.Interop;
using Windows.Win32.Foundation;

namespace LyleClip.Platform;

/// <summary>返回 true 表示消息已处理。</summary>
public delegate bool MessageHandler(nuint wParam, nint lParam);

/// <summary>
/// 不可见、只收消息的窗口,承接全局热键与剪贴板变化通知。它必须在界面线程创建,并随应用一直存在:
/// 热键和剪贴板监听都绑定在这个窗口的句柄上。
/// </summary>
public sealed class MessageWindow : IDisposable
{
    /// <summary>HWND_MESSAGE:作为父窗口时,窗口只参与消息收发,不出现在任何窗口枚举里。</summary>
    private static readonly nint MessageOnlyParent = new(-3);

    private readonly HwndSource _source;
    private readonly Dictionary<uint, MessageHandler> _handlers = [];

    public MessageWindow(string className)
    {
        _source = new HwndSource(new HwndSourceParameters(className) { ParentWindow = MessageOnlyParent });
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
