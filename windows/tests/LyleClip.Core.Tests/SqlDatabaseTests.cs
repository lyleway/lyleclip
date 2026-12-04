using System.Text;
using LyleClip.Core.Storage;

namespace LyleClip.Core.Tests;

public sealed class SqlDatabaseTests : IDisposable
{
    private readonly SqlDatabase _database = new(":memory:");

    public void Dispose() => _database.Dispose();

    /// <summary>
    /// 低于 3.50.2 的 SQLite 有已公开的内存损坏漏洞(CVE-2025-6965),历史库与备份都来自外部输入,
    /// 打包进来的原生库必须不低于这个版本。
    /// </summary>
    [Fact]
    public void BundledSqliteIsNewEnoughToIncludeTheSecurityFix()
    {
        var version = Version.Parse(_database.Query("SELECT sqlite_version()", row => row.Text(0)).Single()!);

        Assert.True(version >= new Version(3, 50, 2), $"SQLite {version}");
    }

    [Fact]
    public void EveryValueKindRoundTrips()
    {
        _database.Execute("CREATE TABLE t(i INTEGER, r REAL, s TEXT, b BLOB, n TEXT)");
        byte[] blob = [0, 1, 2, 255];
        _database.Execute(
            "INSERT INTO t VALUES (?, ?, ?, ?, ?)",
            SqlValue.Integer(long.MinValue), SqlValue.Real(Math.PI), SqlValue.Text("中文 😀 e\u0301"), SqlValue.Blob(blob), SqlValue.Null);

        var (integer, real, text, stored, missing) =
            _database.Query("SELECT i, r, s, b, n FROM t", row => (row.Integer(0), row.Real(1), row.Text(2), row.Blob(3), row.Text(4))).Single();

        Assert.Equal(long.MinValue, integer);
        Assert.Equal(Math.PI, real);
        Assert.Equal("中文 😀 e\u0301", text);
        Assert.Equal(blob, stored);
        Assert.Null(missing);
    }

    [Fact]
    public void NullAndEmptyBlobsStayDistinct()
    {
        _database.Execute("CREATE TABLE t(b BLOB)");
        _database.Execute("INSERT INTO t VALUES (?)", SqlValue.Null);
        _database.Execute("INSERT INTO t VALUES (?)", SqlValue.Blob([]));

        var blobs = _database.Query("SELECT b FROM t ORDER BY rowid", row => row.Blob(0));

        Assert.Equal([null, []], blobs);
    }

    [Fact]
    public void LongTextSurvivesIntact()
    {
        _database.Execute("CREATE TABLE t(s TEXT)");
        var text = new string('x', 3_000_000) + "end";
        _database.Execute("INSERT INTO t VALUES (?)", SqlValue.Text(text));

        Assert.Equal(text, _database.Query("SELECT s FROM t", row => row.Text(0)).Single());
    }

    [Fact]
    public void CompletedTransactionsAreCommittedAndFailedOnesRolledBack()
    {
        _database.Execute("CREATE TABLE t(x INTEGER)");

        Assert.Equal(7, _database.Transaction(() =>
        {
            _database.Execute("INSERT INTO t VALUES (1)");
            return 7;
        }));
        Assert.Throws<InvalidOperationException>(() => _database.Transaction<int>(() =>
        {
            _database.Execute("INSERT INTO t VALUES (2)");
            throw new InvalidOperationException("boom");
        }));

        Assert.Equal([1L], _database.Query("SELECT x FROM t", row => row.Integer(0)));
        // 回滚之后连接可以继续开始新的事务
        _database.Transaction(() =>
        {
            _database.Execute("INSERT INTO t VALUES (3)");
            return 0;
        });
        Assert.Equal(2, _database.ScalarInt("SELECT COUNT(*) FROM t"));
    }

    [Fact]
    public void ASqlErrorInsideATransactionRollsBackAndSurfacesTheSqlError()
    {
        _database.Execute("CREATE TABLE t(x INTEGER PRIMARY KEY)");

        var failure = Assert.Throws<SqlException>(() => _database.Transaction(() =>
        {
            _database.Execute("INSERT INTO t VALUES (1)");
            _database.Execute("INSERT INTO t VALUES (1)");
            return 0;
        }));

        Assert.Contains("UNIQUE", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, _database.ScalarInt("SELECT COUNT(*) FROM t"));
    }

    [Fact]
    public void AFailedStatementReportsTheSqliteMessageAndTheStatement()
    {
        var failure = Assert.Throws<SqlException>(() => _database.Execute("SELEC 1"));

        Assert.Contains("syntax error", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SELEC 1", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ScalarOfNoRowIsZeroAndChangesTrackTheLastStatement()
    {
        _database.Execute("CREATE TABLE t(x INTEGER PRIMARY KEY, y TEXT)");

        Assert.Equal(0, _database.ScalarInt("SELECT x FROM t"));

        _database.Execute("INSERT INTO t(y) VALUES ('a'), ('b'), ('c')");
        Assert.Equal(3, _database.Changes);
        Assert.Equal(3, _database.LastInsertRowId);
        _database.Execute("DELETE FROM t WHERE x > 1");
        Assert.Equal(2, _database.Changes);
    }

    [Fact]
    public void TextWithAnEmbeddedNulKeepsEverythingAfterIt()
    {
        _database.Execute("CREATE TABLE t(s TEXT)");
        var text = "before\0after";
        _database.Execute("INSERT INTO t VALUES (?)", SqlValue.Text(text));

        var stored = _database.Query("SELECT s, length(CAST(s AS BLOB)) FROM t", row => (row.Text(0), row.Integer(1))).Single();

        Assert.Equal((text, (long)Encoding.UTF8.GetByteCount(text)), stored);
    }
}
