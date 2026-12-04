using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace LyleClip.Platform.Shell;

/// <summary>
/// 通知区域里的图标。点击与右键事件由系统经 <see cref="MessageWindow"/> 送达;
/// 资源管理器重启后任务栏会重建、图标随之消失,收到 TaskbarCreated 广播时重新添加,
/// 所以窗口必须是能收到广播的顶层窗口。
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const uint CallbackMessage = 0x8001; // WM_APP + 1
    private const uint IconId = 1;

    /// <summary>NOTIFYICON_VERSION_4 下鼠标点击或空格键选中图标。</summary>
    private const uint SelectEvent = 0x400;

    /// <summary>NOTIFYICON_VERSION_4 下回车键选中图标。</summary>
    private const uint KeySelectEvent = 0x401;

    private const int MaxTooltipLength = 127;

    private readonly MessageWindow _window;
    private nint _icon;
    private string _tooltip = "";
    private bool _isWanted;
    private bool _isAdded;

    public TrayIcon(MessageWindow window)
    {
        _window = window;
        window.Subscribe(CallbackMessage, OnCallback);
        window.Subscribe(PInvoke.RegisterWindowMessage("TaskbarCreated"), OnTaskbarCreated);
    }

    /// <summary>左键点击,或用键盘选中图标。</summary>
    public event Action? Selected;

    /// <summary>右键(或菜单键)请求菜单,参数是屏幕坐标。</summary>
    public event Action<int, int>? ContextRequested;

    /// <summary>
    /// 显示图标;已显示时更新图标与提示文字。登录时任务栏可能还没有创建,此时添加会失败,
    /// 任务栏就绪后的 TaskbarCreated 广播会补上,所以失败不是错误。
    /// </summary>
    public void Show(nint icon, string tooltip)
    {
        _icon = icon;
        _tooltip = tooltip.Length > MaxTooltipLength ? tooltip[..MaxTooltipLength] : tooltip;
        _isWanted = true;
        _isAdded = _isAdded ? Notify(NOTIFY_ICON_MESSAGE.NIM_MODIFY) : Add();
    }

    public void Hide()
    {
        _isWanted = false;
        if (_isAdded) Notify(NOTIFY_ICON_MESSAGE.NIM_DELETE);
        _isAdded = false;
    }

    /// <summary>图标在屏幕上的位置;图标未显示或被收进溢出区时由系统决定,取不到为 null。</summary>
    public unsafe PixelRect? Bounds()
    {
        var identifier = new NOTIFYICONIDENTIFIER
        {
            cbSize = (uint)sizeof(NOTIFYICONIDENTIFIER),
            hWnd = _window.Window,
            uID = IconId,
        };
        return PInvoke.Shell_NotifyIconGetRect(identifier, out var rect).Succeeded
            ? new PixelRect(rect.left, rect.top, rect.right, rect.bottom)
            : null;
    }

    public void Dispose() => Hide();

    /// <summary>图标已经存在(收到的广播并非来自真正的任务栏重建)时添加会失败,此时改为更新它。</summary>
    private bool Add()
    {
        if (!Notify(NOTIFY_ICON_MESSAGE.NIM_ADD) && !Notify(NOTIFY_ICON_MESSAGE.NIM_MODIFY)) return false;
        // 版本 4 才会为鼠标点击发出 NIN_SELECT、为右键发出带坐标的 WM_CONTEXTMENU
        return Notify(NOTIFY_ICON_MESSAGE.NIM_SETVERSION);
    }

    private unsafe bool Notify(NOTIFY_ICON_MESSAGE message)
    {
        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _window.Window,
            uID = IconId,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP,
            uCallbackMessage = CallbackMessage,
            hIcon = new(_icon),
        };
        data.Anonymous.uVersion = 4;
        _tooltip.AsSpan().CopyTo(data.szTip.AsSpan());
        return PInvoke.Shell_NotifyIcon(message, data);
    }

    private bool OnCallback(nuint wParam, nint lParam)
    {
        switch ((uint)(lParam & 0xFFFF))
        {
            case SelectEvent or KeySelectEvent:
                Selected?.Invoke();
                return true;
            case PInvoke.WM_CONTEXTMENU:
                // 坐标在 wParam 里,各占 16 位有符号数:副显示器在主显示器左侧或上方时为负
                ContextRequested?.Invoke((short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF));
                return true;
            default:
                return false;
        }
    }

    private bool OnTaskbarCreated(nuint wParam, nint lParam)
    {
        if (_isWanted) _isAdded = Add();
        return false;
    }
}
