using System.Runtime.InteropServices;
using LyleClip.Core;
using LyleClip.Core.Settings;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace LyleClip.Platform.Input;

public enum HotKeyRegistration
{
    Registered,

    /// <summary>组合键已被系统或别的程序占用。</summary>
    InUse,

    Failed,
}

/// <summary>系统级全局快捷键:绑定在消息窗口上,不需要任何额外权限。只在界面线程使用。</summary>
public sealed class HotKeyCenter : IDisposable
{
    /// <summary>ERROR_HOTKEY_ALREADY_REGISTERED</summary>
    private const int AlreadyRegistered = 1409;

    private readonly MessageWindow _window;
    private readonly Dictionary<int, Action> _actions = [];

    public HotKeyCenter(MessageWindow window)
    {
        _window = window;
        window.Subscribe(PInvoke.WM_HOTKEY, OnHotKey);
    }

    /// <summary>
    /// 注册(已有同编号的先注销)。按住不放不会重复触发。
    /// 动作在收到热键消息的当下同步执行:系统此刻才允许本程序把窗口带到前台。
    /// </summary>
    public HotKeyRegistration Register(int id, HotKeySpec spec, Action action)
    {
        Unregister(id);
        var modifiers = (HOT_KEY_MODIFIERS)(uint)spec.Modifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (!PInvoke.RegisterHotKey(_window.Window, id, modifiers, spec.VirtualKey))
        {
            var error = Marshal.GetLastPInvokeError();
            Log.Error($"Registering hotkey {id} failed with error {error}");
            return error == AlreadyRegistered ? HotKeyRegistration.InUse : HotKeyRegistration.Failed;
        }
        _actions[id] = action;
        return HotKeyRegistration.Registered;
    }

    /// <summary>未设置的快捷键要注销,否则用户清除快捷键后旧组合键仍然生效。</summary>
    public void Unregister(int id)
    {
        if (_actions.Remove(id)) PInvoke.UnregisterHotKey(_window.Window, id);
    }

    public void Dispose()
    {
        foreach (var id in _actions.Keys.ToArray()) Unregister(id);
    }

    private bool OnHotKey(nuint wParam, nint lParam)
    {
        if (!_actions.TryGetValue((int)wParam, out var action)) return false;
        action();
        return true;
    }
}
