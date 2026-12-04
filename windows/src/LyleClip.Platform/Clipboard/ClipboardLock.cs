using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Clipboard;

/// <summary>持有系统剪贴板的一段时间,释放时关闭。剪贴板同一时刻只能被一个程序打开,持有要尽量短。</summary>
internal sealed class ClipboardLock : IDisposable
{
    private ClipboardLock()
    {
    }

    /// <summary>
    /// 别的程序(包括同时在读取剪贴板的其他管理器)可能正占着它;短暂重试,而不是一次失败就放弃。
    /// 返回 null 表示重试之后仍然打不开。
    /// </summary>
    public static ClipboardLock? Open(HWND owner, int attempts = 10, int retryDelayMs = 25)
    {
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            if (PInvoke.OpenClipboard(owner)) return new ClipboardLock();
            if (attempt < attempts - 1) Thread.Sleep(retryDelayMs);
        }
        return null;
    }

    public void Dispose() => PInvoke.CloseClipboard();
}
