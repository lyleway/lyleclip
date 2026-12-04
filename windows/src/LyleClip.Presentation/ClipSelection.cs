namespace LyleClip.Presentation;

/// <summary>
/// 面板列表的选择状态:光标(最后操作的那条)、锚点(Shift 扩选的起点)和多选集合。
/// 与界面无关的纯逻辑,所有变更都要给出当前列表顺序,因为"范围"与"最近的邻居"都取决于它。
/// 变更只由 <see cref="PanelViewModel"/> 发起,它负责随后通知界面。
/// </summary>
public sealed class ClipSelection
{
    /// <summary>多选集合,包含光标项;为空表示只选了光标这一条。</summary>
    private readonly HashSet<long> _marked = [];

    private long? _anchor;

    public long? Cursor { get; private set; }

    public bool IsMultiple => _marked.Count > 1;

    public int Count => _marked.Count == 0 ? (Cursor is null ? 0 : 1) : _marked.Count;

    public bool Contains(long id) => _marked.Count == 0 ? id == Cursor : _marked.Contains(id);

    /// <summary>选中项,按列表顺序排列。</summary>
    public IReadOnlyList<long> Ids(IReadOnlyList<long> order)
    {
        if (_marked.Count == 0) return Cursor is { } cursor ? [cursor] : [];
        return [.. order.Where(_marked.Contains)];
    }

    /// <summary>单选;传 null 清空一切选择。</summary>
    internal void Select(long? id)
    {
        Cursor = id;
        _anchor = id;
        _marked.Clear();
    }

    /// <summary>Ctrl 点击:把一条加入或移出多选。只剩一条时回到单选,唯一选中的那条不能被取消,否则光标会悬空。</summary>
    internal void Toggle(long id, IReadOnlyList<long> order)
    {
        HashSet<long> set = _marked.Count == 0 ? (Cursor is { } cursor ? [cursor] : []) : [.. _marked];
        if (!set.Remove(id)) set.Add(id);
        _anchor = id;
        var newCursor = set.Contains(id) ? id : order.FirstOrDefault(set.Contains, id);
        Collapse(set, newCursor);
    }

    /// <summary>Shift 点击 / Shift+↑↓:选中锚点到 <paramref name="id"/> 之间的全部条目;锚点保持不动,方向反过来选区随之收缩。</summary>
    internal void Extend(long id, IReadOnlyList<long> order)
    {
        var start = _anchor ?? Cursor ?? id;
        var from = IndexOf(order, start);
        var to = IndexOf(order, id);
        if (from < 0 || to < 0)
        {
            Select(id);
            return;
        }
        _anchor = start;
        Collapse([.. order.Skip(Math.Min(from, to)).Take(Math.Abs(to - from) + 1)], id);
    }

    internal void SelectAll(IReadOnlyList<long> order)
    {
        if (order.Count == 0) return;
        long? keepCursor = Cursor is { } cursor && IndexOf(order, cursor) >= 0 ? cursor : null;
        _anchor ??= keepCursor ?? order[0];
        Collapse([.. order], keepCursor ?? order[0]);
    }

    /// <summary>选中给定的这些条目(忽略不在列表里的),光标落在列表中最靠前的一条;一条都不在列表里时保持原选择。</summary>
    internal void SelectMany(IReadOnlyList<long> ids, IReadOnlyList<long> order)
    {
        var wanted = ids.ToHashSet();
        var present = order.Where(wanted.Contains).ToList();
        if (present.Count == 0) return;
        _anchor = present[0];
        Collapse([.. present], present[0]);
    }

    /// <summary>保留光标,放弃多选。</summary>
    internal void ClearMarks()
    {
        _marked.Clear();
        _anchor = Cursor;
    }

    /// <summary>列表刷新后丢弃已经不存在的条目;光标没了就落到最靠前的幸存者,都没了就落到列表第一条。</summary>
    internal void Prune(IReadOnlyList<long> order)
    {
        var present = order.ToHashSet();
        _marked.IntersectWith(present);
        if (Cursor is not { } cursor || !present.Contains(cursor))
        {
            Cursor = _marked.Count > 0 ? order.First(_marked.Contains) : order.Count > 0 ? order[0] : null;
        }
        if (_anchor is not { } anchor || !present.Contains(anchor)) _anchor = Cursor;
        if (_marked.Count < 2) _marked.Clear();
    }

    private static int IndexOf(IReadOnlyList<long> order, long id)
    {
        for (var index = 0; index < order.Count; index++)
        {
            if (order[index] == id) return index;
        }
        return -1;
    }

    private void Collapse(HashSet<long> set, long newCursor)
    {
        Cursor = newCursor;
        _marked.Clear();
        if (set.Count > 1) _marked.UnionWith(set);
    }
}
