using LyleClip.Core.Clips;

namespace LyleClip.TestKit;

public static class Make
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
