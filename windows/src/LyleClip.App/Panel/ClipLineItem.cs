using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LyleClip.Core.Settings;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>
/// 列表的一行:卡片与紧凑样式里是一张卡片,网格样式里是并排的两张。
/// 它由 <see cref="ClipListBox"/> 在滚动时回收复用,同一行控件被绑定到不同的 <see cref="ClipLine"/>。
/// </summary>
internal sealed class ClipLineItem : ListBoxItem
{
    /// <summary>网格里两列之间的间距是 8,每张卡片各让出一半。</summary>
    private const double HalfGap = 4;

    private static readonly ControlTemplate BareTemplate = CreateBareTemplate();

    private readonly CardServices _services;
    private readonly Grid _cells = new();
    private readonly List<ClipCard> _cards = [];

    private ClipLine? _line;
    private ListStyle _style;

    public ClipLineItem(CardServices services)
    {
        _services = services;
        Template = BareTemplate;
        Focusable = false;
        Content = _cells;
        // 行与行之间留 8,四周留 12:上下各 4 加上左右各 12
        Margin = new Thickness(12, 4, 12, 4);
    }

    /// <summary>把这一行绑定到一条行数据;被回收时传 null。</summary>
    public void Bind(ClipLine? line, ListStyle style)
    {
        if (_line is not null) _line.PropertyChanged -= OnLineChanged;
        _line = line;
        _style = style;
        if (line is not null) line.PropertyChanged += OnLineChanged;
        Arrange();
    }

    /// <summary>这一行里显示指定剪贴的卡片;不在这一行时为 null。</summary>
    public ClipCard? CardFor(long id) => _cards.Find(card => card.Visibility == Visibility.Visible && card.ItemId == id);

    /// <summary>选中由模型管理,不用 ListBox 自带的选中机制:点击交给卡片处理。</summary>
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e) => Arrange();

    private void Arrange()
    {
        var cells = _line?.Cells ?? [];
        var columns = _style == ListStyle.Grid ? 2 : 1;
        while (_cells.ColumnDefinitions.Count < columns) _cells.ColumnDefinitions.Add(new ColumnDefinition());
        while (_cells.ColumnDefinitions.Count > columns) _cells.ColumnDefinitions.RemoveAt(_cells.ColumnDefinitions.Count - 1);

        for (var index = 0; index < Math.Max(cells.Count, _cards.Count); index++)
        {
            if (index >= cells.Count)
            {
                Hide(_cards[index]);
                continue;
            }
            var card = CardAt(index);
            Grid.SetColumn(card, index);
            card.Margin = columns == 1 ? default : new Thickness(index == 0 ? 0 : HalfGap, 0, index == 0 ? HalfGap : 0, 0);
            card.Visibility = Visibility.Visible;
            card.Bind(cells[index], _style);
        }
    }

    private ClipCard CardAt(int index)
    {
        while (_cards.Count <= index)
        {
            var card = new ClipCard(_services);
            _cards.Add(card);
            _cells.Children.Add(card);
        }
        return _cards[index];
    }

    private static void Hide(ClipCard card)
    {
        card.Unbind();
        card.Visibility = Visibility.Collapsed;
    }

    /// <summary>ListBoxItem 默认的外观带选中底色与焦点框,这里一概不要:行只是卡片的容器。</summary>
    private static ControlTemplate CreateBareTemplate() =>
        new ControlTemplate(typeof(ClipLineItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
}
