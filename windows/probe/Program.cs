using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using WinBitmapDecoder = Windows.Graphics.Imaging.BitmapDecoder;
using WinOcrEngine = Windows.Media.Ocr.OcrEngine;
using WinStream = Windows.Storage.Streams.InMemoryRandomAccessStream;

namespace Probe;

internal static partial class Program
{
    private static readonly List<string> Report = new();
    private static string _outDir = "";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--target") return Target.Run(args[1]);
        if (args.Contains("--noop"))
        {
            // 冷启动计时用:只创建 WPF 与一个隐藏窗口就退出
            var hidden = new Window { Width = 1, Height = 1, ShowInTaskbar = false, WindowStyle = WindowStyle.None };
            hidden.Show();
            hidden.Close();
            return 0;
        }

        _outDir = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "out");
        Directory.CreateDirectory(_outDir);

        Run("env", Env);
        Run("offscreen-render", OffscreenRender);
        Run("window-screenshot", WindowScreenshot);
        Run("backdrop-screenshot", BackdropScreenshot);
        Run("clipboard-listener", ClipboardListener);
        Run("hotkey-sendinput", Hotkey);
        Run("window-shapes", ShapeVariants);
        Run("sendinput-paste", SendInputPaste);
        Run("tray-icon", TrayIcon);
        Run("sqlite", Sqlite);
        Run("ocr", Ocr);
        using (var target = TargetProcess.Start(Path.Combine(_outDir, "target"), PumpUntil))
        {
            Run("clipboard-owner", () => ClipboardOwner(target));
            Run("clipboard-privacy-formats", () => PrivacyFormats(target));
            Run("hotkey-activation-paste", () => HotkeyActivationPaste(target));
        }
        Run("memory", () => $"workingSet={Process.GetCurrentProcess().WorkingSet64 / 1024 / 1024} MB");

        File.WriteAllLines(Path.Combine(_outDir, "report.txt"), Report);
        return 0;
    }

    private static void Run(string name, Func<string> body)
    {
        var timer = Stopwatch.StartNew();
        string line;
        try
        {
            line = $"[PROBE] {name}: OK ({timer.ElapsedMilliseconds} ms) {body()}";
        }
        catch (Exception error)
        {
            line = $"[PROBE] {name}: FAIL ({timer.ElapsedMilliseconds} ms) {error.GetType().Name}: {error.Message}";
        }
        Console.WriteLine(line);
        Report.Add(line);
    }

    private static string Env()
    {
        var process = Process.GetCurrentProcess();
        return string.Join(" | ",
            $"os={Environment.OSVersion}",
            $"interactive={Environment.UserInteractive}",
            $"session={process.SessionId}",
            $"screen={PInvoke.GetSystemMetrics(Windows.Win32.UI.WindowsAndMessaging.SYSTEM_METRICS_INDEX.SM_CXSCREEN)}x{PInvoke.GetSystemMetrics(Windows.Win32.UI.WindowsAndMessaging.SYSTEM_METRICS_INDEX.SM_CYSCREEN)}",
            $"foreground={(nint)PInvoke.GetForegroundWindow()}",
            $"arch={RuntimeInformation.OSArchitecture}",
            $"runtime={RuntimeInformation.FrameworkDescription}");
    }

    // ---- 离屏渲染:不依赖交互桌面,用来做 UI 快照 ----

    private static FrameworkElement SampleVisual() =>
        new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xF0)),
            Padding = new Thickness(16),
            Margin = new Thickness(12),
            Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.3 },
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "LyleClip 剪贴板 – Hello 你好", FontSize = 18, FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI") },
                    new TextBlock { Text = "def hello_world():\n    print(\"Hello\")", FontFamily = new FontFamily("Consolas"), Foreground = Brushes.DarkRed },
                },
            },
        };

    private static string OffscreenRender()
    {
        var visual = SampleVisual();
        visual.Measure(new Size(320, double.PositiveInfinity));
        visual.Arrange(new Rect(visual.DesiredSize));
        visual.UpdateLayout();
        var pixelWidth = (int)Math.Ceiling(visual.ActualWidth * 2);
        var pixelHeight = (int)Math.Ceiling(visual.ActualHeight * 2);
        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var path = Path.Combine(_outDir, "offscreen.png");
        SavePng(bitmap, path);
        return $"{pixelWidth}x{pixelHeight} distinctColors={DistinctColors(bitmap)}";
    }

    private static void SavePng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static int DistinctColors(BitmapSource bitmap)
    {
        var stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        var colors = new HashSet<int>();
        for (var i = 0; i + 3 < pixels.Length; i += 4) colors.Add(BitConverter.ToInt32(pixels, i));
        return colors.Count;
    }

    // ---- 真实窗口截图:验证 runner 是否有交互桌面 ----

    private static string WindowScreenshot()
    {
        var window = new Window
        {
            Width = 420, Height = 220, Left = 80, Top = 80, Topmost = true, Title = "probe",
            Content = SampleVisual(),
        };
        window.Show();
        Pump(TimeSpan.FromMilliseconds(800));
        var stats = ScreenCapture(Path.Combine(_outDir, "screen-window.png"));
        window.Close();
        return stats;
    }

    private static string BackdropScreenshot()
    {
        var window = new Window
        {
            Width = 420, Height = 220, Left = 80, Top = 80, Topmost = true, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, Background = Brushes.Transparent, AllowsTransparency = false,
            Content = new TextBlock { Text = "Acrylic?", FontSize = 40, Margin = new Thickness(40) },
        };
        System.Windows.Shell.WindowChrome.SetWindowChrome(window, new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = 0, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(-1),
            ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = false,
        });
        window.SourceInitialized += (_, _) =>
        {
            var helper = new WindowInteropHelper(window);
            var source = HwndSource.FromHwnd(helper.Handle)!;
            source.CompositionTarget.BackgroundColor = Colors.Transparent;
            var hwnd = new HWND(helper.Handle);
            unsafe
            {
                int corner = (int)DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
                PInvoke.DwmSetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &corner, sizeof(int));
                int backdrop = 3; // DWMSBT_TRANSIENTWINDOW = 亚克力
                PInvoke.DwmSetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE, &backdrop, sizeof(int));
            }
        };
        window.Show();
        Pump(TimeSpan.FromMilliseconds(1200));
        var stats = ScreenCapture(Path.Combine(_outDir, "screen-backdrop.png"));
        window.Close();
        return stats;
    }

    private static string ScreenCapture(string path)
    {
        var bounds = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        using var bitmap = new System.Drawing.Bitmap(bounds.Width, bounds.Height);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(bounds.Location, System.Drawing.Point.Empty, bounds.Size);
        }
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        var colors = new HashSet<int>();
        for (var y = 0; y < bitmap.Height; y += 7)
        {
            for (var x = 0; x < bitmap.Width; x += 7) colors.Add(bitmap.GetPixel(x, y).ToArgb());
        }
        return $"{bounds.Width}x{bounds.Height} sampledDistinctColors={colors.Count}";
    }

    // ---- 剪贴板监听、全局热键、模拟粘贴 ----

    private static HwndSource MessageWindow(HwndSourceHook hook)
    {
        var source = new HwndSource(new HwndSourceParameters("LyleClipProbe") { ParentWindow = new IntPtr(-3), Width = 0, Height = 0 });
        source.AddHook(hook);
        return source;
    }

    private static string ClipboardListener()
    {
        var updates = 0;
        IntPtr Hook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == (int)PInvoke.WM_CLIPBOARDUPDATE) updates++;
            return IntPtr.Zero;
        }
        using var source = MessageWindow(Hook);
        var handle = new HWND(source.Handle);
        var added = PInvoke.AddClipboardFormatListener(handle);
        var before = PInvoke.GetClipboardSequenceNumber();
        SetClipboardText("probe-clipboard");
        Pump(TimeSpan.FromMilliseconds(300));
        PumpUntil(() => updates > 0, TimeSpan.FromSeconds(3));
        PInvoke.RemoveClipboardFormatListener(handle);
        return $"added={(bool)added} updates={updates} sequence {before}->{PInvoke.GetClipboardSequenceNumber()}";
    }

    private static string Hotkey()
    {
        var hits = 0;
        IntPtr Hook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == (int)PInvoke.WM_HOTKEY && wParam.ToInt32() == 1) hits++;
            return IntPtr.Zero;
        }
        using var source = MessageWindow(Hook);
        var handle = new HWND(source.Handle);
        var modifiers = HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT | HOT_KEY_MODIFIERS.MOD_SHIFT | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        var registered = PInvoke.RegisterHotKey(handle, 1, modifiers, (uint)VIRTUAL_KEY.VK_F11);
        var sent = Chord(VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_MENU, VIRTUAL_KEY.VK_SHIFT, VIRTUAL_KEY.VK_F11);
        PumpUntil(() => hits > 0, TimeSpan.FromSeconds(3));
        PInvoke.UnregisterHotKey(handle, 1);
        return $"registered={(bool)registered} injectedEvents={sent} hits={hits}";
    }

    private static string SendInputPaste()
    {
        var box = new System.Windows.Controls.TextBox { FontSize = 20, AcceptsReturn = true };
        var window = new Window { Width = 400, Height = 200, Left = 60, Top = 60, Topmost = true, Content = box };
        window.Show();
        window.Activate();
        var hwnd = new HWND(new WindowInteropHelper(window).Handle);
        PInvoke.SetForegroundWindow(hwnd);
        box.Focus();
        var foregroundOk = PumpUntil(() => PInvoke.GetForegroundWindow() == hwnd, TimeSpan.FromSeconds(2));
        SetClipboardText("pasted-by-probe");
        var sent = Chord(VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_V);
        PumpUntil(() => box.Text.Length > 0, TimeSpan.FromSeconds(2));
        var text = box.Text;
        window.Close();
        return $"foreground={foregroundOk} injectedEvents={sent} text='{text}'";
    }

    private static string TrayIcon()
    {
        using var icon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application, Text = "probe", Visible = true,
        };
        return $"visible={icon.Visible}";
    }

    private static uint Chord(params VIRTUAL_KEY[] keys)
    {
        var inputs = new List<INPUT>();
        inputs.AddRange(keys.Select(key => KeyEvent(key, up: false)));
        inputs.AddRange(keys.Reverse().Select(key => KeyEvent(key, up: true)));
        return PInvoke.SendInput(inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    private static INPUT KeyEvent(VIRTUAL_KEY key, bool up) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT { wVk = key, dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0 },
        },
    };

    private static void SetClipboardText(string text)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(text, true);
                return;
            }
            catch (COMException) when (attempt < 10)
            {
                Thread.Sleep(50);
            }
        }
    }

    // ---- SQLite 与 OCR ----

    private static string Sqlite()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        string Scalar(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return Convert.ToString(command.ExecuteScalar()) ?? "";
        }
        var version = Scalar("SELECT sqlite_version()");
        var window = Scalar("SELECT ROW_NUMBER() OVER (ORDER BY x) FROM (SELECT 7 AS x UNION SELECT 9) ORDER BY 1 DESC LIMIT 1");
        Scalar("CREATE TABLE t(a, b)");
        Scalar("ALTER TABLE t DROP COLUMN b");
        var target = Path.Combine(_outDir, "vacuum-into.sqlite");
        if (File.Exists(target)) File.Delete(target);
        Scalar($"VACUUM INTO '{target.Replace("'", "''")}'");
        return $"version={version} rowNumber={window} vacuumInto={File.Exists(target)}";
    }

    private static string Ocr()
    {
        var visual = new Border
        {
            Background = Brushes.White, Padding = new Thickness(20),
            Child = new TextBlock { Text = "Hello OCR 12345", FontSize = 48, Foreground = Brushes.Black, FontFamily = new FontFamily("Segoe UI") },
        };
        visual.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        visual.Arrange(new Rect(visual.DesiredSize));
        visual.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)visual.ActualWidth, (int)visual.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var memory = new MemoryStream();
        encoder.Save(memory);
        var png = memory.ToArray();

        return Task.Run(async () =>
        {
            var languages = string.Join(",", WinOcrEngine.AvailableRecognizerLanguages.Select(language => language.LanguageTag));
            var engine = WinOcrEngine.TryCreateFromUserProfileLanguages();
            if (engine is null) return $"languages=[{languages}] engine=null";
            using var stream = new WinStream();
            await stream.WriteAsync(png.AsBuffer()).AsTask();
            stream.Seek(0);
            var decoder = await WinBitmapDecoder.CreateAsync(stream);
            using var software = await decoder.GetSoftwareBitmapAsync();
            var result = await engine.RecognizeAsync(software);
            return $"languages=[{languages}] text='{result.Text}'";
        }).GetAwaiter().GetResult();
    }

    // ---- 消息泵 ----

    private static void Pump(TimeSpan duration) => PumpUntil(() => false, duration);

    private static bool PumpUntil(Func<bool> done, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!done() && DateTime.UtcNow < deadline)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(10);
        }
        return done();
    }
}
