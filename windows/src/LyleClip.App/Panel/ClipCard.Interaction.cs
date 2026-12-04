using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>卡片上的鼠标交互:点击选中与双击粘贴、右键菜单、拖出与放下。</summary>
internal sealed partial class ClipCard
{
    /// <summary>
    /// 按下时的位置与连击次数;为 null 表示这次按下不是从这张卡片开始的(或已经转成了拖动)。
    /// WPF 只在按下事件上给出连击次数,松开事件的 ClickCount 恒为 1,所以要在按下时记下来。
    /// </summary>
    private (Point At, int ClickCount)? _press;

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _isHovering = true;
        if (_row is not null) UpdateOutline(animate: false);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _isHovering = false;
        if (_row is not null) UpdateOutline(animate: true);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _press = (e.GetPosition(this), e.ClickCount);
    }

    /// <summary>点击在松开时才生效:按下后拖走的是拖动,不该被当成选中或粘贴。</summary>
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_press is not { } press || _row is null) return;
        _press = null;
        var modifiers = Keyboard.Modifiers;
        _services.Model.Click(_row.Item, press.ClickCount, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Control));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_press is not { } press || _row is null || e.LeftButton != MouseButtonState.Pressed) return;
        var moved = e.GetPosition(this) - press.At;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _press = null;
        ClipDrag.Start(this, _services.Model, _row.Item);
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        base.OnContextMenuOpening(e);
        if (_row is null)
        {
            e.Handled = true;
            return;
        }
        // 菜单内容取决于当前选中了几条、它们在哪些列表里:每次打开时现建
        ContextMenu = ClipContextMenu.Build(_services.Model, _row.Item);
    }

    // MARK: - 放下

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        var accepts = AcceptsDrop(e);
        e.Effects = accepts ? ClipDrag.Effects : DragDropEffects.None;
        e.Handled = true;
        SetDropTarget(accepts);
    }

    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        SetDropTarget(false);
    }

    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        SetDropTarget(false);
        if (_row is not null && AcceptsDrop(e) && ClipDrag.IdFrom(e.Data) is { } id) _services.Model.Reorder(id, _row.Item);
        e.Handled = true;
    }

    /// <summary>只有手动列表里才能拖动换位置;拖到自己身上没有意义。</summary>
    private bool AcceptsDrop(DragEventArgs e) =>
        _row is not null && _services.Model.CanReorderItems && ClipDrag.IdFrom(e.Data) is { } id && id != _row.Id;

    private void SetDropTarget(bool isTarget)
    {
        if (_isDropTarget == isTarget) return;
        _isDropTarget = isTarget;
        UpdateOutline(animate: false);
    }
}
