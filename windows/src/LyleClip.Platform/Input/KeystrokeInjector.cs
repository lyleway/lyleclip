using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace LyleClip.Platform.Input;

/// <summary>向当前拥有键盘焦点的窗口合成按键。</summary>
internal static class KeystrokeInjector
{
    private const int ReleasePollMs = 10;

    private static readonly VIRTUAL_KEY[] Modifiers =
    [
        VIRTUAL_KEY.VK_LWIN, VIRTUAL_KEY.VK_RWIN, VIRTUAL_KEY.VK_LMENU, VIRTUAL_KEY.VK_RMENU,
        VIRTUAL_KEY.VK_LSHIFT, VIRTUAL_KEY.VK_RSHIFT, VIRTUAL_KEY.VK_LCONTROL, VIRTUAL_KEY.VK_RCONTROL,
    ];

    /// <summary>
    /// 发送 Ctrl+V。合成按键会和键盘上仍被按住的修饰键叠加:用热键触发的粘贴,用户多半还没松开 Win 与 Alt,
    /// 此时直接发送,目标应用收到的是 Win+Alt+Ctrl+V。先等修饰键全部松开;超过 <paramref name="timeout"/> 仍按着就照发。
    /// </summary>
    public static async Task PasteAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (AnyModifierDown() && DateTime.UtcNow < deadline) await Task.Delay(ReleasePollMs);
        Send(KeyEvent(VIRTUAL_KEY.VK_CONTROL, up: false), KeyEvent(VIRTUAL_KEY.VK_V, up: false), KeyEvent(VIRTUAL_KEY.VK_V, up: true), KeyEvent(VIRTUAL_KEY.VK_CONTROL, up: true));
    }

    private static bool AnyModifierDown() => Modifiers.Any(key => (PInvoke.GetAsyncKeyState((int)key) & 0x8000) != 0);

    private static void Send(params INPUT[] inputs) => PInvoke.SendInput(inputs, Marshal.SizeOf<INPUT>());

    private static INPUT KeyEvent(VIRTUAL_KEY key, bool up) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT { wVk = key, dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0 },
        },
    };
}
