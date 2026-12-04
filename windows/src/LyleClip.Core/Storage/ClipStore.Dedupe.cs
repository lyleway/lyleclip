using LyleClip.Core.Clips;

namespace LyleClip.Core.Storage;

/// <summary>同一内容在库里只有一条:内容身份就是 <see cref="ClipBuilder.Hash"/>,由 <c>clips_hash_unique</c> 索引兜底。</summary>
public sealed partial class ClipStore
{
    /// <summary>整理存量数据时一次读取的行数:大库分批读,不会把所有文本同时读进内存。</summary>
    private const int ScanChunkSize = 50;

    /// <summary>
    /// 把条目 <paramref name="victim"/> 并入 <paramref name="survivor"/> 后删除它:所属列表并入(<paramref name="survivor"/> 已在的列表保持原位,
    /// 其余沿用 <paramref name="victim"/> 的位置),<paramref name="survivor"/> 没有标题时沿用 <paramref name="victim"/> 的,时间取两者中较新的。
    /// 图片文件由调用方在事务提交后清理。
    /// </summary>
    internal void MergeDuplicate(long victim, long survivor)
    {
        Db.Execute(
            "INSERT OR IGNORE INTO list_items(list_id, clip_id, position) SELECT list_id, ?, position FROM list_items WHERE clip_id = ?",
            SqlValue.Integer(survivor), SqlValue.Integer(victim));
        var titles = Db.Query(
            "SELECT id, title FROM clips WHERE id IN (?, ?)",
            [SqlValue.Integer(victim), SqlValue.Integer(survivor)],
            row => (Id: row.Integer(0), Title: row.Text(1)));
        var survivorTitle = titles.FirstOrDefault(entry => entry.Id == survivor).Title;
        var victimTitle = titles.FirstOrDefault(entry => entry.Id == victim).Title;
        if (survivorTitle is null && victimTitle is not null) SetTitle(victimTitle, survivor);
        Db.Execute(
            "UPDATE clips SET date = MAX(date, (SELECT date FROM clips WHERE id = ?)) WHERE id = ?",
            SqlValue.Integer(victim), SqlValue.Integer(survivor));
        // 归属行由外键级联删除,已在上面并入
        Db.Execute("DELETE FROM clips WHERE id = ?", SqlValue.Integer(victim));
        NotifyChange();
    }

    /// <summary>
    /// 让每一条的哈希都等于它当前的内容身份,身份相同的并成一条,留下最近复制的那份(含它的原文)。
    /// 此前的哈希把首尾空白也算进了内容,仅这点不同的条目被当成了不同内容。
    /// 每条最终的哈希就是它所在组的身份,不同组身份互异,所以之后建唯一索引不会失败。
    /// 升级数据库时调用,须在事务内。返回被并掉的条目引用过的图片文件名,文件要等事务提交后再清理。
    /// </summary>
    internal IReadOnlyList<string> NormalizeIdentities()
    {
        var entriesByIdentity = new Dictionary<string, List<(long Id, double Date, string? ImageFile)>>();
        var staleHashes = new Dictionary<long, string>();
        long lastId = 0;
        while (true)
        {
            var rows = Db.Query(
                "SELECT id, kind, hash, date, image_file, content FROM clips WHERE id > ? ORDER BY id LIMIT ?",
                [SqlValue.Integer(lastId), SqlValue.Integer(ScanChunkSize)],
                row => (Id: row.Integer(0), Kind: ClipKindNames.Parse(row.Text(1)), Hash: row.Text(2) ?? "", Date: row.Real(3), ImageFile: row.Text(4), Content: row.Text(5) ?? ""));
            if (rows.Count == 0) break;
            lastId = rows[^1].Id;
            foreach (var row in rows)
            {
                // 图片的哈希来自图片数据,无从按文字重算,以存下的为准
                var identity = row.Kind is { } kind && kind != ClipKind.Image ? ClipBuilder.Hash(kind, row.Content) : row.Hash;
                if (!entriesByIdentity.TryGetValue(identity, out var entries)) entriesByIdentity[identity] = entries = [];
                entries.Add((row.Id, row.Date, row.ImageFile));
                if (identity != row.Hash) staleHashes[row.Id] = identity;
            }
        }

        var orphanedFiles = new List<string>();
        foreach (var entries in entriesByIdentity.Values.Where(entries => entries.Count > 1))
        {
            var ordered = entries.OrderByDescending(entry => entry.Date).ThenByDescending(entry => entry.Id).ToList();
            foreach (var victim in ordered.Skip(1))
            {
                MergeDuplicate(victim.Id, ordered[0].Id);
                staleHashes.Remove(victim.Id);
                if (victim.ImageFile is { } file) orphanedFiles.Add(file);
            }
        }
        foreach (var (id, hash) in staleHashes)
        {
            Db.Execute("UPDATE clips SET hash = ? WHERE id = ?", SqlValue.Text(hash), SqlValue.Integer(id));
        }
        return orphanedFiles;
    }
}
