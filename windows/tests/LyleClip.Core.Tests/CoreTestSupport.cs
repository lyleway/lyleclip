using LyleClip.Core.Storage;

// 性能用例以进程的 CPU 时间为准,并行执行的其他用例会掺进来,所以整个测试集串行运行
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace LyleClip.Core.Tests;

internal static class Archives
{
    /// <summary>让出界面线程的回调在测试里没有意义,直接返回已完成的任务。</summary>
    private static ClipArchive For(ClipStore store) => new(store, () => Task.CompletedTask);

    public static Task<int> ExportAsync(ClipStore store, string destination, IProgress<ArchiveProgress>? progress = null) =>
        For(store).ExportAsync(destination, progress);

    public static Task<ImportSummary> ImportAsync(ClipStore store, string source, int maxItems = 10_000, IProgress<ArchiveProgress>? progress = null) =>
        For(store).ImportBackupAsync(source, maxItems, retentionDays: 0, progress);

    public static void WithBackup(string path, Action<SqlDatabase> edit)
    {
        using var backup = new SqlDatabase(path);
        edit(backup);
    }
}

/// <summary>同步记录进度:<see cref="Progress{T}"/> 会把回调投递到别的线程,顺序与时机都不确定,不适合断言。</summary>
internal sealed class RecordingProgress : IProgress<ArchiveProgress>
{
    public List<ArchiveProgress> Reports { get; } = [];

    public void Report(ArchiveProgress value) => Reports.Add(value);
}

internal static class LegacySchema
{
    /// <summary>
    /// 版本 1 发布时的结构原样保留在测试里:迁移与备份导入都必须能处理真实用户手里的旧库,这份定义永远不能改。
    /// </summary>
    public static readonly string[] VersionOne =
    [
        """
        CREATE TABLE clips(
            id INTEGER PRIMARY KEY AUTOINCREMENT, kind TEXT NOT NULL, content TEXT NOT NULL, search_text TEXT NOT NULL,
            title TEXT, hash TEXT NOT NULL, source_bundle_id TEXT, source_name TEXT, date REAL NOT NULL,
            image_file TEXT, rtf BLOB, html BLOB, byte_size INTEGER NOT NULL
        )
        """,
        "CREATE INDEX clips_date ON clips(date DESC)",
        "CREATE INDEX clips_hash ON clips(hash)",
        "CREATE TABLE lists(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, color TEXT NOT NULL, rules TEXT, position INTEGER NOT NULL)",
        """
        CREATE TABLE list_items(
            list_id INTEGER NOT NULL REFERENCES lists(id) ON DELETE CASCADE,
            clip_id INTEGER NOT NULL REFERENCES clips(id) ON DELETE CASCADE,
            PRIMARY KEY(list_id, clip_id)
        ) WITHOUT ROWID
        """,
        "CREATE INDEX list_items_clip ON list_items(clip_id)",
    ];

    public static void Create(SqlDatabase database)
    {
        foreach (var statement in VersionOne) database.Execute(statement);
    }
}
