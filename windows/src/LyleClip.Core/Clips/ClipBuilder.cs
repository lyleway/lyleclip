using System.Security.Cryptography;
using System.Text;
using LyleClip.Core.Settings;

namespace LyleClip.Core.Clips;

/// <summary>一次剪贴板读取的纯数据快照。把系统剪贴板隔离在平台层之外,采集逻辑因此可以脱离它测试。</summary>
public sealed record ClipboardSnapshot
{
    /// <summary>剪贴板上出现的格式名,供忽略规则判断。</summary>
    public IReadOnlyList<string> Formats { get; init; } = [];

    public string? Text { get; init; }
    public byte[]? Rtf { get; init; }
    public byte[]? Html { get; init; }
    public byte[]? ImageData { get; init; }
    public string? ImageExtension { get; init; }
    public IReadOnlyList<string> FilePaths { get; init; } = [];
    public string? SourceAppId { get; init; }
    public string? SourceName { get; init; }
}

public sealed record CaptureLimits
{
    public int MaxTextBytes { get; init; } = 2_000_000;
    public int MaxImageBytes { get; init; } = 30_000_000;
    public int MaxRichBytes { get; init; } = 1_000_000;
}

public static class ClipBuilder
{
    private const int HashBytes = 16;
    private const int EncodeChunkChars = 4096;

    /// <summary>
    /// 返回 null 表示该次剪贴板内容应被忽略(命中忽略规则、为空或超过大小限制)。
    /// 优先级:文件 > 文本 > 图片。Excel、网页等会同时提供文本和渲染图,此时文本才是用户想要的。
    /// </summary>
    public static ClipDraft? Draft(ClipboardSnapshot snapshot, ExclusionPolicy policy, CaptureLimits? limits = null, DateTimeOffset? now = null)
    {
        limits ??= new CaptureLimits();
        var date = now ?? DateTimeOffset.UtcNow;
        if (policy.ShouldIgnore(snapshot.SourceAppId, snapshot.Formats, snapshot.Text)) return null;

        if (snapshot.FilePaths.Count > 0)
        {
            return MakeDraft(ClipKind.File, string.Join('\n', snapshot.FilePaths), snapshot, date);
        }
        if (snapshot.Text is { } text && IsCapturable(text, limits))
        {
            return MakeDraft(ContentClassifier.Classify(text), text, snapshot, date) with
            {
                Rtf = WithinLimit(snapshot.Rtf, limits.MaxRichBytes),
                Html = WithinLimit(snapshot.Html, limits.MaxRichBytes),
            };
        }
        if (snapshot.ImageData is { Length: > 0 } image && image.Length <= limits.MaxImageBytes)
        {
            return MakeDraft(ClipKind.Image, "", snapshot, date) with
            {
                Hash = Digest(image),
                ImageData = image,
                ImageExtension = snapshot.ImageExtension ?? "png",
            };
        }
        return null;
    }

    /// <summary>
    /// 用户在应用内手写的文本:不是从别处复制来的,不套用忽略规则,其余(分类、大小限制)与采集一致。
    /// </summary>
    public static ClipDraft? Draft(string text, CaptureLimits? limits = null, DateTimeOffset? now = null)
    {
        if (!IsCapturable(text, limits ?? new CaptureLimits())) return null;
        return MakeDraft(ContentClassifier.Classify(text), text, new ClipboardSnapshot(), now ?? DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// 文本类内容的身份:类型加上去掉首尾空白与换行后的内容。
    /// 终端多带的换行、网页选区多带的空格不该让同一段文字变成两条;中间的空白属于内容本身,照样区分。
    /// 编辑文本后也用它重新计算。
    /// </summary>
    public static string Hash(ClipKind kind, string content)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hasher.AppendData(Encoding.UTF8.GetBytes(kind.RawValue()));
        hasher.AppendData([0]);
        AppendUtf8(hasher, content.AsSpan().Trim());
        return Hex(hasher.GetHashAndReset());
    }

    /// <summary>分块编码:两百万字符的文本不必先整体转成一份巨大的字节数组再喂给哈希。</summary>
    private static void AppendUtf8(IncrementalHash hasher, ReadOnlySpan<char> text)
    {
        var encoder = Encoding.UTF8.GetEncoder();
        Span<byte> buffer = stackalloc byte[EncodeChunkChars * 3 + 4];
        for (var offset = 0; offset < text.Length; offset += EncodeChunkChars)
        {
            var chunk = text.Slice(offset, Math.Min(EncodeChunkChars, text.Length - offset));
            var written = encoder.GetBytes(chunk, buffer, flush: offset + chunk.Length == text.Length);
            hasher.AppendData(buffer[..written]);
        }
    }

    private static bool IsCapturable(string text, CaptureLimits limits) =>
        !string.IsNullOrWhiteSpace(text) && Encoding.UTF8.GetByteCount(text) <= limits.MaxTextBytes;

    private static byte[]? WithinLimit(byte[]? data, int limit) => data is not null && data.Length <= limit ? data : null;

    private static ClipDraft MakeDraft(ClipKind kind, string content, ClipboardSnapshot snapshot, DateTimeOffset date) =>
        new(kind, content, Hash(kind, content), date)
        {
            SourceAppId = snapshot.SourceAppId,
            SourceName = snapshot.SourceName,
        };

    private static string Digest(byte[] data) => Hex(SHA256.HashData(data));

    /// <summary>取前 16 字节(128 位)已足够区分剪贴板历史里的内容。</summary>
    private static string Hex(byte[] digest) => Convert.ToHexStringLower(digest.AsSpan(0, HashBytes));
}
