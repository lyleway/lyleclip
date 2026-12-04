namespace LyleClip.Core.Storage;

/// <summary>绑定到预编译语句的参数。用带标签的结构而不是 object,编译期保证类型安全。</summary>
public readonly struct SqlValue
{
    private readonly long _integer;
    private readonly double _real;
    private readonly string? _text;
    private readonly byte[]? _blob;

    private SqlValue(SqlKind kind, long integer = 0, double real = 0, string? text = null, byte[]? blob = null)
    {
        Kind = kind;
        _integer = integer;
        _real = real;
        _text = text;
        _blob = blob;
    }

    public static SqlValue Null { get; } = new(SqlKind.Null);

    internal SqlKind Kind { get; }

    internal long IntegerValue => _integer;

    internal double RealValue => _real;

    internal string TextValue => _text!;

    internal byte[] BlobValue => _blob!;

    public static SqlValue Integer(long value) => new(SqlKind.Integer, integer: value);

    public static SqlValue Real(double value) => new(SqlKind.Real, real: value);

    public static SqlValue Text(string value) => new(SqlKind.Text, text: value);

    public static SqlValue Blob(byte[] value) => new(SqlKind.Blob, blob: value);

    public static SqlValue From(string? value) => value is null ? Null : Text(value);

    public static SqlValue From(byte[]? value) => value is null ? Null : Blob(value);

    public static SqlValue From(DateTimeOffset value) => Real(SqlDates.ToEpochSeconds(value));
}

internal enum SqlKind : byte
{
    Null,
    Integer,
    Real,
    Text,
    Blob,
}

/// <summary>数据库里的时间是以秒为单位的 Unix 时间(浮点数),与 macOS 版的备份格式一致。</summary>
internal static class SqlDates
{
    public static double ToEpochSeconds(DateTimeOffset date) =>
        (date.UtcTicks - DateTime.UnixEpoch.Ticks) / (double)TimeSpan.TicksPerSecond;

    public static DateTimeOffset FromEpochSeconds(double seconds) =>
        new(DateTime.UnixEpoch.Ticks + (long)Math.Round(seconds * TimeSpan.TicksPerSecond), TimeSpan.Zero);
}
