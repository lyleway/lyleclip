using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using LyleClip.App.Theming;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>
/// 面板窗口:顶栏、列表标签、卡片列表与页脚的容器。窗口只负责外观与键盘路由;
/// 何时显示、放在哪里、何时收起由 <see cref="PanelController"/> 决定。
/// </summary>
internal sealed partial class PanelWindow : Window
{
    private const int MouseActivateMessage = 0x0021;
    private const nint DoNotActivate = 3;

    private readonly PanelViewModel _model;
    private readonly ThemeManager _theme;
    private readonly EmptyListView _empty = new();

    public PanelWindow(CardServices services, ThemeManager theme)
    {
        _model = services.Model;
        _theme = theme;
        InitializeComponent();
        Header.Bind(_model);
        Footer.Bind(_model);

        var tabs = new ListTabs(_model, theme);
        DockPanel.SetDock(tabs, Dock.Top);
        Root.Children.Insert(1, tabs);

        List = new ClipListBox(services);
        Body.Children.Add(List);
        Body.Children.Add(_empty);

        _model.PropertyChanged += OnModelChanged;
        theme.Changed += ApplyTheme;
        Closed += (_, _) =>
        {
            _model.PropertyChanged -= OnModelChanged;
            theme.Changed -= ApplyTheme;
            tabs.Dispose();
        };
        ShowEmptyState();
    }

    public ClipListBox List { get; }

    /// <summary>窗口句柄。第一次取用时就创建,窗口因此能在不显示的状态下先放到位。</summary>
    public nint Handle => new WindowInteropHelper(this).EnsureHandle();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(Handle)!.AddHook(OnWindowMessage);
        WindowStyles.HideFromSwitcher(Handle);
        ApplyEffects();
    }

    /// <summary>
    /// 圆角与背景材质交给系统绘制。材质要透过客户区显示,窗口自己的背景就必须是透明的;
    /// 系统不支持时保持实色背景,圆角的窗口系统会自己描边,方角的才需要我们画一圈。
    /// </summary>
    private void ApplyEffects()
    {
        var rounded = WindowEffects.TryRoundCorners(Handle);
        if (WindowEffects.TryApplyBackdrop(Handle))
        {
            Background = Brushes.Transparent;
            HwndSource.FromHwnd(Handle)!.CompositionTarget.BackgroundColor = Colors.Transparent;
        }
        Frame.BorderThickness = rounded ? default : new Thickness(1);
        ApplyTheme();
    }

    private void ApplyTheme() => WindowEffects.TrySetDark(Handle, _theme.IsDark);

    /// <summary>
    /// 固定的面板不抢走键盘焦点:点击卡片时原应用保持前台,粘贴才落在它的光标处。
    /// 点搜索框是要输入文字,这时才让面板成为前台。
    /// </summary>
    private nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != MouseActivateMessage || !_model.IsPinned || Header.Search.IsMouseOver) return 0;
        handled = true;
        return DoNotActivate;
    }

    /// <summary>
    /// 键盘命令在按键到达搜索框之前处理:方向键、回车等归列表,输入法正在组字时的按键一律不碰。
    /// 其余按键(文字、Backspace)留给搜索框。
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.ImeProcessed) return;
        var key = PanelKeyMap.From(e.Key == Key.System ? e.SystemKey : e.Key);
        var context = new PanelKeyContext(_model.Columns, Header.Search.Text.Length == 0);
        if (PanelKeyboard.Command(key, PanelKeyMap.From(Keyboard.Modifiers), context) is not { } command) return;
        _model.Perform(command);
        e.Handled = true;
    }

    public void FocusSearch() => Header.FocusSearch();

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PanelViewModel.Items) or nameof(PanelViewModel.EmptyState)) ShowEmptyState();
    }

    private void ShowEmptyState()
    {
        var isEmpty = _model.Items.Count == 0;
        List.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        _empty.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        if (isEmpty) _empty.Show(_model.EmptyState);
    }
}
