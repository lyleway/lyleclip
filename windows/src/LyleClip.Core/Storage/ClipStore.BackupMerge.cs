using LyleClip.Core.Clips;

namespace LyleClip.Core.Storage;

/// <summary>把备份库并入当前库。备份库必须已升级到当前结构,并以 <c>backup</c> 为名 ATTACH 到这个连接上。</summary>
public sealed partial class ClipStore
{
    /// <summary>
    /// 备份里将要导入的条目:内容与当前库不重复(哈希不同;备份自身重复的只取最早一条),且可信。
    /// 备份来自外部文件:内容类型必须是已知类型,图片文件名不能带路径分隔符或盘符,不能借 <c>..</c> 指向图片目录之外。
    /// 更严格的文件名检查在落盘时由 <see cref="PlainFileName"/> 完成。
    /// </summary>
    private static readonly string ImportableBackupClips =
        $"""
        FROM backup.clips b
        WHERE NOT EXISTS (SELECT 1 FROM main.clips m WHERE m.hash = b.hash)
          AND b.id = (SELECT MIN(d.id) FROM backup.clips d WHERE d.hash = b.hash)
          AND b.kind IN ({string.Join(", ", ClipKindNames.All.Select(kind => $"'{kind.RawValue()}'"))})
          AND (b.image_file IS NULL OR (b.image_file NOT IN ('', '.', '..')
               AND instr(b.image_file, '/') = 0 AND instr(b.image_file, '\') = 0 AND instr(b.image_file, ':') = 0))
        """;

    internal int BackupClipCount() => (int)Db.ScalarInt("SELECT COUNT(*) FROM backup.clips");

    /// <summary>将要导入的条目所引用的图片文件名。</summary>
    internal IReadOnlyList<string> BackupImageFilesToImport() =>
        Db.Query($"SELECT DISTINCT b.image_file {ImportableBackupClips} AND b.image_file IS NOT NULL", row => row.Text(0)).OfType<string>().ToList();

    internal byte[]? BackupImage(string file) =>
        Db.Query("SELECT data FROM backup.backup_images WHERE file = ?", [SqlValue.Text(file)], row => row.Blob(0)).FirstOrDefault();

    /// <summary>
    /// 并入备份(须在 <see cref="Batch{T}"/> 内调用,与随后的裁剪同属一个事务)。
    /// 当前库里已有的内容保持原样,只补上它在备份里所属的列表;列表按名称与规则识别,同名同规则的合并。
    /// </summary>
    internal void MergeBackup()
    {
        var columns = ClipColumns.Skip(1).ToArray();
        Db.Execute(
            $"""
            INSERT INTO clips({string.Join(", ", columns)})
            SELECT {string.Join(", ", columns.Select(column => $"b.{column}"))} {ImportableBackupClips}
            ORDER BY b.date, b.id
            """);
        Db.Execute(
            """
            INSERT INTO lists(name, color, rules, position)
            SELECT l.name, l.color, l.rules,
                   (SELECT COALESCE(MAX(position), 0) FROM main.lists) + ROW_NUMBER() OVER (ORDER BY l.position, l.id)
            FROM backup.lists l
            WHERE NOT EXISTS (SELECT 1 FROM main.lists m WHERE m.name = l.name AND m.rules IS l.rules)
            """);
        Db.Execute(
            """
            INSERT OR IGNORE INTO list_items(list_id, clip_id, position)
            SELECT ml.id, mc.id, bi.position
            FROM backup.list_items bi
            JOIN backup.lists bl ON bl.id = bi.list_id
            JOIN backup.clips bc ON bc.id = bi.clip_id
            JOIN main.lists ml ON ml.name = bl.name AND ml.rules IS bl.rules
            JOIN main.clips mc ON mc.hash = bc.hash
            """);
        NotifyChange();
    }
}
