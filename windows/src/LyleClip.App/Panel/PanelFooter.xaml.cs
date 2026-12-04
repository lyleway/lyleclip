using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using LyleClip.App.Controls;
using LyleClip.App.Theming;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

internal sealed partial class PanelFooter : UserControl
{
    private PanelViewModel? _model;

    public PanelFooter()
    {
        InitializeComponent();
        MenuGlyph.Text = IconGlyphs.More;
    }

    public void Bind(PanelViewModel model)
    {
        _model = model;
        // 状态依赖删除计数、选中数量与条目总数,模型在三者任一变化时都会通知 StatusText
        model.PropertyChanged += OnModelChanged;
        Show();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PanelViewModel.StatusText)) Show();
    }

    /// <summary>刚删除过条目时给出"撤销";多选时显示选中数量(强调色);其余时候显示条目总数。</summary>
    private void Show()
    {
        var footer = _model!.Footer;
        Status.Text = _model.StatusText;
        Status.FontWeight = footer == FooterStatus.Selection ? FontWeights.Medium : FontWeights.Normal;
        Status.SetResourceReference(TextBlock.ForegroundProperty, footer == FooterStatus.Selection ? "AccentBrush" : "TextSecondary");
        UndoLink.Visibility = footer == FooterStatus.Deleted ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnUndoClick(object sender, RoutedEventArgs e) => _model!.UndoDelete();

    private void OnMenuClick(object sender, RoutedEventArgs e)
    {
        var model = _model!;
        var menu = new ContextMenu { PlacementTarget = MenuButton, Placement = PlacementMode.Top };
        menu.Items.Add(MenuItems.Create(Strings.MenuNewTextClip, model.Actions.NewTextClip));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(model.IsRecordingPaused ? Strings.MenuResumeRecording : Strings.MenuPauseRecording, model.Actions.TogglePause));
        menu.Items.Add(MenuItems.Create(Strings.MenuClipboardViewer, model.Actions.OpenClipboardViewer));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.MenuClearHistory, model.RequestClearHistory));
        menu.Items.Add(MenuItems.Create(Strings.MenuQuit, model.Actions.Quit));
        menu.IsOpen = true;
    }
}
