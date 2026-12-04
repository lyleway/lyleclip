using System.Diagnostics;
using LyleClip.Core.Clips;
using LyleClip.Core.Storage;

// 性能用例以进程的 CPU 时间为准,并行执行的其他用例会掺进来,所以整个测试集串行运行
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace LyleClip.Core.Tests;

/// <summary>每个测试一个临时目录,以及在里面创建的所有库;测试结束时一并关闭、删除。</summary>
public sealed class TestWorkspace : IDisposable
{
    private readonly List<ClipStore> _stores = [];

    public TestWorkspace()
    {
        Directory = Path.Combine(Path.GetTempPath(), $"lyleclip-tests-{Guid.NewGuid():N}");
        System.IO.Directory.CreateDirectory(Directory);
    }

    public string Directory { get; }

    public string BackupFile => Path.Combine(Directory, "test.lyleclip");

    public string ImagesOf(string name) => Path.Combine(Directory, $"{name}-images");

    /// <summary>内存数据库 + 工作区里的图片目录。</summary>
    public ClipStore Store(string name = "main") => Track(new ClipStore(":memory:", ImagesOf(name)));

    /// <summary>落盘的数据库,用于验证重新打开后的状态。</summary>
    public ClipStore OpenOnDisk(string name = "disk") => Track(new ClipStore(Path.Combine(Directory, $"{name}.sqlite"), ImagesOf(name)));

    public void Dispose()
    {
        foreach (var store in _stores) store.Dispose();
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录残留不影响结果
        }
    }

    private ClipStore Track(ClipStore store)
    {
        _stores.Add(store);
        return store;
    }
}

internal static class Make
{
    public static ClipDraft Draft(string content, ClipKind? kind = null, string? source = null, DateTimeOffset? date = null)
    {
        var resolved = kind ?? ContentClassifier.Classify(content);
        return new ClipDraft(resolved, content, ClipBuilder.Hash(resolved, content), date ?? DateTimeOffset.UtcNow)
        {
            SourceAppId = source,
            SourceName = source,
        };
    }

    /// <summary>内容靠 <paramref name="tag"/> 区分的图片草稿(不同 tag 得到不同哈希与图片文件)。</summary>
    public static ClipDraft ImageDraft(string tag, DateTimeOffset? date = null) =>
        new(ClipKind.Image, "", ClipBuilder.Hash(ClipKind.Image, tag), date ?? DateTimeOffset.UtcNow)
        {
            ImageData = System.Text.Encoding.UTF8.GetBytes(tag),
            ImageExtension = "png",
        };
}

internal static class Samples
{
    public static DateTimeOffset Base { get; } = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);

    public static DateTimeOffset At(double seconds) => Base.AddSeconds(seconds);

    public static long[] Ids(IEnumerable<ClipItem> items) => [.. items.Select(item => item.Id)];

    public static string Describe(IReadOnlyDictionary<long, IReadOnlySet<long>> memberships) =>
        string.Join(";", memberships.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}:[{string.Join(",", pair.Value.Order())}]"));

    public static IReadOnlyList<long> Search(ClipStore store, string text) => Ids(store.Items(new ItemQuery { Search = text }));

    public static IReadOnlyList<ClipItem> All(ClipStore store) => store.Items(new ItemQuery());

    public static IReadOnlyList<ClipItem> InList(ClipStore store, ClipList list) => store.Items(new ItemQuery { Scope = ListScope.Of(list) });
}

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

internal static class CpuTime
{
    /// <summary>
    /// <paramref name="work"/> 消耗的 CPU 秒数。性能用例用它而不是墙钟:机器负载造成的等待不会算进来,
    /// 只拦截代码自身的退化。测试集串行运行,进程 CPU 时间就是被测代码的。
    /// </summary>
    public static double Of(Action work)
    {
        var process = Process.GetCurrentProcess();
        var start = process.TotalProcessorTime;
        work();
        process.Refresh();
        return (process.TotalProcessorTime - start).TotalSeconds;
    }
}
