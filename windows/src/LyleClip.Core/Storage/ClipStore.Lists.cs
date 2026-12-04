using LyleClip.Core.Clips;

namespace LyleClip.Core.Storage;

/// <summary>历史里出现过的来源应用,供智能列表的"来自应用"条件选择。</summary>
public sealed record KnownApp(string Id, string Name);

/// <summary>列表(手动列表 + 智能列表)与条目归属。</summary>
public sealed partial class ClipStore
{
    /// <summary>按最近使用时间排序。</summary>
    public IReadOnlyList<KnownApp> SourceApps() => Db.Query(
        """
        SELECT source_bundle_id, MAX(source_name) FROM clips
        WHERE source_bundle_id IS NOT NULL GROUP BY source_bundle_id ORDER BY MAX(date) DESC
        """,
        row =>
        {
            var id = row.Text(0) ?? "";
            return new KnownApp(id, row.Text(1) ?? id);
        });

    public IReadOnlyList<ClipList> Lists() => Db.Query(
        "SELECT id, name, color, rules FROM lists ORDER BY position, id",
        row => new ClipList(
            row.Integer(0),
            row.Text(1) ?? "",
            ListColorNames.Parse(row.Text(2)) ?? ListColor.Blue,
            // 规则 JSON 损坏时仍按智能列表处理(空规则),避免它悄悄变成手动列表
            row.Text(3) is { } json ? SmartListRulesJson.Decode(json) ?? new SmartListRules() : null));

    public ClipList CreateList(string name, ListColor color, SmartListRules? rules = null)
    {
        var position = Db.ScalarInt("SELECT COALESCE(MAX(position), 0) + 1 FROM lists");
        Db.Execute(
            "INSERT INTO lists(name, color, rules, position) VALUES (?, ?, ?, ?)",
            SqlValue.Text(name), SqlValue.Text(color.RawValue()), SqlValue.From(EncodeRules(rules)), SqlValue.Integer(position));
        var list = new ClipList(Db.LastInsertRowId, name, color, rules);
        NotifyChange();
        return list;
    }

    public void Update(ClipList list)
    {
        Db.Execute(
            "UPDATE lists SET name = ?, color = ?, rules = ? WHERE id = ?",
            SqlValue.Text(list.Name), SqlValue.Text(list.Color.RawValue()), SqlValue.From(EncodeRules(list.Rules)), SqlValue.Integer(list.Id));
        NotifyChange();
    }

    public void DeleteList(long id)
    {
        Db.Execute("DELETE FROM lists WHERE id = ?", SqlValue.Integer(id));
        NotifyChange();
    }

    /// <summary>
    /// 把列表在标签栏中向左(负数)或向右(正数)移动 <paramref name="offset"/> 格,到头就停在两端。
    /// 移动后位置重新编号为连续整数,新建列表(取最大位置加一)因此始终排在最后。
    /// </summary>
    public void MoveList(long id, int offset)
    {
        var order = Db.Query("SELECT id FROM lists ORDER BY position, id", row => row.Integer(0));
        var from = order.IndexOf(id);
        if (from < 0) return;
        var target = Math.Min(Math.Max(from + offset, 0), order.Count - 1);
        if (target == from) return;
        order.RemoveAt(from);
        order.Insert(target, id);
        Batch(() =>
        {
            for (var position = 0; position < order.Count; position++)
            {
                Db.Execute("UPDATE lists SET position = ? WHERE id = ?", SqlValue.Integer(position), SqlValue.Integer(order[position]));
            }
            NotifyChange();
        });
    }

    /// <summary>取回一批条目的列表归属,供界面渲染"加入列表"菜单的勾选状态。条目再多也按 <see cref="ChunkSize"/> 分批查询,不会超出 SQLite 的变量个数上限。</summary>
    public IReadOnlyDictionary<long, IReadOnlySet<long>> Memberships(IReadOnlyList<long> clipIds)
    {
        var result = new Dictionary<long, IReadOnlySet<long>>();
        foreach (var chunk in clipIds.Chunk(ChunkSize))
        {
            var marks = string.Join(",", chunk.Select(_ => "?"));
            var pairs = Db.Query(
                $"SELECT clip_id, list_id FROM list_items WHERE clip_id IN ({marks})",
                [.. chunk.Select(SqlValue.Integer)],
                row => (Clip: row.Integer(0), List: row.Integer(1)));
            foreach (var group in pairs.GroupBy(pair => pair.Clip)) result[group.Key] = group.Select(pair => pair.List).ToHashSet();
        }
        return result;
    }

    /// <summary>新加入的条目按它自己的时间排位(越新越靠前),与是谁、以什么顺序加入无关。</summary>
    public void SetMembership(long clipId, long listId, bool isMember)
    {
        if (isMember)
        {
            Db.Execute(
                $"INSERT OR IGNORE INTO list_items(list_id, clip_id, position) SELECT ?, id, {DateOrderedPosition} FROM clips WHERE id = ?",
                SqlValue.Integer(listId), SqlValue.Integer(clipId));
        }
        else
        {
            Db.Execute("DELETE FROM list_items WHERE list_id = ? AND clip_id = ?", SqlValue.Integer(listId), SqlValue.Integer(clipId));
        }
        NotifyChange();
    }

    /// <summary>批量把条目加入/移出一个列表,一次事务、一次刷新。</summary>
    public void SetMembership(IReadOnlyList<long> clipIds, long listId, bool isMember) =>
        Batch(() =>
        {
            foreach (var clipId in clipIds) SetMembership(clipId, listId, isMember);
        });

    // MARK: - 列表内排序

    /// <summary>手动列表里的成员,从上到下。位置相同的新近加入者在前,与列表查询的排序一致。</summary>
    public IReadOnlyList<long> ListOrder(long listId) =>
        Db.Query("SELECT clip_id FROM list_items WHERE list_id = ? ORDER BY position, clip_id DESC", [SqlValue.Integer(listId)], row => row.Integer(0));

    /// <summary>
    /// 把条目移到同一列表里另一条目的位置,其余条目的相对顺序不变。
    /// 位置随即重新编号为 0…n-1,新加入的条目(位置为负)因此始终排在最上面。
    /// </summary>
    public void MoveListItem(long clipId, long targetClipId, long listId)
    {
        var order = ListOrder(listId).ToList();
        var from = order.IndexOf(clipId);
        var to = order.IndexOf(targetClipId);
        if (from < 0 || to < 0 || from == to) return;
        order.RemoveAt(from);
        order.Insert(to, clipId);
        SetListOrder(order, listId);
    }

    /// <summary>按给定顺序为列表成员编号;不在列表里的 id 被忽略。</summary>
    public void SetListOrder(IReadOnlyList<long> clipIds, long listId) =>
        Batch(() =>
        {
            for (var position = 0; position < clipIds.Count; position++)
            {
                Db.Execute(
                    "UPDATE list_items SET position = ? WHERE list_id = ? AND clip_id = ?",
                    SqlValue.Integer(position), SqlValue.Integer(listId), SqlValue.Integer(clipIds[position]));
            }
            NotifyChange();
        });

    /// <summary>放弃手动排列,回到"越新越靠前"。</summary>
    public void SortListByDate(long listId)
    {
        Db.Execute(
            $"UPDATE list_items SET position = (SELECT {DateOrderedPosition} FROM clips WHERE id = list_items.clip_id) WHERE list_id = ?",
            SqlValue.Integer(listId));
        NotifyChange();
    }

    private static string? EncodeRules(SmartListRules? rules) => rules is null ? null : SmartListRulesJson.Encode(rules);
}
