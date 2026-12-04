using System.Diagnostics;
using System.Runtime.InteropServices;
using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace LyleClip.Platform.Input;

/// <summary>
/// 记住用户在唤出面板之前正在使用的应用窗口,粘贴时把键盘焦点交还给它。
/// 点击托盘图标时前台会先变成任务栏,所以不能只在唤出的那一刻取前台窗口:
/// 持续跟踪前台变化,忽略任务栏、开始菜单这类外壳窗口。只在界面线程使用。
/// </summary>
public sealed class ForegroundTracker : IDisposable
{
    /// <summary>交还焦点的等待上限:系统切换前台是异步的。</summary>
    private static readonly TimeSpan RestoreTimeout = TimeSpan.FromMilliseconds(400);

    private const int RestorePollMs = 5;

    /// <summary>目标窗口拿到前台后,里面的控件还要一点时间恢复焦点,按键才不会落空。</summary>
    private const int SettleMs = 30;

    private static readonly HashSet<string> ShellWindowClasses = new(StringComparer.Ordinal)
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
        "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow", "Progman", "WorkerW", "MultitaskingViewFrame", "ForegroundStaging",
    };

    // 回调委托必须由字段持有:系统保存的是它的函数指针,被回收后下一次前台变化就会崩溃
    private readonly WINEVENTPROC _callback;
    private readonly UnhookWinEventSafeHandle _hook;
    private HWND _lastApplicationWindow;

    public ForegroundTracker()
    {
        _callback = OnForegroundChanged;
        _hook = PInvoke.SetWinEventHook(
            PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_SYSTEM_FOREGROUND, null, _callback, 0, 0,
            PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);
        Remember(PInvoke.GetForegroundWindow());
    }

    /// <summary>粘贴的目标:最近一次处于前台的应用窗口;没有或已经关闭时为 0。</summary>
    public nint Target => PInvoke.IsWindow(_lastApplicationWindow) ? _lastApplicationWindow : 0;

    /// <summary>唤出面板之前调用:前台事件可能还在排队,直接读一次最准确。</summary>
    public void Capture() => Remember(PInvoke.GetForegroundWindow());

    /// <summary>
    /// 目标窗口是更高权限的进程时,系统会丢弃本程序合成的按键(界面特权隔离),模拟粘贴没有意义。
    /// </summary>
    public bool IsTargetIsolatedFromInput => Target != 0 && WindowOwner.IsIsolatedFromInput(_lastApplicationWindow);

    /// <summary>
    /// 把前台交还给目标窗口,并等到键盘焦点确实落在别的应用里:按键只会送给有键盘焦点的窗口,
    /// 焦点还在本程序(面板、消息窗口)时发出去,粘贴会落进自己的窗口。目标不存在或系统没有切换时为 false。
    /// </summary>
    public async Task<bool> RestoreAsync()
    {
        var target = _lastApplicationWindow;
        if (!PInvoke.IsWindow(target)) return false;
        // 调用时本程序应当还持有前台(面板尚未收起):系统只允许前台窗口把前台交给别的窗口
        var accepted = PInvoke.SetForegroundWindow(target);
        var deadline = Stopwatch.StartNew();
        while (!HasKeyboardFocusElsewhere(target))
        {
            if (deadline.Elapsed > RestoreTimeout)
            {
                // 个别窗口没有焦点控件却在前台,按键照样送得到
                var isForeground = PInvoke.GetForegroundWindow() == target;
                if (!isForeground)
                {
                    Log.Error($"The system did not bring {Describe(target)} to the front (request accepted: {(bool)accepted}); the foreground is {Describe(PInvoke.GetForegroundWindow())}");
                }
                return isForeground;
            }
            await Task.Delay(RestorePollMs);
        }
        await Task.Delay(SettleMs);
        return true;
    }

    public void Dispose() => _hook.Dispose();

    private void OnForegroundChanged(HWINEVENTHOOK hook, uint eventType, HWND window, int objectId, int childId, uint threadId, uint timestamp) =>
        Remember(window);

    private void Remember(HWND window)
    {
        if (IsApplicationWindow(window)) _lastApplicationWindow = window;
    }

    /// <summary>目标在前台,且它的线程已经有了键盘焦点窗口,焦点窗口不属于本程序。</summary>
    private static bool HasKeyboardFocusElsewhere(HWND target)
    {
        if (PInvoke.GetForegroundWindow() != target) return false;
        var info = new GUITHREADINFO { cbSize = (uint)Marshal.SizeOf<GUITHREADINFO>() };
        var thread = PInvoke.GetWindowThreadProcessId(target, out _);
        return PInvoke.GetGUIThreadInfo(thread, ref info) && !info.hwndFocus.IsNull && WindowOwner.ProcessId(info.hwndFocus) != PInvoke.GetCurrentProcessId();
    }

    /// <summary>窗口类名与所属程序:足以在日志里看出是哪一类窗口,又不记下可能含隐私的标题。</summary>
    private static string Describe(HWND window)
    {
        Span<char> name = stackalloc char[64];
        var className = new string(name[..PInvoke.GetClassName(window, name)]);
        return $"{className} of {WindowOwner.Identity(window)?.Id ?? "an unknown program"}";
    }

    private static bool IsApplicationWindow(HWND window)
    {
        if (window.IsNull || !PInvoke.IsWindowVisible(window) || WindowOwner.ProcessId(window) == PInvoke.GetCurrentProcessId()) return false;
        Span<char> name = stackalloc char[64];
        var length = PInvoke.GetClassName(window, name);
        return !ShellWindowClasses.Contains(new string(name[..length]));
    }
}
