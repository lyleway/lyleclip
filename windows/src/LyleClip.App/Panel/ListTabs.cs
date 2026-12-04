using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LyleClip.App.Controls;
using LyleClip.App.Theming;
using LyleClip.Core.Clips;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>「全部」加用户列表的胶囊标签栏,末尾的 + 用来新建列表。把卡片拖到标签上即加入该列表。</summary>
internal sealed class ListTabs : Grid, IDisposable
{
    private const double SelectedFillDark = 0.30;
    private const double SelectedFillLight = 0.20;
    private const double UnselectedTextOpacity = 0.78;

    private readonly PanelViewModel _model;
    private readonly ThemeManager _theme;
    private readonly ScrollViewer _scroller = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly StackPanel _chips = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };

    public ListTabs(PanelViewModel model, ThemeManager theme)
    {
        _model = model;
        _theme = theme;
        Height = 28;
        Margin = new Thickness(0, 0, 0, 6);
        Focusable = false;
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _scroller.Content = _chips;
        // 右缘渐隐,提示还有更多标签可以滚出来
        _scroller.OpacityMask = new LinearGradientBrush(
            [new GradientStop(Colors.Black, 0.92), new GradientStop(Colors.Transparent, 1)], new Point(0, 0), new Point(1, 0));
        _scroller.PreviewMouseWheel += OnWheel;
        Children.Add(_scroller);

        var add = AddButton();
        SetColumn(add, 1);
        Children.Add(add);

        model.PropertyChanged += OnModelChanged;
        theme.Changed += Rebuild;
        Rebuild();
    }

    public void Dispose()
    {
        _model.PropertyChanged -= OnModelChanged;
        _theme.Changed -= Rebuild;
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        // 每次重新加载都会通知列表与范围;列表标签只关心列表,通知两遍也只重建一次
        if (e.PropertyName == nameof(PanelViewModel.Lists)) Rebuild();
    }

    private void Rebuild()
    {
        _chips.Children.Clear();
        Button? selected = null;
        var all = Chip(Strings.TabAll, ListColor.Blue, _model.Scope == ListScope.All, null);
        if (_model.Scope == ListScope.All) selected = all;
        _chips.Children.Add(all);
        foreach (var list in _model.Lists)
        {
            var isSelected = _model.Scope is ListScope.ListOnly current && current.List.Id == list.Id;
            var chip = Chip(list.Name, list.Color, isSelected, list);
            if (isSelected) selected = chip;
            _chips.Children.Add(chip);
        }
        // 用键盘切换列表时,选中的标签可能在视野之外;等排版完成后把它带回来
        if (selected is not null) Dispatcher.InvokeAsync(selected.BringIntoView, DispatcherPriority.Loaded);
    }

    private Button Chip(string title, ListColor color, bool isSelected, ClipList? list)
    {
        var text = new TextBlock { Text = title, FontSize = 12, FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 160 };
        var chip = new Button { Style = (Style)FindResource("ChipButton"), Content = text, Margin = new Thickness(0, 0, 2, 0) };
        if (isSelected)
        {
            chip.Background = ListColors.Brush(color, _theme.IsDark ? SelectedFillDark : SelectedFillLight);
            text.Foreground = ListColors.Brush(color);
        }
        else
        {
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            text.Opacity = UnselectedTextOpacity;
        }
        AutomationProperties.SetName(chip, title);
        chip.Click += (_, _) => _model.ShowScope(list is null ? ListScope.All : ListScope.Of(list));
        if (list is not null) ConfigureListChip(chip, list);
        return chip;
    }

    private void ConfigureListChip(Button chip, ClipList list)
    {
        chip.ContextMenu = ListMenu(list);
        if (list.IsSmart) return;
        chip.AllowDrop = true;
        chip.DragOver += (_, e) =>
        {
            var accepts = ClipDrag.IdFrom(e.Data) is not null;
            e.Effects = accepts ? ClipDrag.Effects : DragDropEffects.None;
            e.Handled = true;
        };
        chip.Drop += (_, e) =>
        {
            if (ClipDrag.IdFrom(e.Data) is { } id) _model.AddToList(id, list);
            e.Handled = true;
        };
    }

    private ContextMenu ListMenu(ClipList list)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MenuItems.Create(Strings.ListEdit, () => _model.Actions.EditList(list)));
        menu.Items.Add(MenuItems.Create(Strings.ListMoveLeft, () => _model.MoveList(list, -1), _model.CanMoveList(list, -1)));
        menu.Items.Add(MenuItems.Create(Strings.ListMoveRight, () => _model.MoveList(list, 1), _model.CanMoveList(list, 1)));
        if (!list.IsSmart) menu.Items.Add(MenuItems.Create(Strings.ListSortByTime, () => _model.SortListByDate(list)));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.ListDelete, () => _model.DeleteList(list)));
        return menu;
    }

    private Button AddButton()
    {
        var glyph = new TextBlock { Text = IconGlyphs.Add, FontSize = 12 };
        glyph.SetResourceReference(StyleProperty, "IconGlyph");
        var button = new Button
        {
            Style = (Style)FindResource("FlatButton"),
            Content = glyph,
            Width = 24,
            Height = 24,
            Margin = new Thickness(0, 0, 12, 0),
            ToolTip = Strings.PanelNewList,
        };
        AutomationProperties.SetName(button, Strings.PanelNewList);
        button.Click += (_, _) => OpenMenu(button);
        return button;
    }

    private void OpenMenu(Button anchor)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
        menu.Items.Add(MenuItems.Create(Strings.ListNew, _model.Actions.NewList));
        menu.Items.Add(MenuItems.Create(Strings.ListNewSmart, _model.Actions.NewSmartList));
        menu.IsOpen = true;
    }

    /// <summary>滚轮是纵向的,而标签栏只能横向滚动:把滚轮转成横向滚动。</summary>
    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        _scroller.ScrollToHorizontalOffset(_scroller.HorizontalOffset - e.Delta);
        e.Handled = true;
    }
}
