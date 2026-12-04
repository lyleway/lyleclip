namespace LyleClip.Platform.Clipboard;

/// <summary>要写进剪贴板的全部内容,各格式的字节都已准备好,写入时不再做耗时的转换。</summary>
internal sealed record ClipboardPayload
{
    public string? Text { get; init; }

    public byte[]? Rtf { get; init; }

    /// <summary>不带 CF_HTML 头的 HTML 本体。</summary>
    public byte[]? Html { get; init; }

    public byte[]? Png { get; init; }

    public byte[]? DibV5 { get; init; }

    public IReadOnlyList<string> Files { get; init; } = [];
}

/// <summary>条目的内容读不出来:已被删除,或图片文件、文本内容丢失。</summary>
public sealed class ContentUnavailableException(long clipId) : Exception($"The content of clip {clipId} is unavailable");
