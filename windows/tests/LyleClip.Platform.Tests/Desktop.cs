using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace LyleClip.Platform.Tests;

/// <summary>桌面层面的测试操作:前台窗口、合成按键、窗口位置。</summary>
internal static partial class Desktop
{
    [LibraryImport("user32.dll")]
    private static partial void keybd_event(byte virtualKey, byte scanCode, uint flags, nuint extraInfo);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll")]
    private static partial nint GetParent(nint window);

    public static (int Left, int Top, int Width, int Height) Bounds(nint window)
    {
        GetWindowRect(window, out var rect);
        return (rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    public static nint Foreground => PInvoke.GetForegroundWindow();

    public static nint Taskbar => FindWindow("Shell_TrayWnd", null);

    /// <summary>窗口的类名、标题与所属进程,用在失败信息里说明"当时前台是谁"。</summary>
    public static string Describe(nint window)
    {
        if (window == 0) return "no window";
        Span<char> text = stackalloc char[128];
        var handle = new HWND(window);
        var className = new string(text[..PInvoke.GetClassName(handle, text)]);
        var title = new string(text[..PInvoke.GetWindowText(handle, text)]);
        const int Style = -16;
        return $"0x{window:X} {className} '{title}' of {WindowOwner.Identity(handle)?.Id ?? "an unknown process"}, visible={PInvoke.IsWindowVisible(handle)}, style=0x{GetWindowLongPtr(window, Style):X}, parent=0x{GetParent(window):X}";
    }

    /// <summary>
    /// 没有人在操作的机器上,系统的前台锁会拒绝普通的切换请求;先按一下 Alt 是业界通行的绕过方式。
    /// 产品代码不需要它:产品总是在用户刚刚操作过(热键、点击)之后才切换前台。
    /// </summary>
    public static async Task BringToFrontAsync(nint window)
    {
        const byte Alt = (byte)VIRTUAL_KEY.VK_MENU;
        keybd_event(Alt, 0, 0, 0);
        keybd_event(Alt, 0, (uint)KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP, 0);
        PInvoke.SetForegroundWindow(new HWND(window));
        await UiThread.WaitUntilAsync(() => Foreground == window, "the window to become the foreground window");
    }

    /// <summary>按下所有键再倒序松开,和用户按组合键一样。</summary>
    public static void Chord(params VIRTUAL_KEY[] keys) => Chord(1, keys);

    /// <summary>
    /// 同 <see cref="Chord(VIRTUAL_KEY[])"/>,但最后一个键按下 <paramref name="keyDowns"/> 次再松开:
    /// 按住不放时键盘会连续发出"按下",用来验证热键不会因此重复触发。
    /// </summary>
    public static void Chord(int keyDowns, params VIRTUAL_KEY[] keys)
    {
        var inputs = keys.Select(key => KeyEvent(key, up: false))
            .Concat(Enumerable.Repeat(KeyEvent(keys[^1], up: false), keyDowns - 1))
            .Concat(keys.Reverse().Select(key => KeyEvent(key, up: true)))
            .ToArray();
        PInvoke.SendInput(inputs, Marshal.SizeOf<INPUT>());
    }

    /// <summary>单独按下或松开一个键,用来模拟"用户还按着修饰键"。</summary>
    public static void Key(VIRTUAL_KEY key, bool up) => PInvoke.SendInput([KeyEvent(key, up)], Marshal.SizeOf<INPUT>());

    private static INPUT KeyEvent(VIRTUAL_KEY key, bool up) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT { wVk = key, dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0 },
        },
    };

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
