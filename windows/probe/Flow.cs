using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Probe;

internal static partial class Program
{
    private const uint CfUnicodeText = 13;

    // ---- 窗口形态:哪种无边框做法在 Windows 上有圆角与阴影 ----

    private static string ShapeVariants()
    {
        var windows = new List<Window>
        {
            Shape(30, WindowStyle.None, ResizeMode.NoResize, chrome: false, transparent: false, round: true),
            Shape(350, WindowStyle.None, ResizeMode.CanResize, chrome: true, transparent: false, round: true),
            Shape(670, WindowStyle.None, ResizeMode.NoResize, chrome: false, transparent: true, round: false),
        };
        windows.ForEach(window => window.Show());
        Pump(TimeSpan.FromMilliseconds(1500));
        var stats = ScreenCapture(Path.Combine(_outDir, "screen-shapes.png"));
        windows.ForEach(window => window.Close());
        return stats;
    }

    private static Window Shape(double left, WindowStyle style, ResizeMode resize, bool chrome, bool transparent, bool round)
    {
        var body = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x2D, 0x6A, 0xE0)),
            CornerRadius = new CornerRadius(transparent ? 14 : 0),
            Margin = new Thickness(transparent ? 16 : 0),
            Child = new TextBlock { Text = $"{style}/{resize}\nchrome={chrome}\nalpha={transparent}", Foreground = Brushes.White, FontSize = 18, Margin = new Thickness(16) },
        };
        if (transparent)
        {
            body.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.5 };
        }
        var window = new Window
        {
            Width = 300, Height = 200, Left = left, Top = 30, WindowStyle = style, ResizeMode = resize,
            AllowsTransparency = transparent, Background = transparent ? Brushes.Transparent : Brushes.White,
            Topmost = true, ShowActivated = false, Content = body,
        };
        if (chrome)
        {
            System.Windows.Shell.WindowChrome.SetWindowChrome(window, new System.Windows.Shell.WindowChrome
            {
                CaptionHeight = 0, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false,
            });
        }
        if (round)
        {
            window.SourceInitialized += (_, _) =>
            {
                var hwnd = new HWND(new WindowInteropHelper(window).Handle);
                int corner = (int)DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
                unsafe
                {
                    var result = PInvoke.DwmSetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &corner, sizeof(int));
                    Report.Add($"[PROBE] dwm-corner left={left}: hresult=0x{result.Value:X}");
                }
            };
        }
        return window;
    }

    // ---- 剪贴板来源与隐私格式(原生接口读取,与产品用法一致) ----

    private static string FormatName(uint format)
    {
        Span<char> buffer = stackalloc char[256];
        var length = PInvoke.GetClipboardFormatName(format, buffer);
        return length > 0 ? new string(buffer[..length]) : $"#{format}";
    }

    private static string ReadClipboard()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            if (!PInvoke.OpenClipboard(HWND.Null))
            {
                System.Threading.Thread.Sleep(50);
                continue;
            }
            try
            {
                var names = new List<string>();
                var flags = new List<string>();
                for (var format = PInvoke.EnumClipboardFormats(0); format != 0; format = PInvoke.EnumClipboardFormats(format))
                {
                    var name = FormatName(format);
                    names.Add(name);
                    if (name is "ExcludeClipboardContentFromMonitorProcessing" or "CanIncludeInClipboardHistory" or "CanUploadToCloudClipboard")
                    {
                        flags.Add($"{name}={ReadDword(format)}");
                    }
                }
                return $"formats=[{string.Join(",", names)}] flags=[{string.Join(",", flags)}] text='{ReadText()}' owner={OwnerImage()}";
            }
            finally
            {
                PInvoke.CloseClipboard();
            }
        }
        return "clipboard stayed locked";
    }

    private static unsafe string ReadDword(uint format)
    {
        var handle = PInvoke.GetClipboardData(format);
        if (handle.IsNull) return "null";
        var global = new Windows.Win32.Foundation.HGLOBAL(handle.Value);
        var size = PInvoke.GlobalSize(global);
        var pointer = PInvoke.GlobalLock(global);
        try
        {
            return size >= 4 ? (*(int*)pointer).ToString() : $"size{size}";
        }
        finally
        {
            PInvoke.GlobalUnlock(global);
        }
    }

    private static unsafe string ReadText()
    {
        var handle = PInvoke.GetClipboardData(CfUnicodeText);
        if (handle.IsNull) return "";
        var global = new Windows.Win32.Foundation.HGLOBAL(handle.Value);
        var pointer = PInvoke.GlobalLock(global);
        try
        {
            return new string((char*)pointer);
        }
        finally
        {
            PInvoke.GlobalUnlock(global);
        }
    }

    private static string OwnerImage()
    {
        var owner = PInvoke.GetClipboardOwner();
        if (owner.IsNull) return "none";
        uint processId = 0;
        unsafe
        {
            PInvoke.GetWindowThreadProcessId(owner, &processId);
        }
        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        Span<char> buffer = stackalloc char[1024];
        uint length = (uint)buffer.Length;
        PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref length);
        var path = new string(buffer[..(int)length]);
        var info = FileVersionInfo.GetVersionInfo(path);
        return $"{Path.GetFileName(path)} description='{info.FileDescription}' product='{info.ProductName}'";
    }

    private static string WaitForClipboardChange(Action trigger)
    {
        var updates = 0;
        IntPtr Hook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == (int)PInvoke.WM_CLIPBOARDUPDATE) updates++;
            return IntPtr.Zero;
        }
        using var source = MessageWindow(Hook);
        PInvoke.AddClipboardFormatListener(new HWND(source.Handle));
        trigger();
        PumpUntil(() => updates > 0, TimeSpan.FromSeconds(5));
        PInvoke.RemoveClipboardFormatListener(new HWND(source.Handle));
        return updates > 0 ? ReadClipboard() : "no clipboard update arrived";
    }

    private static string ClipboardOwner(TargetProcess target) =>
        WaitForClipboardChange(() => target.Command("copy-plain", PumpUntil));

    private static string PrivacyFormats(TargetProcess target) =>
        WaitForClipboardChange(() => target.Command("copy-secret", PumpUntil));

    // ---- 热键呼出面板 → 回到原应用 → 模拟粘贴:产品的完整路径 ----

    private static string Describe(HWND window)
    {
        if (window.IsNull) return "none";
        Span<char> title = stackalloc char[128];
        Span<char> cls = stackalloc char[128];
        var titleLength = PInvoke.GetWindowText(window, title);
        var classLength = PInvoke.GetClassName(window, cls);
        uint processId = 0;
        unsafe
        {
            PInvoke.GetWindowThreadProcessId(window, &processId);
        }
        string process;
        try
        {
            process = Process.GetProcessById((int)processId).ProcessName;
        }
        catch (ArgumentException)
        {
            process = "?";
        }
        return $"{(nint)window}:{process}:{new string(cls[..classLength])}:'{new string(title[..titleLength])}'";
    }

    private static string ForceForeground(HWND window)
    {
        // 没有人操作的 CI 机器上,前台锁会拒绝普通调用;按一下 Alt 是业界通行的绕过方式
        PInvoke.keybd_event((byte)VIRTUAL_KEY.VK_MENU, 0, 0, 0);
        PInvoke.keybd_event((byte)VIRTUAL_KEY.VK_MENU, 0, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP, 0);
        PInvoke.SetForegroundWindow(window);
        return PumpUntil(() => PInvoke.GetForegroundWindow() == window, TimeSpan.FromSeconds(2)) ? "yes" : "no";
    }

    private static string HotkeyActivationPaste(TargetProcess target)
    {
        var targetWindow = new HWND((nint)target.Hwnd);
        var trace = new List<string>();

        // 与产品的面板同形:无边框、逐像素透明、圆角边框里放一个文本框
        var panelBox = new System.Windows.Controls.TextBox { FontSize = 20, Margin = new Thickness(20) };
        var panel = new Window
        {
            Width = 420, Height = 200, Left = 60, Top = 60, Topmost = true, ShowActivated = true,
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false,
            Content = new Border { CornerRadius = new CornerRadius(14), Background = Brushes.White, Margin = new Thickness(12), Child = panelBox },
        };
        HWND previous = default;
        HWND panelWindow = default;
        IntPtr Hook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != (int)PInvoke.WM_HOTKEY) return IntPtr.Zero;
            previous = PInvoke.GetForegroundWindow();
            trace.Add($"atHotkey={Describe(previous)}");
            panel.Show();
            panelWindow = new HWND(new WindowInteropHelper(panel).Handle);
            panel.Activate();
            PInvoke.SetForegroundWindow(panelWindow);
            panelBox.Focus();
            return IntPtr.Zero;
        }
        using var source = MessageWindow(Hook);
        var message = new HWND(source.Handle);
        var modifiers = HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT | HOT_KEY_MODIFIERS.MOD_SHIFT | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        var registered = PInvoke.RegisterHotKey(message, 2, modifiers, (uint)VIRTUAL_KEY.VK_F10);
        trace.Add($"messageWindow visible={(bool)PInvoke.IsWindowVisible(message)} foreground={PInvoke.GetForegroundWindow() == message}");
        var targetForeground = ForceForeground(targetWindow);
        trace.Add($"target={Describe(targetWindow)}");
        trace.Add($"afterForce={Describe(PInvoke.GetForegroundWindow())}");

        // 同一个面板连续呼出两次:第一次含 XAML 解析与 JIT,第二次是日常手感
        var latencies = new List<long>();
        var panelForeground = true;
        var panelFocus = true;
        var restoredPlain = true;
        var restoredTrick = "n/a";
        for (var round = 0; round < 2; round++)
        {
            panelWindow = default;
            trace.Add($"beforeChord{round}={Describe(PInvoke.GetForegroundWindow())}");
            var clock = Stopwatch.StartNew();
            Chord(VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_MENU, VIRTUAL_KEY.VK_SHIFT, VIRTUAL_KEY.VK_F10);
            panelForeground &= PumpUntil(() => !panelWindow.IsNull && PInvoke.GetForegroundWindow() == panelWindow, TimeSpan.FromSeconds(3));
            latencies.Add(clock.ElapsedMilliseconds);
            panelFocus &= panelBox.IsKeyboardFocused;
            trace.Add($"afterPanel{round}={Describe(PInvoke.GetForegroundWindow())}");
            panelBox.Clear();
            TypeText("abc");
            PumpUntil(() => panelBox.Text.Length >= 3, TimeSpan.FromSeconds(2));

            panel.Hide();
            PInvoke.SetForegroundWindow(previous);
            var restored = PumpUntil(() => PInvoke.GetForegroundWindow() == previous, TimeSpan.FromSeconds(2));
            restoredPlain &= restored;
            if (!restored) restoredTrick = ForceForeground(previous);
            trace.Add($"afterRestore{round}={Describe(PInvoke.GetForegroundWindow())}");
        }
        var typed = panelBox.Text;
        PInvoke.UnregisterHotKey(message, 2);

        SetClipboardText("pasted-into-target");
        Chord(VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_V);
        var pasted = PumpUntil(() => target.ReadText().Contains("pasted-into-target"), TimeSpan.FromSeconds(3));
        panel.Close();
        return $"hotkeyRegistered={(bool)registered} targetForeground={targetForeground} previousIsTarget={previous == targetWindow} " +
               $"panelForeground={panelForeground} panelKeyboardFocus={panelFocus} typed='{typed}' latenciesMs=[{string.Join(",", latencies)}] " +
               $"restoredPlain={restoredPlain} restoredTrick={restoredTrick} pastedIntoTarget={pasted} targetText='{target.ReadText()}' trace=[{string.Join(" | ", trace)}]";
    }

    private static void TypeText(string text)
    {
        var inputs = new List<INPUT>();
        foreach (var character in text)
        {
            foreach (var up in new[] { false, true })
            {
                inputs.Add(new INPUT
                {
                    type = INPUT_TYPE.INPUT_KEYBOARD,
                    Anonymous = new INPUT._Anonymous_e__Union
                    {
                        ki = new KEYBDINPUT
                        {
                            wScan = character,
                            dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE | (up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0),
                        },
                    },
                });
            }
        }
        PInvoke.SendInput(inputs.ToArray(), System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }
}
