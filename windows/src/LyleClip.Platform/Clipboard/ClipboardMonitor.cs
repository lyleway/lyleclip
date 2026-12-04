using LyleClip.Core.Clips;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Clipboard;

/// <summary>
/// 监听剪贴板变化并把新内容读成快照交给 <paramref name="onSnapshot"/>。
/// 系统在剪贴板变化时主动通知,不需要轮询。读取在后台线程进行(剪贴板可能被占用,
/// 延迟渲染的格式要等持有者生成数据),快照回到调用线程后才交出。只在界面线程使用。
/// </summary>
public sealed class ClipboardMonitor(MessageWindow window, Action<ClipboardSnapshot> onSnapshot) : IDisposable
{
    private uint _lastSequence = PInvoke.GetClipboardSequenceNumber();
    private bool _isReading;
    private bool _readAgain;
    private bool _isListening;

    /// <summary>暂停期间的变化被直接跳过,恢复后也不会补采。</summary>
    public bool IsPaused { get; set; }

    public void Start()
    {
        if (_isListening) return;
        window.Subscribe(PInvoke.WM_CLIPBOARDUPDATE, OnUpdate);
        _isListening = PInvoke.AddClipboardFormatListener(window.Window);
        if (!_isListening) Core.Log.Error("Listening for clipboard changes failed");
    }

    public void Dispose()
    {
        if (!_isListening) return;
        PInvoke.RemoveClipboardFormatListener(window.Window);
        _isListening = false;
    }

    /// <summary>
    /// 立即采集一次。唤出面板前调用:刚复制的内容不必等通知排到队里。
    /// 已经在读取时合并成读完后再读一遍。
    /// </summary>
    public Task CaptureNowAsync() => ProcessAsync();

    private bool OnUpdate(nuint wParam, nint lParam)
    {
        _ = ProcessAsync();
        return true;
    }

    private async Task ProcessAsync()
    {
        if (_isReading)
        {
            _readAgain = true;
            return;
        }
        _isReading = true;
        try
        {
            do
            {
                _readAgain = false;
                await CaptureCurrentAsync();
            }
            while (_readAgain);
        }
        finally
        {
            _isReading = false;
        }
    }

    private async Task CaptureCurrentAsync()
    {
        // 序号没变说明这次内容已经处理过(同一次复制可能连发两条通知)
        var sequence = PInvoke.GetClipboardSequenceNumber();
        if (sequence == _lastSequence) return;
        _lastSequence = sequence;
        if (IsPaused) return;

        // 持有人窗口要在读取之前确定:读取期间别的程序可能又改写了剪贴板
        var owner = PInvoke.GetClipboardOwner();
        if (!owner.IsNull && WindowOwner.ProcessId(owner) == PInvoke.GetCurrentProcessId()) return;
        // 命令行工具等写完就退出,持有人窗口已不存在:退而求其次,取当前前台的应用
        var source = WindowOwner.Identity(owner) ?? WindowOwner.Identity(PInvoke.GetForegroundWindow());

        var snapshot = await Task.Run(ClipboardReader.Read);
        if (snapshot is null) return;
        onSnapshot(snapshot with { SourceAppId = source?.Id, SourceName = source?.Name });
    }
}
