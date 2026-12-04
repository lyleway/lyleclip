using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using LyleClip.App.Theming;
using LyleClip.Core.Settings;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

internal sealed partial class PanelHeader : UserControl
{
    private static readonly Size StyleSegment = new(22, 20);

    private readonly Dictionary<ListStyle, (Button Button, TextBlock Glyph)> _segments = [];
    private PanelViewModel? _model;
    private bool _isSyncingSearch;

    public PanelHeader()
    {
        InitializeComponent();
        SearchGlyph.Text = IconGlyphs.Search;
        SettingsGlyph.Text = IconGlyphs.Settings;
        SearchBox.TextChanged += OnSearchTextChanged;
        foreach (var style in Enum.GetValues<ListStyle>()) StyleButtons.Children.Add(CreateSegment(style));
    }

    public TextBox Search => SearchBox;

    public void Bind(PanelViewModel model)
    {
        _model = model;
        model.PropertyChanged += OnModelChanged;
        model.SearchFocusRequested += FocusSearch;
        ShowStyle();
        ShowPin();
    }

    public void FocusSearch()
    {
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
    }

    private Button CreateSegment(ListStyle style)
    {
        var glyph = new TextBlock { Text = StyleGlyph(style), FontSize = 11 };
        glyph.SetResourceReference(StyleProperty, "IconGlyph");
        var button = new Button
        {
            Style = (Style)FindResource("FlatButton"),
            Width = StyleSegment.Width,
            Height = StyleSegment.Height,
            Margin = new Thickness(style == ListStyle.Cards ? 0 : 2, 0, 0, 0),
            Content = glyph,
            ToolTip = UiText.ListStyleName(style),
        };
        AutomationProperties.SetName(button, UiText.ListStyleName(style));
        button.Click += (_, _) => _model?.Settings.Update(settings => settings with { ListStyle = style });
        _segments[style] = (button, glyph);
        return button;
    }

    private static string StyleGlyph(ListStyle style) => style switch
    {
        ListStyle.Cards => IconGlyphs.Cards,
        ListStyle.Compact => IconGlyphs.Compact,
        ListStyle.Grid => IconGlyphs.Grid,
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PanelViewModel.ListStyle):
                ShowStyle();
                break;
            case nameof(PanelViewModel.IsPinned):
                ShowPin();
                break;
            case nameof(PanelViewModel.SearchText):
                ShowSearchText();
                break;
        }
    }

    /// <summary>当前样式的按钮用强调色和淡淡的底色标出。</summary>
    private void ShowStyle()
    {
        foreach (var (style, (button, glyph)) in _segments)
        {
            var isSelected = style == _model!.ListStyle;
            if (isSelected) button.SetResourceReference(BackgroundProperty, "ControlFillStrong");
            else button.ClearValue(BackgroundProperty);
            glyph.SetResourceReference(TextBlock.ForegroundProperty, isSelected ? "AccentBrush" : "TextSecondary");
        }
    }

    /// <summary>固定中的图钉填满并用强调色:这是个开关,一眼要看得出开着还是关着。</summary>
    private void ShowPin()
    {
        var pinned = _model!.IsPinned;
        PinGlyph.Text = pinned ? IconGlyphs.PinFilled : IconGlyphs.Pin;
        PinGlyph.SetResourceReference(TextBlock.ForegroundProperty, pinned ? "AccentBrush" : "TextSecondary");
    }

    /// <summary>面板重新唤出时模型会清空搜索:把它反映到输入框里。</summary>
    private void ShowSearchText()
    {
        if (SearchBox.Text == _model!.SearchText) return;
        _isSyncingSearch = true;
        SearchBox.Text = _model.SearchText;
        SearchBox.CaretIndex = SearchBox.Text.Length;
        _isSyncingSearch = false;
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        Placeholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_isSyncingSearch && _model is not null) _model.SearchText = SearchBox.Text;
    }

    private void OnPinClick(object sender, RoutedEventArgs e) => _model?.TogglePin();

    private void OnSettingsClick(object sender, RoutedEventArgs e) => _model?.Actions.OpenSettings();
}
