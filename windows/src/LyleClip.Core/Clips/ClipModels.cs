namespace LyleClip.Core.Clips;

public enum ClipKind
{
    Text,
    Link,
    Code,
    Color,
    Image,
    File,
}

/// <summary>
/// 类型在数据库与备份里的存储名。与 macOS 版共用同一份文件格式,所以名字不能改。
/// </summary>
public static class ClipKindNames
{
    public static IReadOnlyList<ClipKind> All { get; } = Enum.GetValues<ClipKind>();

    public static string RawValue(this ClipKind kind) => kind switch
    {
        ClipKind.Text => "text",
        ClipKind.Link => "link",
        ClipKind.Code => "code",
        ClipKind.Color => "color",
        ClipKind.Image => "image",
        ClipKind.File => "file",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static ClipKind? Parse(string? rawValue) => All.Cast<ClipKind?>().FirstOrDefault(kind => kind!.Value.RawValue() == rawValue);

    /// <summary>内容是可编辑、可合并的文字。</summary>
    public static bool IsTextual(this ClipKind kind) => kind is ClipKind.Text or ClipKind.Link or ClipKind.Code or ClipKind.Color;
}

/// <summary>
/// 列表里展示用的剪贴板条目。<see cref="Preview"/> 只含前 <see cref="Storage.ClipStore.PreviewLength"/> 个字符,
/// 完整内容需通过 <c>ClipStore.FullContent</c> 读取,避免大文本常驻内存。
/// </summary>
public sealed record ClipItem(
    long Id,
    ClipKind Kind,
    string Preview,
    string? Title,
    string? SourceAppId,
    string? SourceName,
    DateTimeOffset Date,
    string? ImageFile,
    int ByteSize);

/// <summary>待写入存储的新条目(来自系统剪贴板的一次采集)。</summary>
public sealed record ClipDraft(
    ClipKind Kind,
    string Content,
    string Hash,
    DateTimeOffset Date)
{
    public string? SourceAppId { get; init; }
    public string? SourceName { get; init; }
    public byte[]? Rtf { get; init; }
    public byte[]? Html { get; init; }
    public byte[]? ImageData { get; init; }
    public string? ImageExtension { get; init; }
}

public sealed record RichClipboardData(byte[]? Rtf, byte[]? Html);

/// <summary>多条文本拼成列表时每条开头的符号。</summary>
public enum ListMarker
{
    Dash,
    Star,
    Numbered,
}

public enum PasteStyle
{
    /// <summary>保留来源格式。</summary>
    Original,

    /// <summary>仅纯文本。</summary>
    PlainText,

    /// <summary>纯文本,并给每条加列表符号。</summary>
    List,
}

public readonly record struct PasteMode(PasteStyle Style, ListMarker Marker = ListMarker.Dash)
{
    public static PasteMode Original { get; } = new(PasteStyle.Original);

    public static PasteMode PlainText { get; } = new(PasteStyle.PlainText);

    public static PasteMode List(ListMarker marker) => new(PasteStyle.List, marker);
}

public enum ListColor
{
    Cyan,
    Blue,
    Purple,
    Pink,
    Red,
    Orange,
    Green,
    Gray,
}

public static class ListColorNames
{
    public static IReadOnlyList<ListColor> All { get; } = Enum.GetValues<ListColor>();

    public static string RawValue(this ListColor color) => color.ToString().ToLowerInvariant();

    public static ListColor? Parse(string? rawValue) =>
        All.Cast<ListColor?>().FirstOrDefault(color => color!.Value.RawValue() == rawValue);
}

/// <param name="Rules">非 null 表示智能列表:成员由规则动态计算,而不是手动加入。</param>
public sealed record ClipList(long Id, string Name, ListColor Color, SmartListRules? Rules = null)
{
    public bool IsSmart => Rules is not null;
}

/// <summary>列表面板当前查看的范围。</summary>
public abstract record ListScope
{
    public static ListScope All { get; } = new AllScope();

    public static ListScope Of(ClipList list) => new ListOnly(list);

    private sealed record AllScope : ListScope;

    public sealed record ListOnly(ClipList List) : ListScope;
}

public sealed record ItemQuery
{
    /// <summary>面板一页的条目数,也是单次查询的默认上限。</summary>
    public const int PageSize = 300;

    public string Search { get; init; } = "";

    public ListScope Scope { get; init; } = ListScope.All;

    public int Limit { get; init; } = PageSize;
}
