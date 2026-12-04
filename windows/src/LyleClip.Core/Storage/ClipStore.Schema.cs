namespace LyleClip.Core.Storage;

/// <summary>数据库结构与迁移。与 macOS 版共用同一套结构:备份文件在两个平台之间互通,迁移也必须逐项一致。</summary>
public sealed partial class ClipStore
{
    /// <summary>
    /// <c>clips</c> 表的全部列。回收区表与它逐列对应,新增列时必须同步给 <c>trashed_clips</c>
    /// (测试校验两张表的列一致)。
    /// </summary>
    internal static readonly IReadOnlyList<string> ClipColumns =
    [
        "id", "kind", "content", "search_text", "title", "hash", "source_bundle_id", "source_name",
        "date", "image_file", "rtf", "html", "byte_size", "ocr_text",
    ];

    /// <summary>按时间排序时条目在列表里的位置(<c>clips</c> 行的时间取负):越新越靠前,且小于手动排序后的任何位置。</summary>
    internal const string DateOrderedPosition = "-CAST(date * 1000 AS INTEGER)";

    /// <summary>
    /// 第 N 项把库从版本 N 升到 N+1。已发布的项不可改动,演进只能追加新项。
    /// <c>Prepare</c> 做 SQL 做不了的数据整理,先于 <c>Statements</c> 执行,二者同在一个事务里;
    /// 它返回整理后不再被引用的图片文件名,文件在事务提交后才清理,升级失败回滚时不会丢图片。
    /// </summary>
    private static readonly Migration[] Migrations =
    [
        new(
        [
            """
            CREATE TABLE IF NOT EXISTS clips(
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                kind TEXT NOT NULL,
                content TEXT NOT NULL,
                search_text TEXT NOT NULL,
                title TEXT,
                hash TEXT NOT NULL,
                source_bundle_id TEXT,
                source_name TEXT,
                date REAL NOT NULL,
                image_file TEXT,
                rtf BLOB,
                html BLOB,
                byte_size INTEGER NOT NULL
            )
            """,
            "CREATE INDEX IF NOT EXISTS clips_date ON clips(date DESC)",
            "CREATE INDEX IF NOT EXISTS clips_hash ON clips(hash)",
            """
            CREATE TABLE IF NOT EXISTS lists(
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                color TEXT NOT NULL,
                rules TEXT,
                position INTEGER NOT NULL
            )
            """,
            """
            CREATE TABLE IF NOT EXISTS list_items(
                list_id INTEGER NOT NULL REFERENCES lists(id) ON DELETE CASCADE,
                clip_id INTEGER NOT NULL REFERENCES clips(id) ON DELETE CASCADE,
                PRIMARY KEY(list_id, clip_id)
            ) WITHOUT ROWID
            """,
            "CREATE INDEX IF NOT EXISTS list_items_clip ON list_items(clip_id)",
        ]),
        new(
        [
            // 图片里识别出的文字:NULL 表示还没识别过,空串表示识别过但没有文字
            "ALTER TABLE clips ADD COLUMN ocr_text TEXT",
            // 回收区:最近一次删除的条目及其列表归属,支持撤销删除
            "CREATE TABLE trashed_clips AS SELECT * FROM clips WHERE 0",
            "CREATE TABLE trashed_list_items(list_id INTEGER NOT NULL, clip_id INTEGER NOT NULL)",
        ]),
        new(
        [
            // 条目在手动列表里的位置,升序即从上到下。旧数据按"最近复制的在前"排好,升级后顺序不变;
            // 新加入列表的条目取负的毫秒时间戳,比手动排序后的 0…n-1 都小,所以总是出现在最上面
            "ALTER TABLE list_items ADD COLUMN position INTEGER NOT NULL DEFAULT 0",
            "UPDATE list_items SET position = -CAST((SELECT date FROM clips WHERE id = list_items.clip_id) * 1000 AS INTEGER)",
            "CREATE INDEX list_items_order ON list_items(list_id, position)",
            "ALTER TABLE trashed_list_items ADD COLUMN position INTEGER NOT NULL DEFAULT 0",
        ]),
        // 内容身份改为忽略首尾空白:Prepare 先把此前被当成不同内容的条目并成一条,哈希才可能唯一
        new(
            [
                "CREATE UNIQUE INDEX clips_hash_unique ON clips(hash)",
                "DROP INDEX IF EXISTS clips_hash",
            ],
            store => store.NormalizeIdentities()),
        new(
        [
            // 条目的固定时刻:非空即已固定,越晚越靠前。回收区同步带上,撤销删除后仍然固定
            "ALTER TABLE clips ADD COLUMN pinned_at REAL",
            "ALTER TABLE trashed_clips ADD COLUMN pinned_at REAL",
            // 默认列表按固定时刻、复制时刻倒序:前几百条直接顺着索引读出,不必对全表排序
            "CREATE INDEX clips_listing ON clips(pinned_at DESC, date DESC, id DESC)",
        ]),
        new(
        [
            // 固定是面板的开关,条目不再带固定标记:移除固定列。SQLite 要求先删掉引用它的索引
            "DROP INDEX clips_listing",
            "ALTER TABLE clips DROP COLUMN pinned_at",
            "ALTER TABLE trashed_clips DROP COLUMN pinned_at",
        ]),
    ];

    /// <summary>当前库结构的版本号;备份文件据此判断自己是否来自更新的版本。</summary>
    internal static int SchemaVersion => Migrations.Length;

    private void Migrate()
    {
        Db.Execute("PRAGMA foreign_keys = ON");
        Db.Execute("PRAGMA journal_mode = WAL");
        Db.Execute("PRAGMA synchronous = NORMAL");
        var current = (int)Db.ScalarInt("PRAGMA user_version");
        for (var version = current; version < Migrations.Length; version++)
        {
            var migration = Migrations[version];
            var orphanedImages = Db.Transaction(() =>
            {
                var orphaned = migration.Prepare?.Invoke(this) ?? [];
                foreach (var statement in migration.Statements) Db.Execute(statement);
                Db.Execute($"PRAGMA user_version = {version + 1}");
                return orphaned;
            });
            RemoveUnreferencedImageFiles(orphanedImages);
        }
    }

    private sealed record Migration(IReadOnlyList<string> Statements, Func<ClipStore, IReadOnlyList<string>>? Prepare = null);
}
