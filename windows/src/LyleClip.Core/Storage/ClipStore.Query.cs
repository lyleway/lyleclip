using LyleClip.Core.Clips;

namespace LyleClip.Core.Storage;

/// <summary>读取与查询。</summary>
public sealed partial class ClipStore
{
    private static readonly string SelectItem =
        $"""
        SELECT c.id, c.kind, substr(c.content, 1, {PreviewLength}), c.title, c.source_bundle_id,
               c.source_name, c.date, c.image_file, c.byte_size FROM clips c
        """;

    public ClipItem? Item(long id) =>
        Db.Query(SelectItem + " WHERE c.id = ?", [SqlValue.Integer(id)], ReadItem).FirstOrDefault();

    public IReadOnlyList<ClipItem> Items(ItemQuery query, DateTimeOffset? now = null)
    {
        var parts = QueryParts.For(query, now ?? DateTimeOffset.UtcNow);
        var sql = SelectItem + parts.Join + parts.WhereClause + $" ORDER BY {parts.OrderBy} LIMIT ?";
        return Db.Query(sql, [.. parts.Parameters, SqlValue.Integer(query.Limit)], ReadItem);
    }

    public int Count(ItemQuery query, DateTimeOffset? now = null)
    {
        var parts = QueryParts.For(query, now ?? DateTimeOffset.UtcNow);
        return (int)Db.ScalarInt("SELECT COUNT(*) FROM clips c" + parts.Join + parts.WhereClause, [.. parts.Parameters]);
    }

    public string? FullContent(long id) =>
        Db.Query("SELECT content FROM clips WHERE id = ?", [SqlValue.Integer(id)], row => row.Text(0)).FirstOrDefault();

    public RichClipboardData? RichData(long id) =>
        Db.Query("SELECT rtf, html FROM clips WHERE id = ?", [SqlValue.Integer(id)], row => new RichClipboardData(row.Blob(0), row.Blob(1))).FirstOrDefault();

    /// <summary>图片文件名来自数据库(可能是外部导入的),不是单纯的文件名就当作没有图片,不去碰文件系统。</summary>
    public string? ImagePath(ClipItem item) =>
        item.ImageFile is { } file && PlainFileName.IsValid(file) ? Path.Combine(ImagesDirectory, file) : null;

    private static ClipItem ReadItem(SqlRow row) => new(
        Id: row.Integer(0),
        Kind: ClipKindNames.Parse(row.Text(1)) ?? ClipKind.Text,
        Preview: row.Text(2) ?? "",
        Title: row.Text(3),
        SourceAppId: row.Text(4),
        SourceName: row.Text(5),
        Date: SqlDates.FromEpochSeconds(row.Real(6)),
        ImageFile: row.Text(7),
        ByteSize: (int)row.Integer(8));

    private sealed class QueryParts
    {
        private readonly List<string> _conditions = [];
        private readonly List<SqlValue> _parameters = [];

        public string Join { get; private set; } = "";

        /// <summary>默认最近复制的在前;手动列表按用户排好的位置。</summary>
        public string OrderBy { get; private set; } = "c.date DESC, c.id DESC";

        public string WhereClause => _conditions.Count == 0 ? "" : " WHERE " + string.Join(" AND ", _conditions);

        public IReadOnlyList<SqlValue> Parameters => _parameters;

        /// <summary>参数顺序必须与 SQL 文本中 <c>?</c> 出现的顺序一致:JOIN 在最前,其后是范围条件,最后是搜索词。</summary>
        public static QueryParts For(ItemQuery query, DateTimeOffset now)
        {
            var parts = new QueryParts();
            if (query.Scope is ListScope.ListOnly { List: var list })
            {
                if (list.Rules is { } rules)
                {
                    if (SmartListPredicate.Compile(rules, now, TimeZoneInfo.Local) is { } predicate)
                    {
                        parts._conditions.Add(predicate.Clause);
                        parts._parameters.AddRange(predicate.Parameters);
                    }
                }
                else
                {
                    parts.Join = " JOIN list_items li ON li.clip_id = c.id AND li.list_id = ?";
                    parts._parameters.Add(SqlValue.Integer(list.Id));
                    parts.OrderBy = "li.position, c.id DESC";
                }
            }
            foreach (var term in query.Search.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                parts._conditions.Add("instr(c.search_text, ?) > 0");
                parts._parameters.Add(SqlValue.Text(term));
            }
            return parts;
        }
    }
}
