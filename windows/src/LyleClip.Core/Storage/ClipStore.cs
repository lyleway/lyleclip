using System.Text;
using LyleClip.Core.Clips;

namespace LyleClip.Core.Storage;

/// <summary>
/// 剪贴板历史的持久层:SQLite 存元数据与文本,图片落盘为文件。
/// 非线程安全,约定只在界面线程使用(采集与界面都在同一个线程)。
/// </summary>
public sealed partial class ClipStore : IDisposable
{
    /// <summary>列表里每条只带这么多个字符的预览,完整内容按需读取。</summary>
    public const int PreviewLength = 2_000;

    private const int SearchTextLength = 20_000;

    private int _batchDepth;
    private bool _hasPendingChange;

    public ClipStore(string databasePath, string imagesDirectory)
    {
        Db = new SqlDatabase(databasePath);
        ImagesDirectory = imagesDirectory;
        try
        {
            Migrate();
            // 回收区只服务于当次运行内的"撤销删除",不跨启动保留已删除的内容
            EmptyTrash();
        }
        catch
        {
            Db.Dispose();
            throw;
        }
    }

    /// <summary>任何写操作成功后触发,界面据此刷新。批量写入(<see cref="Batch{T}"/>)期间合并为结束时的一次。</summary>
    public event Action? Changed;

    public string ImagesDirectory { get; }

    internal SqlDatabase Db { get; }

    /// <summary>生产入口:数据库与图片放在同一目录。</summary>
    public static ClipStore Open(string directory)
    {
        Directory.CreateDirectory(directory);
        return new ClipStore(Path.Combine(directory, "clips.sqlite"), Path.Combine(directory, "Images"));
    }

    public void Dispose() => Db.Dispose();

    // MARK: - 写入

    /// <summary>相同内容(哈希相同)只保留一条,重复复制等于把它提到最前。</summary>
    public long Save(ClipDraft draft)
    {
        long id;
        if (ClipId(draft.Hash) is { } existing)
        {
            Refresh(existing, draft);
            id = existing;
        }
        else
        {
            id = Insert(draft);
        }
        NotifyChange();
        return id;
    }

    /// <summary>导入用:库里已有相同内容时保持原样(不改日期与来源),返回 null。</summary>
    public long? InsertIfAbsent(ClipDraft draft)
    {
        if (ClipId(draft.Hash) is not null) return null;
        var id = Insert(draft);
        NotifyChange();
        return id;
    }

    public long? ClipId(string hash) =>
        Db.Query("SELECT id FROM clips WHERE hash = ? LIMIT 1", [SqlValue.Text(hash)], row => row.Integer(0)).FirstOrNull();

    /// <summary>除 <paramref name="id"/> 这一条之外,哈希相同的条目。</summary>
    public long? ClipId(string hash, long excluding) =>
        Db.Query("SELECT id FROM clips WHERE hash = ? AND id != ? LIMIT 1", [SqlValue.Text(hash), SqlValue.Integer(excluding)], row => row.Integer(0)).FirstOrNull();

    /// <summary>
    /// 目前最大的条目 id,没有条目时为 0。之后新增的条目 id 都比它大(AUTOINCREMENT),
    /// 导入据此区分"这次新增的"与原有的。
    /// </summary>
    public long NewestClipId() => Db.ScalarInt("SELECT COALESCE(MAX(id), 0) FROM clips");

    /// <summary>id 大于 <paramref name="id"/> 的条目数;不指定时就是全部条目数。</summary>
    public int ClipCount(long after = 0) => (int)Db.ScalarInt("SELECT COUNT(*) FROM clips WHERE id > ?", SqlValue.Integer(after));

    /// <summary>把多次写入合并成一个事务和一次界面刷新。可嵌套,只有最外层开启事务。</summary>
    public T Batch<T>(Func<T> body)
    {
        if (_batchDepth > 0) return body();
        _batchDepth++;
        try
        {
            return Db.Transaction(body);
        }
        finally
        {
            _batchDepth--;
            if (_hasPendingChange)
            {
                _hasPendingChange = false;
                Changed?.Invoke();
            }
        }
    }

    public void Batch(Action body) => Batch(() =>
    {
        body();
        return 0;
    });

    public void NotifyChange()
    {
        if (_batchDepth > 0) _hasPendingChange = true;
        else Changed?.Invoke();
    }

    /// <summary>
    /// 粘贴后把条目提到最前。<paramref name="ids"/> 按粘贴顺序给出,提前后保持这个先后顺序:最后一条最新。
    /// 相邻条目相差 1 毫秒,足以排出先后又不会让时间显示出现偏差。
    /// </summary>
    public void Touch(IReadOnlyList<long> ids, DateTimeOffset? at = null)
    {
        var newest = SqlDates.ToEpochSeconds(at ?? DateTimeOffset.UtcNow);
        Batch(() =>
        {
            for (var offset = 0; offset < ids.Count; offset++)
            {
                Db.Execute("UPDATE clips SET date = ? WHERE id = ?", SqlValue.Real(newest - offset * 0.001), SqlValue.Integer(ids[ids.Count - 1 - offset]));
            }
        });
    }

    public void SetTitle(string? title, long id)
    {
        var normalized = title?.Trim();
        var newTitle = string.IsNullOrEmpty(normalized) ? null : normalized;
        var row = Db.Query("SELECT content, ocr_text FROM clips WHERE id = ?", [SqlValue.Integer(id)], row => (Content: row.Text(0) ?? "", Recognized: row.Text(1))).FirstOrNull();
        if (row is not { } stored) return;
        Db.Execute(
            "UPDATE clips SET title = ?, search_text = ? WHERE id = ?",
            SqlValue.From(newTitle), SqlValue.Text(SearchText(stored.Content, newTitle, stored.Recognized)), SqlValue.Integer(id));
        NotifyChange();
    }

    /// <summary>
    /// 编辑文本:内容变了,类型、哈希、搜索文本都要重算,原有的富文本也不再对应,一并丢弃。
    /// 改成了与另一条相同的内容时,两条并成这一条(沿用它的 id,界面上的选中不丢),而不是并存两条。
    /// </summary>
    public void SetText(string text, long id)
    {
        if (Item(id) is not { } item || !item.Kind.IsTextual()) return;
        var kind = ContentClassifier.Classify(text);
        var hash = ClipBuilder.Hash(kind, text);
        Batch(() =>
        {
            if (ClipId(hash, excluding: id) is { } other) MergeDuplicate(other, id);
            // 并入时可能沿用了另一条的标题,搜索文本按合并后的标题算
            var title = Item(id)?.Title;
            Db.Execute(
                "UPDATE clips SET kind = ?, content = ?, search_text = ?, hash = ?, byte_size = ?, rtf = NULL, html = NULL WHERE id = ?",
                SqlValue.Text(kind.RawValue()), SqlValue.Text(text), SqlValue.Text(SearchText(text, title)),
                SqlValue.Text(hash), SqlValue.Integer(Encoding.UTF8.GetByteCount(text)), SqlValue.Integer(id));
            NotifyChange();
        });
    }

    public void Delete(long id) => DeleteRows("id = ?", SqlValue.Integer(id));

    /// <summary>清空历史,但保留已加入手动列表的条目。清空是彻底的,回收区一并清掉,不再提供撤销。</summary>
    public void ClearHistory()
    {
        EmptyTrash();
        DeleteRows("id NOT IN (SELECT clip_id FROM list_items)");
    }

    /// <summary>按数量与天数裁剪历史;0 表示该项不限。加入手动列表的条目视为用户主动保存,永不清理。</summary>
    public void Trim(int maxItems, int retentionDays, DateTimeOffset? now = null)
    {
        const string Unlisted = "id NOT IN (SELECT clip_id FROM list_items)";
        if (maxItems > 0)
        {
            DeleteRows($"{Unlisted} AND id NOT IN (SELECT id FROM clips ORDER BY date DESC, id DESC LIMIT ?)", SqlValue.Integer(maxItems));
        }
        if (retentionDays <= 0) return;
        var cutoff = (now ?? DateTimeOffset.UtcNow).AddDays(-retentionDays);
        DeleteRows($"{Unlisted} AND date < ?", SqlValue.From(cutoff));
    }

    // MARK: - Internal

    /// <summary>
    /// 搜索列预先小写化:SQLite 的 lower() 只处理 ASCII,在这里处理才能正确匹配所有语言。
    /// 只取开头一段,避免一份超大文本撑大索引列;按 UTF-16 单元截取,但不拆开代理对。
    /// </summary>
    internal static string SearchText(string content, string? title, string? recognizedText = null)
    {
        var length = Math.Min(content.Length, SearchTextLength);
        if (length < content.Length && char.IsHighSurrogate(content[length - 1])) length--;
        var text = new StringBuilder(content, 0, length, length + 64).Append('\n').Append(title);
        if (recognizedText is not null) text.Append('\n').Append(recognizedText);
        return text.ToString().ToLowerInvariant();
    }

    /// <summary>
    /// 删除的是条目行;图片文件只在没有任何行(含回收区)再引用时才移除。
    /// 文件名来自数据库,而备份文件里的内容不可信:只认单纯的文件名,不能借 <c>..\</c> 删到图片目录之外。
    /// </summary>
    internal void RemoveUnreferencedImageFiles(IEnumerable<string> names)
    {
        foreach (var name in names.Where(PlainFileName.IsValid))
        {
            long referenced;
            try
            {
                referenced = Db.ScalarInt(
                    "SELECT EXISTS(SELECT 1 FROM clips WHERE image_file = ?1) OR EXISTS(SELECT 1 FROM trashed_clips WHERE image_file = ?1)",
                    SqlValue.Text(name));
            }
            catch (SqlException error)
            {
                // 查不出是否还被引用时宁可留着文件
                Log.Error("Checking image references failed", error);
                continue;
            }
            // 文件正被别的程序占用(预览、杀毒扫描)时删不掉,留下的孤立图片不影响任何条目
            if (referenced == 0) FileCleanup.TryDeleteFile(Path.Combine(ImagesDirectory, name));
        }
    }

    // MARK: - Private

    private long Insert(ClipDraft draft)
    {
        var imageFile = draft.ImageData is { } data ? WriteImage(data, $"{draft.Hash}.{draft.ImageExtension ?? "png"}") : null;
        Db.Execute(
            """
            INSERT INTO clips(kind, content, search_text, hash, source_bundle_id, source_name, date, image_file, rtf, html, byte_size)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            """,
            SqlValue.Text(draft.Kind.RawValue()), SqlValue.Text(draft.Content), SqlValue.Text(SearchText(draft.Content, null)),
            SqlValue.Text(draft.Hash), SqlValue.From(draft.SourceAppId), SqlValue.From(draft.SourceName),
            SqlValue.From(draft.Date), SqlValue.From(imageFile), SqlValue.From(draft.Rtf), SqlValue.From(draft.Html),
            SqlValue.Integer(draft.ImageData?.Length ?? Encoding.UTF8.GetByteCount(draft.Content)));
        return Db.LastInsertRowId;
    }

    /// <summary>
    /// 同一内容再次复制:提到最前并更新来源。内容只在首尾空白上与库里这份不同时(终端多带的换行等),
    /// 换成刚复制的这一份,之后粘贴出来的就是用户最近一次复制的样子;标题与所属列表不变。
    /// </summary>
    private void Refresh(long id, ClipDraft draft)
    {
        Db.Execute(
            """
            UPDATE clips SET date = ?, source_bundle_id = COALESCE(?, source_bundle_id),
                             source_name = COALESCE(?, source_name) WHERE id = ?
            """,
            SqlValue.From(draft.Date), SqlValue.From(draft.SourceAppId), SqlValue.From(draft.SourceName), SqlValue.Integer(id));
        var stored = Db.Query(
            "SELECT content = ?, title FROM clips WHERE id = ?",
            [SqlValue.Text(draft.Content), SqlValue.Integer(id)],
            row => (IsSame: row.Integer(0) == 1, Title: row.Text(1))).FirstOrNull();
        if (stored is not { IsSame: false } changed) return;
        Db.Execute(
            "UPDATE clips SET content = ?, search_text = ?, byte_size = ?, rtf = ?, html = ? WHERE id = ?",
            SqlValue.Text(draft.Content), SqlValue.Text(SearchText(draft.Content, changed.Title)),
            SqlValue.Integer(Encoding.UTF8.GetByteCount(draft.Content)), SqlValue.From(draft.Rtf), SqlValue.From(draft.Html), SqlValue.Integer(id));
    }

    private string WriteImage(byte[] data, string name)
    {
        Directory.CreateDirectory(ImagesDirectory);
        AtomicFile.WriteAllBytes(Path.Combine(ImagesDirectory, name), data);
        return name;
    }

    private void DeleteRows(string condition, params ReadOnlySpan<SqlValue> values)
    {
        var files = Db.Query($"SELECT image_file FROM clips WHERE {condition} AND image_file IS NOT NULL", values, row => row.Text(0));
        Db.Execute($"DELETE FROM clips WHERE {condition}", values);
        var removedRows = Db.Changes;
        RemoveUnreferencedImageFiles(files.OfType<string>());
        if (removedRows > 0) NotifyChange();
    }
}
