using System.Diagnostics;
using System.Runtime.InteropServices;
using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace LyleClip.Platform.Clipboard;

/// <summary>
/// 读剪贴板之前,确认刚写入它的应用此刻能回应消息。这类应用常在写入之后马上还要打开剪贴板做下一步
/// (.NET 的 <c>Clipboard.SetText</c> 先声明格式、再把数据整体刷新进去),这时它的线程不处理消息。
/// 我们若已打开剪贴板并等它生成数据,它就打不开剪贴板,双方互相等待,直到它重试一秒后放弃并抛出异常。
/// 先等它回到消息循环,再去打开,就不会挡住它。
/// </summary>
internal static class ClipboardOwnerProbe
{
    private const int ErrorTimeout = 1460;

    /// <summary>单次探测最多等多久;对方一直忙时每一轮都等满它,所以也是两次探测的间隔。</summary>
    private const uint ProbeTimeoutMs = 50;

    /// <summary>
    /// 一直没有回应就不再等:对方也许从不处理消息,而它放进剪贴板的数据未必要它来生成,不读就永远采集不到。
    /// </summary>
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(2);

    public static void WaitUntilResponsive(HWND owner)
    {
        if (owner.IsNull) return;
        var started = Stopwatch.GetTimestamp();
        while (IsBusy(owner))
        {
            if (Stopwatch.GetElapsedTime(started) <= Budget) continue;
            Log.Error("The program that copied stayed unresponsive; reading the clipboard anyway");
            return;
        }
    }

    /// <summary>
    /// 只有明确超时才算忙。窗口已经不在(写完就退出的命令行工具)或无权向它发消息(权限更高的应用),
    /// 都不说明对方在忙,照常读取。
    /// </summary>
    private static bool IsBusy(HWND owner) =>
        PInvoke.SendMessageTimeout(owner, PInvoke.WM_NULL, 0, 0, SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_NORMAL, ProbeTimeoutMs, out _).Value == 0
        && Marshal.GetLastPInvokeError() == ErrorTimeout;
}
