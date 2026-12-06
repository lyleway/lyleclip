using System.ComponentModel;
using System.Windows;
using LyleClip.App.Imaging;
using LyleClip.App.Overlay;
using LyleClip.App.Panel;
using LyleClip.App.Theming;
using LyleClip.App.Tray;
using LyleClip.Core;
using LyleClip.Core.Capture;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Core.Updates;
using LyleClip.Platform;
using LyleClip.Platform.Clipboard;
using LyleClip.Platform.Input;
using LyleClip.Platform.Ocr;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Hosting;

/// <summary>
/// 应用运行时的对象图与装配:数据库、剪贴板监听、面板、托盘与全局快捷键。
/// 数据库打开成功后才会创建,因此各成员都是非空的。所有对象只在界面线程使用。
/// </summary>
internal sealed partial class AppHost : IDisposable
{
    private readonly Application _application;
    private readonly Launch _launch;
    private readonly ClipStore _store;

    /// <summary>剪贴板通知、全局快捷键、托盘图标与系统主题广播都挂在这一个顶层窗口上。</summary>
    private readonly MessageWindow _window = new("LyleClip", receivesBroadcasts: true);

    private readonly ForegroundTracker _foreground = new();
    private readonly HotKeyCenter _hotKeys;
    private readonly AppIconStore _appIcons;
    private readonly PanelViewModel _model;
    private readonly PanelController _panel;
    private readonly PasteService _paste;
    private readonly ClipboardMonitor _monitor;
    private readonly ImageTextIndexer _indexer;
    private readonly UpdateChecker _updateChecker;
    private readonly UpdateViewModel _updates;
    private readonly TrayController _tray;
    private readonly ToastWindow _toast = new();

    private AppHost(Application application, Launch launch, ClipStore store)
    {
        _application = application;
        _launch = launch;
        _store = store;
        var settings = launch.Settings;
        var theme = new ThemeManager(new SystemTheme(_window), application.Resources);
        _hotKeys = new HotKeyCenter(_window);
        _appIcons = new AppIconStore(launch.Paths.AppIcons);
        // 存储在写操作内同步通知变化:界面刷新排到稍后,不在写入过程中重入
        _model = new PanelViewModel(store, settings, refresh => application.Dispatcher.InvokeAsync(refresh));
        _panel = new PanelController(new CardServices(_model, _appIcons, new FileIcons(), new ThumbnailCache()), theme, _foreground);

        _paste = new PasteService(store, settings, _window, _foreground, _panel.Dismiss);
        _paste.ManualPasteNeeded += () => _toast.Display(Strings.PanelManualPasteNeeded);
        _paste.PasteFailed += () => _toast.Display(Strings.PanelPasteFailed);

        var capture = new CaptureService(store, settings);
        capture.Captured += OnCaptured;
        _monitor = new ClipboardMonitor(_window, snapshot => capture.Capture(snapshot));
        _indexer = new ImageTextIndexer(store, new TextRecognizer().RecognizeAsync);

        _updateChecker = new UpdateChecker(AppVersion.Text);
        _updates = new UpdateViewModel(
            AppVersion.Release,
            settings,
            new LastCheckFile(launch.Paths.LastUpdateCheck),
            _updateChecker.LatestReleaseAsync,
            link => ShellActions.OpenLink(link.AbsoluteUri));

        _tray = new TrayController(
            _window,
            new TrayActions(
                () => _panel.ToggleFromTray(),
                () => _panel.Show(atCursor: false),
                TogglePause,
                ShowClipboardViewer,
                ShowSettings,
                _updates.OpenAvailableRelease,
                Quit),
            () => _monitor.IsPaused,
            () => settings.Current.IsTrayIconVisible(_monitor.IsPaused),
            () => _updates.Available?.Version.Text);
        _updates.PropertyChanged += OnUpdatesChanged;
    }

    /// <summary>打开数据库并让应用运转起来。数据库打不开时抛出,由调用方告知用户。</summary>
    public static AppHost Start(Application application, Launch launch)
    {
        var host = new AppHost(application, launch, ClipStore.Open(launch.Paths.Directory));
        host.Run(launch.Command);
        return host;
    }

    public void Dispose()
    {
        _launch.Settings.Changed -= OnSettingsChanged;
        _updates.PropertyChanged -= OnUpdatesChanged;
        _updates.Dispose();
        _updateChecker.Dispose();
        _tray.Dispose();
        _panel.Dispose();
        _toast.Close();
        _monitor.Dispose();
        _hotKeys.Dispose();
        _foreground.Dispose();
        _model.Dispose();
        _store.Dispose();
        _window.Dispose();
    }

    private void Run(AppCommand? startupCommand)
    {
        WirePanelActions();
        RegisterHotKeys();
        NotifyUnavailableHotKeys();
        _launch.Settings.Changed += OnSettingsChanged;
        ShowWelcomeIfNewInstall();
        _monitor.Start();
        _updates.StartAutomaticChecks();
        // 补齐升级前已经入库、还没有识别过文字的图片
        StartIndexing();
        _launch.Instance.Listen(command => _application.Dispatcher.InvokeAsync(() => Execute(command)));
        if (startupCommand is { } initial) Execute(initial);
    }

    /// <summary>一条新内容入库后的跟进:提示音、记住来源应用的图标、给图片补文字识别。</summary>
    private void OnCaptured(ClipDraft draft)
    {
        if (_launch.Settings.Current.PlaysSoundOnCopy) CaptureSound.Play();
        if (draft.SourceAppId is { } app) _appIcons.Remember(app);
        if (draft.Kind == ClipKind.Image) StartIndexing();
    }

    /// <summary>系统里没有可用的识别语言时跳过:识别必然失败,白白遍历所有图片。</summary>
    private void StartIndexing()
    {
        if (TextRecognizer.IsAvailable) _indexer.Start();
    }

    private void TogglePause() => SetPaused(!_monitor.IsPaused);

    private void SetPaused(bool paused)
    {
        _monitor.IsPaused = paused;
        _model.IsRecordingPaused = paused;
        _tray.Refresh();
    }

    private void Quit() => _application.Shutdown();

    /// <summary>发现或不再有新版本后,托盘图标的提示文字与菜单随之变化。</summary>
    private void OnUpdatesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UpdateViewModel.Available)) _tray.Refresh();
    }

    private void OnSettingsChanged(AppSettings previous)
    {
        var current = _launch.Settings.Current;
        foreach (var slot in HotKeySlots.All.Where(slot => current.Get(slot) != previous.Get(slot))) RegisterHotKey(slot);
        if (current.ShowsTrayIcon != previous.ShowsTrayIcon) _tray.Refresh();
    }
}
