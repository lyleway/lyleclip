using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>选择、预览与 Esc 的逐层退出。</summary>
public sealed partial class PanelViewModel
{
    public ClipSelection Selection => _selection;

    /// <summary>光标项:预览、滚动定位与单条操作都以它为准。</summary>
    public long? SelectedId
    {
        get => _selection.Cursor;
        set => ChangeSelection(selection => selection.Select(value));
    }

    public ClipItem? SelectedItem => _selection.Cursor is { } id ? _projection.Find(id)?.Item : null;

    /// <summary>操作的目标:多选时是全部选中项(列表顺序),否则是光标所在的那一条。</summary>
    public IReadOnlyList<ClipItem> SelectedItems =>
        _selection.IsMultiple ? [.. _items.Where(item => _selection.Contains(item.Id))] : SelectedItem is { } one ? [one] : [];

    public void Select(ClipItem item) => ChangeSelection(selection => selection.Select(item.Id));

    public void ToggleSelection(ClipItem item) => ChangeSelection(selection => selection.Toggle(item.Id, _ids));

    public void ExtendSelection(ClipItem item) => ChangeSelection(selection => selection.Extend(item.Id, _ids));

    /// <summary>右键菜单的作用对象:在多选范围内右键作用于全部选中项,在范围外右键只作用于这一条。</summary>
    public IReadOnlyList<ClipItem> ContextTargets(ClipItem item) =>
        _selection.IsMultiple && _selection.Contains(item.Id) ? SelectedItems : [item];

    /// <summary>
    /// 点击一张卡片:Shift 扩选、Ctrl 增减;不带修饰键时单击只选中(预览与键盘操作都以选中项为准),双击才粘贴,与 Enter 相同。
    /// 双击只粘贴被点的这一条:第一下点击已经把多选收拢到它身上。
    /// </summary>
    public void Click(ClipItem item, int count, bool shift = false, bool control = false)
    {
        if (shift)
        {
            ExtendSelection(item);
        }
        else if (control)
        {
            ToggleSelection(item);
        }
        else
        {
            Select(item);
            if (count >= 2) Paste(item);
        }
    }

    /// <summary>Ctrl+A:选中当前查询下的全部条目,包括还没翻到的页。</summary>
    public void SelectAll()
    {
        if (_itemCount == 0) return;
        if (_items.Count < _itemCount)
        {
            _loadedLimit = _itemCount;
            Reload();
        }
        ChangeSelection(selection => selection.SelectAll(_ids));
    }

    public void MoveSelection(int offset, bool extending = false)
    {
        if (_items.Count == 0) return;
        var current = _selection.Cursor is { } cursor ? IndexOf(cursor) : -1;
        if (current < 0) current = offset > 0 ? -1 : _items.Count;
        var target = Math.Clamp(current + offset, 0, _items.Count - 1);
        ChangeSelection(selection =>
        {
            if (extending) selection.Extend(_ids[target], _ids);
            else selection.Select(_ids[target]);
        });
        // 键盘跳转时目标卡片可能没有经过预取触发点,这里补上
        LoadMoreIfNeeded(target);
    }

    public void TogglePreview() => IsPreviewing = SelectedItem is not null && !IsPreviewing;

    public PreviewPayload? CurrentPreview()
    {
        if (!IsPreviewing || SelectedItem is not { } item) return null;
        return new PreviewPayload(item, Store.FullContent(item.Id) ?? item.Preview, Store.ImagePath(item));
    }

    /// <summary>Esc 逐层退出:预览 → 多选 → 搜索 → 离开面板(固定的面板只交还键盘焦点,不收起)。</summary>
    public void HandleEscape()
    {
        if (IsPreviewing)
        {
            IsPreviewing = false;
        }
        else if (_selection.IsMultiple)
        {
            ChangeSelection(selection => selection.ClearMarks());
        }
        else if (_searchText.Length > 0)
        {
            SearchText = "";
        }
        else
        {
            Actions.Dismiss();
        }
    }

    private int IndexOf(long id)
    {
        for (var index = 0; index < _ids.Count; index++)
        {
            if (_ids[index] == id) return index;
        }
        return -1;
    }

    private void ChangeSelection(Action<ClipSelection> change)
    {
        change(_selection);
        _projection.RefreshSelection(_selection);
        NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        Raise(nameof(Selection));
        Raise(nameof(SelectedId));
        Raise(nameof(SelectedItem));
        NotifyStatusChanged();
    }
}
