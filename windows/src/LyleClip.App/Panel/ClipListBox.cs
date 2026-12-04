using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>
/// 剪贴板列表:按行虚拟化的列表控件,只为看得见的行生成卡片,滚动时复用。
/// 选中与预览由 <see cref="PanelViewModel"/> 管理,这里只负责把光标项滚动到可见位置、在接近底部时请求下一页。
/// </summary>
internal sealed class ClipListBox : ListBox
{
    private readonly CardServices _services;
    private readonly PanelViewModel _model;

    public ClipListBox(CardServices services)
    {
        _services = services;
        _model = services.Model;
        ItemsSource = _model.Lines;
        Focusable = false;
        Background = null;
        BorderThickness = default;
        Padding = new Thickness(0, 4, 0, 8);
        ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Disabled);
        // 回收复用容器、按像素滚动:卡片高低不一,按行滚动会一跳一跳
        VirtualizingPanel.SetIsVirtualizing(this, true);
        VirtualizingPanel.SetVirtualizationMode(this, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(this, ScrollUnit.Pixel);
        AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => ViewportChanged?.Invoke()));
        _model.PropertyChanged += OnModelChanged;
        Unloaded += (_, _) => _model.PropertyChanged -= OnModelChanged;
    }

    /// <summary>可见范围变了(滚动或尺寸变化)。预览气泡的箭头要跟着光标卡片走。</summary>
    public event Action? ViewportChanged;

    /// <summary>光标卡片中线的屏幕纵坐标(物理像素)。卡片没有生成(滚出了视野)时为 null。</summary>
    public int? CursorCenterY()
    {
        if (_model.SelectedId is not { } id) return null;
        var index = LineIndexOf(id);
        if (index < 0 || ItemContainerGenerator.ContainerFromIndex(index) is not ClipLineItem row || row.CardFor(id) is not { } card) return null;
        return (int)Math.Round(card.PointToScreen(new Point(0, card.ActualHeight / 2)).Y);
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is ClipLineItem;

    protected override DependencyObject GetContainerForItemOverride() => new ClipLineItem(_services);

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        var line = (ClipLine)item;
        ((ClipLineItem)element).Bind(line, _model.ListStyle);
        RequestMoreNear(line);
    }

    protected override void ClearContainerForItemOverride(DependencyObject element, object item)
    {
        ((ClipLineItem)element).Bind(null, _model.ListStyle);
        base.ClearContainerForItemOverride(element, item);
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PanelViewModel.ListStyle):
                RebindRealizedRows();
                break;
            case nameof(PanelViewModel.SelectedId):
                ScrollCursorIntoView();
                break;
        }
    }

    /// <summary>样式改变时行数据不变,但每张卡片的排布与尺寸都要换。</summary>
    private void RebindRealizedRows()
    {
        for (var index = 0; index < Items.Count; index++)
        {
            if (ItemContainerGenerator.ContainerFromIndex(index) is ClipLineItem row) row.Bind((ClipLine)Items[index], _model.ListStyle);
        }
    }

    private void ScrollCursorIntoView()
    {
        if (_model.SelectedId is not { } id) return;
        var index = LineIndexOf(id);
        if (index >= 0) ScrollIntoView(_model.Lines[index]);
    }

    private int LineIndexOf(long id)
    {
        for (var index = 0; index < _model.Lines.Count; index++)
        {
            foreach (var cell in _model.Lines[index].Cells)
            {
                if (cell.Id == id) return index;
            }
        }
        return -1;
    }

    /// <summary>
    /// 生成接近末尾的那一行时预取下一页。放到布局之后再改列表:布局过程中不能改动数据源。
    /// 模型保证重复请求是安全的。
    /// </summary>
    private void RequestMoreNear(ClipLine line)
    {
        var index = _model.Lines.IndexOf(line);
        Dispatcher.InvokeAsync(() => _model.LoadMoreIfNeeded(index * _model.Columns), DispatcherPriority.Background);
    }
}
