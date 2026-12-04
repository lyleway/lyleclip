namespace LyleClip.Core.Storage;

/// <summary>
/// 回收区:只保留最近一次删除的那一批条目(含列表归属),供"撤销删除"。
/// 条目被移入回收区后从历史里消失,图片文件原样保留,还原时无需重新生成。
/// </summary>
public sealed partial class ClipStore
{
    /// <summary>SQLite 变量个数有上限,删除再多条目也按这个大小分批执行。</summary>
    private const int ChunkSize = 500;

    public bool HasTrash => Db.ScalarInt("SELECT EXISTS(SELECT 1 FROM trashed_clips)") == 1;

    /// <summary>移入回收区。更早的回收内容在此时被永久清除,所以撤销只针对最近一次删除。</summary>
    public void MoveToTrash(IReadOnlyList<long> ids)
    {
        if (ids.Count == 0) return;
        var columns = string.Join(", ", ClipColumns);
        var orphanedFiles = Batch(() =>
        {
            var orphaned = PurgeTrashRows();
            foreach (var chunk in ids.Chunk(ChunkSize))
            {
                var marks = string.Join(",", chunk.Select(_ => "?"));
                SqlValue[] parameters = [.. chunk.Select(SqlValue.Integer)];
                Db.Execute($"INSERT INTO trashed_clips({columns}) SELECT {columns} FROM clips WHERE id IN ({marks})", parameters);
                Db.Execute(
                    $"""
                    INSERT INTO trashed_list_items(list_id, clip_id, position)
                    SELECT list_id, clip_id, position FROM list_items WHERE clip_id IN ({marks})
                    """,
                    parameters);
                // list_items 中的归属行由外键级联删除
                Db.Execute($"DELETE FROM clips WHERE id IN ({marks})", parameters);
            }
            NotifyChange();
            return orphaned;
        });
        RemoveUnreferencedImageFiles(orphanedFiles);
    }

    /// <summary>
    /// 还原回收区的全部条目,返回它们现在在历史里的 id(按时间从新到旧)。
    /// 回收期间同内容又被复制过时不重复插入,归属并入那一条。
    /// </summary>
    public IReadOnlyList<long> RestoreFromTrash()
    {
        var columns = string.Join(", ", ClipColumns);
        return Batch(() =>
        {
            Db.Execute(
                $"""
                INSERT INTO clips({columns}) SELECT {columns} FROM trashed_clips t
                WHERE NOT EXISTS (SELECT 1 FROM clips c WHERE c.hash = t.hash)
                """);
            Db.Execute(
                """
                INSERT OR IGNORE INTO list_items(list_id, clip_id, position)
                SELECT tl.list_id, c.id, tl.position FROM trashed_list_items tl
                JOIN trashed_clips t ON t.id = tl.clip_id
                JOIN clips c ON c.hash = t.hash
                JOIN lists l ON l.id = tl.list_id
                """);
            var restored = Db.Query(
                "SELECT c.id FROM clips c WHERE c.hash IN (SELECT hash FROM trashed_clips) ORDER BY c.date DESC, c.id DESC",
                row => row.Integer(0));
            Db.Execute("DELETE FROM trashed_clips");
            Db.Execute("DELETE FROM trashed_list_items");
            NotifyChange();
            return (IReadOnlyList<long>)restored;
        });
    }

    /// <summary>永久清除回收区。</summary>
    public void EmptyTrash()
    {
        var orphaned = Batch(PurgeTrashRows);
        RemoveUnreferencedImageFiles(orphaned);
    }

    /// <summary>清空回收区的行,返回它们引用过的图片文件名;文件要等事务提交后再删。</summary>
    private List<string> PurgeTrashRows()
    {
        var files = Db.Query("SELECT DISTINCT image_file FROM trashed_clips WHERE image_file IS NOT NULL", row => row.Text(0));
        Db.Execute("DELETE FROM trashed_clips");
        Db.Execute("DELETE FROM trashed_list_items");
        return [.. files.OfType<string>()];
    }
}
