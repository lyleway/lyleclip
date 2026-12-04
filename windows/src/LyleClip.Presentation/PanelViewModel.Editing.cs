using LyleClip.Core.Clips;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

/// <summary>删除与撤销、手写文本、列表与列表内排序。</summary>
public sealed partial class PanelViewModel
{
    /// <summary>当前查看的是用户自己整理的列表(而不是"全部"或按规则自动生成的智能列表)。</summary>
    public bool IsManualListScope => _scope is ListScope.ListOnly { List.IsSmart: false };

    /// <summary>条目列表为空时该告诉用户什么:原因不同,下一步也不同。</summary>
    public EmptyListState EmptyState
    {
        get
        {
            if (_searchText.Length > 0) return EmptyListState.NoResults;
            return _scope is ListScope.ListOnly list
                ? (list.List.IsSmart ? EmptyListState.NoMatches : EmptyListState.EmptyList)
                : EmptyListState.NothingCopied;
        }
    }

    /// <summary>手动列表里条目可以拖动换位置。搜索结果只是列表的一部分,在其中换位没有明确含义,所以搜索时不开放。</summary>
    public bool CanReorderItems => IsManualListScope && _searchText.Length == 0;

    // MARK: - 删除与撤销

    public void Delete(ClipItem item) => Delete([item]);

    public void DeleteSelected() => Delete(SelectedItems);

    /// <summary>删除进入回收区,可用 <see cref="UndoDelete"/> 还原。删除后选中最靠前那条被删条目原来的位置。</summary>
    public void Delete(IReadOnlyList<ClipItem> targets)
    {
        if (targets.Count == 0) return;
        var removed = targets.Select(item => item.Id).ToHashSet();
        var position = _ids.Select((id, index) => (id, index)).FirstOrDefault(entry => removed.Contains(entry.id), (id: 0, index: -1)).index;
        if (!Run("Deleting items", () => Store.MoveToTrash([.. removed]))) return;
        LastDeletedCount = removed.Count;
        ChangeSelection(selection => selection.Select(null));
        Reload();
        if (position >= 0 && _items.Count > 0) SelectedId = _ids[Math.Min(position, _items.Count - 1)];
    }

    /// <summary>还原最近一次删除,并选中被还原的条目。</summary>
    public void UndoDelete()
    {
        if (!CanUndoDelete) return;
        IReadOnlyList<long> restored = [];
        if (!Run("Undoing the deletion", () => restored = Store.RestoreFromTrash())) return;
        LastDeletedCount = 0;
        Reload();
        ChangeSelection(selection => selection.SelectMany(restored, _ids));
    }

    /// <summary>页脚菜单的"清除历史记录…":先请宿主向用户确认,确认后才真正清空。</summary>
    public void RequestClearHistory() => Actions.ConfirmClearHistory(ClearHistory);

    public void ClearHistory()
    {
        Run("Clearing the history", Store.ClearHistory);
        LastDeletedCount = 0;
        Reload();
    }

    // MARK: - 手写文本

    /// <summary>把手写的文本存成一条剪贴。空白或超出大小限制的文本不会保存,返回 false。</summary>
    public bool AddTextClip(string text)
    {
        if (ClipBuilder.Draft(text) is not { } draft) return false;
        return Run("Adding the text clip", () =>
        {
            Store.Save(draft);
            Store.Trim(Settings.Current.MaxItems, Settings.Current.RetentionDays);
        });
    }

    // MARK: - 列表

    /// <summary>这些条目全都在其中的列表。菜单里勾选与否由它决定,点击会把整批加入或整批移出。</summary>
    public IReadOnlySet<long> CommonListIds(IReadOnlyList<ClipItem> targets)
    {
        if (targets.Count == 0) return new HashSet<long>();
        var memberships = Store.Memberships([.. targets.Select(item => item.Id)]);
        var common = _lists.Select(list => list.Id).ToHashSet();
        foreach (var item in targets) common.IntersectWith(memberships.GetValueOrDefault(item.Id) ?? new HashSet<long>());
        return common;
    }

    public bool IsMember(IReadOnlyList<ClipItem> targets, ClipList list) => CommonListIds(targets).Contains(list.Id);

    public void SetMembership(bool isMember, IReadOnlyList<ClipItem> targets, ClipList list) =>
        Run("Updating the list", () => Store.SetMembership([.. targets.Select(item => item.Id)], list.Id, isMember));

    public void AddToList(long clipId, ClipList list) =>
        Run("Adding to the list", () => Store.SetMembership(clipId, list.Id, isMember: true));

    public void DeleteList(ClipList list)
    {
        if (_scope is ListScope.ListOnly current && current.List.Id == list.Id) _scope = ListScope.All;
        Run("Deleting the list", () => Store.DeleteList(list.Id));
    }

    /// <summary>把条目移到 <paramref name="target"/> 所在的位置(拖拽放下时调用)。</summary>
    public void Reorder(long clipId, ClipItem target)
    {
        if (!CanReorderItems || _scope is not ListScope.ListOnly current) return;
        Run("Reordering items", () => Store.MoveListItem(clipId, target.Id, current.List.Id));
    }

    public void SortListByDate(ClipList list) => Run("Sorting the list", () => Store.SortListByDate(list.Id));

    public bool CanMoveList(ClipList list, int offset)
    {
        var index = _lists.ToList().FindIndex(candidate => candidate.Id == list.Id);
        return index >= 0 && index + offset >= 0 && index + offset < _lists.Count;
    }

    public void MoveList(ClipList list, int offset) => Run("Moving the list", () => Store.MoveList(list.Id, offset));

    /// <summary>Ctrl+L:按卡片 → 紧凑 → 网格的顺序切换,末尾回到卡片。顶栏切换器负责一步直达某个样式。</summary>
    public void CycleListStyle()
    {
        var styles = Enum.GetValues<ListStyle>();
        var next = styles[(Array.IndexOf(styles, ListStyle) + 1) % styles.Length];
        Settings.Update(settings => settings with { ListStyle = next });
    }
}
