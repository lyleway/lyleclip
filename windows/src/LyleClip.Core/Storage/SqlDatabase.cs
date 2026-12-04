using SQLitePCL;

namespace LyleClip.Core.Storage;

public sealed class SqlException(string message, string sql) : Exception($"SQLite: {message} [{sql}]");

/// <summary>结果集中的一行,按列下标读取。仅在 <see cref="SqlDatabase.Query{T}"/> 的映射函数内有效。</summary>
public readonly struct SqlRow
{
    private readonly sqlite3_stmt _statement;

    internal SqlRow(sqlite3_stmt statement) => _statement = statement;

    public long Integer(int column) => raw.sqlite3_column_int64(_statement, column);

    public double Real(int column) => raw.sqlite3_column_double(_statement, column);

    public string? Text(int column) =>
        raw.sqlite3_column_type(_statement, column) == raw.SQLITE_NULL ? null : raw.sqlite3_column_text(_statement, column).utf8_to_string();

    public byte[]? Blob(int column) =>
        raw.sqlite3_column_type(_statement, column) == raw.SQLITE_NULL ? null : raw.sqlite3_column_blob(_statement, column).ToArray();
}

/// <summary>
/// 单连接 SQLite 封装。不做内部加锁:调用方(ClipStore)保证在同一线程串行使用。
/// </summary>
public sealed class SqlDatabase : IDisposable
{
    private readonly sqlite3 _handle;

    static SqlDatabase() => Batteries_V2.Init();

    /// <param name="path">传 ":memory:" 得到内存数据库(测试用)。</param>
    public SqlDatabase(string path)
    {
        var code = raw.sqlite3_open_v2(path, out _handle, raw.SQLITE_OPEN_READWRITE | raw.SQLITE_OPEN_CREATE, null);
        if (code != raw.SQLITE_OK)
        {
            var message = raw.sqlite3_errmsg(_handle).utf8_to_string();
            _handle.Dispose();
            throw new SqlException(message, $"open {path}");
        }
    }

    public long LastInsertRowId => raw.sqlite3_last_insert_rowid(_handle);

    public int Changes => raw.sqlite3_changes(_handle);

    public void Execute(string sql, params ReadOnlySpan<SqlValue> values)
    {
        using var statement = Prepare(sql, values);
        while (Step(statement, sql)) { }
    }

    public List<T> Query<T>(string sql, ReadOnlySpan<SqlValue> values, Func<SqlRow, T> map)
    {
        using var statement = Prepare(sql, values);
        var rows = new List<T>();
        while (Step(statement, sql)) rows.Add(map(new SqlRow(statement)));
        return rows;
    }

    public List<T> Query<T>(string sql, Func<SqlRow, T> map) => Query(sql, [], map);

    public long ScalarInt(string sql, params ReadOnlySpan<SqlValue> values)
    {
        using var statement = Prepare(sql, values);
        return Step(statement, sql) ? raw.sqlite3_column_int64(statement, 0) : 0;
    }

    public T Transaction<T>(Func<T> body)
    {
        Execute("BEGIN IMMEDIATE");
        try
        {
            var result = body();
            Execute("COMMIT");
            return result;
        }
        catch
        {
            TryRollback();
            throw;
        }
    }

    public void Dispose() => _handle.Dispose();

    /// <summary>回滚失败(比如连接已出错)时保留最初的异常,不让回滚的错误盖住它。</summary>
    private void TryRollback()
    {
        try
        {
            Execute("ROLLBACK");
        }
        catch (SqlException error)
        {
            Log.Error("Rollback failed", error);
        }
    }

    private sqlite3_stmt Prepare(string sql, ReadOnlySpan<SqlValue> values)
    {
        if (raw.sqlite3_prepare_v2(_handle, sql, out var statement) != raw.SQLITE_OK) throw Failure(sql);
        try
        {
            for (var index = 0; index < values.Length; index++) Bind(statement, index + 1, values[index], sql);
            return statement;
        }
        catch
        {
            statement.Dispose();
            throw;
        }
    }

    /// <summary>返回 true 表示还有下一行。</summary>
    private bool Step(sqlite3_stmt statement, string sql) => raw.sqlite3_step(statement) switch
    {
        raw.SQLITE_ROW => true,
        raw.SQLITE_DONE => false,
        _ => throw Failure(sql),
    };

    private void Bind(sqlite3_stmt statement, int index, SqlValue value, string sql)
    {
        var code = value.Kind switch
        {
            SqlKind.Integer => raw.sqlite3_bind_int64(statement, index, value.IntegerValue),
            SqlKind.Real => raw.sqlite3_bind_double(statement, index, value.RealValue),
            SqlKind.Text => raw.sqlite3_bind_text(statement, index, value.TextValue),
            SqlKind.Blob => raw.sqlite3_bind_blob(statement, index, value.BlobValue),
            _ => raw.sqlite3_bind_null(statement, index),
        };
        if (code != raw.SQLITE_OK) throw Failure(sql);
    }

    private SqlException Failure(string sql) => new(raw.sqlite3_errmsg(_handle).utf8_to_string(), sql);
}
