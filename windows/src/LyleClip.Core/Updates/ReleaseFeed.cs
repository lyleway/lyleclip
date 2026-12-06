using System.Text.Json;

namespace LyleClip.Core.Updates;

/// <summary>一个已经发布的版本。</summary>
/// <param name="Version">版本号。</param>
/// <param name="Url">这个版本的发布页(更新说明与下载都在上面),交给浏览器打开。</param>
public sealed record ReleaseInfo(ReleaseVersion Version, Uri Url);

/// <summary>
/// GitHub 发布列表的解析。macOS 版与 Windows 版的发布放在同一个仓库里,靠标签前缀区分:
/// macOS 是 v1.1.1,Windows 是 windows-v0.1.1。
/// </summary>
public static class ReleaseFeed
{
    public const string WindowsTagPrefix = "windows-v";

    /// <summary>
    /// 列表里带 <paramref name="tagPrefix"/> 前缀、版本号最大的一个发布;没有符合的发布返回 null,列表本身读不懂时抛出 <see cref="JsonException"/>。
    /// 草稿还没有公开;预发布版要看调用方:Windows 版目前的发布都标为预发布,不算就永远提示不了。
    /// 取版本号最大的而不是最新创建的:补发旧版本的修复时,创建顺序与版本顺序并不一致。
    /// </summary>
    public static ReleaseInfo? Latest(ReadOnlyMemory<byte> utf8Json, string tagPrefix, bool includesPrereleases)
    {
        using var document = JsonDocument.Parse(utf8Json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("The release list is not an array.");

        ReleaseInfo? latest = null;
        foreach (var entry in document.RootElement.EnumerateArray())
        {
            if (ReleaseOf(entry, tagPrefix, includesPrereleases) is { } release && (latest is null || release.Version.IsNewerThan(latest.Version))) latest = release;
        }
        return latest;
    }

    /// <summary>单个条目的字段缺失或类型不对时只丢掉它自己,不让整份列表读不出来。</summary>
    private static ReleaseInfo? ReleaseOf(JsonElement entry, string tagPrefix, bool includesPrereleases)
    {
        if (entry.ValueKind != JsonValueKind.Object
            || StringField(entry, "tag_name") is not { } tag
            || FlagField(entry, "draft") is not { } isDraft
            || FlagField(entry, "prerelease") is not { } isPrerelease
            || StringField(entry, "html_url") is not { } link)
        {
            return null;
        }
        if (isDraft || (isPrerelease && !includesPrereleases) || !tag.StartsWith(tagPrefix, StringComparison.Ordinal)) return null;
        // 链接点击后交给系统打开:只信任 GitHub 的 https 页面,不能是别的协议或别的站点
        if (!Uri.TryCreate(link, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps || url.Host != "github.com") return null;
        return ReleaseVersion.TryParse(tag[tagPrefix.Length..], out var version) ? new ReleaseInfo(version, url) : null;
    }

    private static string? StringField(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool? FlagField(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
}
