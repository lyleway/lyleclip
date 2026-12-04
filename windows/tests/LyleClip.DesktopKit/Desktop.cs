using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace LyleClip.DesktopKit;

/// <summary>桌面层面的测试操作:前台窗口、合成按键、窗口位置。</summary>
public static partial class Desktop
{
    [LibraryImport("user32.dll")]
    private static partial void keybd_event(byte virtualKey, byte scanCode, uint flags, nuint extraInfo);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint parameter, nint value, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll")]
    private static partial nint GetParent(nint window);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nuint wParam, nint lParam);

    /// <summary>HWND_BROADCAST:消息发给所有顶层窗口。</summary>
    private const nint Everyone = 0xFFFF;

    /// <summary>同步向窗口发消息:返回时对方已处理完。</summary>
    public static nint Send(nint window, uint message, nuint wParam = 0, nint lParam = 0) => SendMessage(window, message, wParam, lParam);

    /// <summary>向所有顶层窗口广播(异步投递,不会被无响应的窗口卡住)。</summary>
    public static void Broadcast(uint message) => PostMessage(Everyone, message, 0, 0);

    public static (int Left, int Top, int Width, int Height) Bounds(nint window)
    {
        GetWindowRect(window, out var rect);
        return (rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    /// <summary>
    /// 把"前台锁"的时限设为 0:没有人在操作的机器上,系统默认拒绝后台进程切换前台。
    /// 只作用于当前登录会话,不写入用户配置。
    /// </summary>
    static Desktop() => SystemParametersInfo(SetForegroundLockTimeout, 0, 0, SendChange);

    public static nint Foreground => PInvoke.GetForegroundWindow();

    /// <summary>前台线程的输入状态:激活窗口、焦点窗口、是否处在菜单模式。</summary>
    public static string DescribeInput()
    {
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        return GetGUIThreadInfo(0, ref info) ? $"active=0x{info.Active:X}, focus=0x{info.Focus:X}, flags=0x{info.Flags:X}" : "unavailable";
    }

    public static nint Taskbar => FindWindow("Shell_TrayWnd", null);

    /// <summary>窗口的样式位与扩展样式位。</summary>
    public static (long Style, long ExtendedStyle) Styles(nint window) => (GetWindowLongPtr(window, -16), GetWindowLongPtr(window, -20));

    /// <summary>窗口的类名、标题与所属进程,用在失败信息里说明"当时前台是谁"。</summary>
    public static string Describe(nint window)
    {
        if (window == 0) return "no window";
        Span<char> text = stackalloc char[128];
        var handle = new HWND(window);
        var className = new string(text[..PInvoke.GetClassName(handle, text)]);
        var title = new string(text[..PInvoke.GetWindowText(handle, text)]);
        const int Style = -16;
        return $"0x{window:X} {className} '{title}' of {OwnerOf(handle)}, visible={PInvoke.IsWindowVisible(handle)}, style=0x{GetWindowLongPtr(window, Style):X}, parent=0x{GetParent(window):X}";
    }

    /// <summary>窗口所属进程的标识。</summary>
    public static unsafe int ProcessIdOf(nint window)
    {
        uint processId;
        _ = PInvoke.GetWindowThreadProcessId(new HWND(window), &processId);
        return (int)processId;
    }

    private static string OwnerOf(HWND window)
    {
        try
        {
            return Process.GetProcessById(ProcessIdOf(window)).ProcessName;
        }
        catch (ArgumentException)
        {
            return "an unknown process";
        }
    }

    /// <summary>
    /// 请求系统把前台交给窗口。前台锁时限已清零,通常一次就成功;仍被拒绝时,先按一下 Alt 再请求是业界通行的绕过方式
    /// (它会让前台应用进入菜单模式,所以不作为首选)。产品代码不需要它:产品总是在用户刚刚操作过(热键、点击)之后才切换前台。
    /// </summary>
    public static async Task BringToFrontAsync(nint window)
    {
        PInvoke.SetForegroundWindow(new HWND(window));
        try
        {
            await UiThread.WaitUntilAsync(() => Foreground == window, "the window to become the foreground window", 500);
        }
        catch (Xunit.Sdk.XunitException)
        {
            const byte Alt = (byte)VirtualKey.Alt;
            keybd_event(Alt, 0, 0, 0);
            keybd_event(Alt, 0, (uint)KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP, 0);
            PInvoke.SetForegroundWindow(new HWND(window));
            await UiThread.WaitUntilAsync(() => Foreground == window, "the window to become the foreground window");
        }
    }

    /// <summary>按下所有键再倒序松开,和用户按组合键一样。</summary>
    public static void Chord(params VirtualKey[] keys) => Chord(1, keys);

    /// <summary>
    /// 同 <see cref="Chord(VirtualKey[])"/>,但最后一个键按下 <paramref name="keyDowns"/> 次再松开:
    /// 按住不放时键盘会连续发出"按下",用来验证热键不会因此重复触发。
    /// </summary>
    public static void Chord(int keyDowns, params VirtualKey[] keys)
    {
        var inputs = keys.Select(key => KeyEvent(key, up: false))
            .Concat(Enumerable.Repeat(KeyEvent(keys[^1], up: false), keyDowns - 1))
            .Concat(keys.Reverse().Select(key => KeyEvent(key, up: true)))
            .ToArray();
        SyntheticInput.Send(inputs);
    }

    /// <summary>单独按下或松开一个键,用来模拟"用户还按着修饰键"。</summary>
    public static void Key(VirtualKey key, bool up) => SyntheticInput.Send(KeyEvent(key, up));

    /// <summary>像用户敲字一样输入文本:目标窗口收到的是字符消息,与键盘布局无关。</summary>
    public static void Type(string text)
    {
        var inputs = text.SelectMany(character => new[] { CharacterEvent(character, up: false), CharacterEvent(character, up: true) }).ToArray();
        SyntheticInput.Send(inputs);
    }

    private static INPUT CharacterEvent(char character, bool up) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT { wScan = character, dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE | (up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0) },
        },
    };

    private static INPUT KeyEvent(VirtualKey key, bool up) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT { wVk = (VIRTUAL_KEY)key, dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0 },
        },
    };

    private const uint SetForegroundLockTimeout = 0x2001;
    private const uint SendChange = 0x2;

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size;
        public uint Flags;
        public nint Active;
        public nint Focus;
        public nint Capture;
        public nint MenuOwner;
        public nint MoveSize;
        public nint Caret;
        public Rect CaretRect;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
