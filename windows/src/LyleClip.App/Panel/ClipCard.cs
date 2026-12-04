using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>
/// 一张剪贴板卡片。列表按行虚拟化并复用卡片:滚动时同一个控件被绑定到另一条剪贴,而不是销毁重建。
/// 选中、快捷键提示这些会频繁变化的状态只更新对应的部分,内容变化时才整张重绘。
/// </summary>
internal sealed partial class ClipCard : Grid
{
    private const double Rounding = 12;
    private const double HoverOutlineOpacity = 0.35;
    private const double DropOutlineOpacity = 0.7;
    private static readonly Duration OutlineFade = new(TimeSpan.FromMilliseconds(150));

    private readonly CardServices _services;
    private readonly Border _surface;
    private readonly DockPanel _layout = new() { LastChildFill = true };
    private readonly Grid _iconHost = new();
    private readonly Image _icon = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _iconGlyph = new();
    private readonly StackPanel _column = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title = new() { TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _body = new() { TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _date = MetaLabel(VerticalAlignment.Top);
    private readonly TextBlock _shortcut = MetaLabel(VerticalAlignment.Bottom);
    private readonly Border _outline;

    private ClipRow? _row;
    private ListStyle _style;
    private bool _isHovering;
    private bool _isDropTarget;

    public ClipCard(CardServices services)
    {
        _services = services;
        // 透明底让整张卡片(包括圆角处和留白)都能接收鼠标
        Background = Brushes.Transparent;
        AllowDrop = true;
        Focusable = false;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;

        _surface = new Border { CornerRadius = new CornerRadius(Rounding), Child = _layout };
        _outline = new Border { CornerRadius = new CornerRadius(Rounding), BorderThickness = new Thickness(2), IsHitTestVisible = false, Opacity = 0 };
        _outline.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");

        _iconGlyph.SetResourceReference(StyleProperty, "IconGlyph");
        RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality);
        _iconHost.Children.Add(_icon);
        _iconHost.Children.Add(_iconGlyph);
        InitializeThumbnail();
        _column.Children.Add(_title);
        _column.Children.Add(_body);
        _column.Children.Add(_thumbnailHost);
        _layout.Children.Add(_iconHost);
        _layout.Children.Add(_column);

        Children.Add(_surface);
        Children.Add(_date);
        Children.Add(_shortcut);
        Children.Add(_outline);

        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    /// <summary>卡片当前显示的剪贴;被回收、没有绑定时为 null。</summary>
    public long? ItemId => _row?.Id;

    public void Bind(ClipRow row, ListStyle style)
    {
        Detach();
        _row = row;
        _style = style;
        Attach();
        Render();
    }

    /// <summary>卡片被回收时先断开对上一条剪贴的监听,免得它继续响应那条剪贴的变化。</summary>
    public void Unbind()
    {
        Detach();
        _row = null;
    }

    private void Attach()
    {
        if (_row is null) return;
        _row.PropertyChanged -= OnRowChanged;
        _row.PropertyChanged += OnRowChanged;
    }

    private void Detach()
    {
        if (_row is not null) _row.PropertyChanged -= OnRowChanged;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ClipRow.Item):
                Render();
                break;
            case nameof(ClipRow.IsSelected):
                UpdateOutline(animate: false);
                break;
            case nameof(ClipRow.Shortcut):
                ApplyShortcut();
                break;
        }
    }

    private void Render()
    {
        var item = _row!.Item;
        var metrics = CardMetrics.For(_style);
        var palette = CardPalette.For(item);
        var hasTitle = item.Title is { Length: > 0 };

        Height = metrics.FixedHeight ?? double.NaN;
        _surface.MinHeight = metrics.MinHeight;
        _surface.Padding = new Thickness(CardMetrics.HorizontalPadding, metrics.VerticalPadding, CardMetrics.HorizontalPadding, metrics.VerticalPadding);
        _layout.VerticalAlignment = metrics.IconDock == Dock.Top ? VerticalAlignment.Top : VerticalAlignment.Center;
        _column.Margin = metrics.ColumnMargin;
        palette.Background.Apply(_surface, Border.BackgroundProperty);

        ShowIcon(item, metrics, palette);
        ShowTitle(item, metrics, palette, hasTitle);
        ShowBody(item, metrics, palette, hasTitle);

        _date.Visibility = metrics.ShowsDate ? Visibility.Visible : Visibility.Collapsed;
        _date.Text = CardText.Date(item.Date, DateTimeOffset.Now);
        palette.Meta.Apply(_date, TextBlock.ForegroundProperty);
        palette.Meta.Apply(_shortcut, TextBlock.ForegroundProperty);
        _shortcut.VerticalAlignment = metrics.ShortcutAlignment;
        ApplyShortcut();
        UpdateOutline(animate: false);

        AutomationProperties.SetName(this, hasTitle ? item.Title : CardText.Excerpt(item.Preview, 80));
    }

    private void ApplyShortcut()
    {
        var shortcut = _row!.Shortcut;
        _shortcut.Text = shortcut is { } position ? $"Ctrl+{position}" : "";
        _shortcut.Visibility = shortcut is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowTitle(ClipItem item, CardMetrics metrics, CardPalette palette, bool hasTitle)
    {
        _title.Visibility = hasTitle ? Visibility.Visible : Visibility.Collapsed;
        if (!hasTitle) return;
        _title.Text = item.Title;
        _title.FontSize = metrics.FontSize + 0.5;
        palette.Primary.Apply(_title, TextBlock.ForegroundProperty);
    }

    // MARK: - 外框与悬停

    private static TextBlock MetaLabel(VerticalAlignment vertical) => new()
    {
        FontSize = 10,
        FontWeight = FontWeights.Medium,
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = vertical,
        Margin = new Thickness(12, 6, 12, 6),
        IsHitTestVisible = false,
    };

    /// <summary>选中是整圈强调色,悬停与拖放目标是半透明的同色圈。悬停结束时淡出,选中与拖放目标的变化是即时的。</summary>
    private void UpdateOutline(bool animate)
    {
        var selected = _row!.IsSelected;
        var target = selected ? 1 : _isDropTarget ? DropOutlineOpacity : _isHovering ? HoverOutlineOpacity : 0;
        if (animate && target == 0)
        {
            _outline.BeginAnimation(OpacityProperty, new DoubleAnimation(0, OutlineFade));
            return;
        }
        // 清掉动画才能直接赋值:动画一旦保持着终值,就会盖住本地值
        _outline.BeginAnimation(OpacityProperty, null);
        _outline.Opacity = target;
    }
}
