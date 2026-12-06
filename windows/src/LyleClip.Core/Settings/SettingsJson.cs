using System.Text.Json;
using System.Text.Json.Serialization;

namespace LyleClip.Core.Settings;

/// <summary>
/// 设置文件的读写。读取逐字段容错:整体反序列化遇到一个缺失或写坏的字段就会失败,
/// 升级后新增的字段(或手工改坏的一项)会让用户的全部设置被重置。
/// </summary>
internal static class SettingsJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        WriteIndented = true,
    };

    public static string Write(AppSettings settings) => JsonSerializer.Serialize(settings, Options);

    /// <summary>文件不是合法 JSON 时返回默认设置。</summary>
    public static AppSettings Read(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object ? ReadSettings(document.RootElement) : new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    private static AppSettings ReadSettings(JsonElement root)
    {
        var defaults = new AppSettings();
        return new AppSettings
        {
            Placement = Field(root, "placement", defaults.Placement),
            ListStyle = Field(root, "listStyle", defaults.ListStyle),
            ShowsTrayIcon = Field(root, "showsTrayIcon", defaults.ShowsTrayIcon),
            HotKey = Field(root, "hotKey", defaults.HotKey),
            CursorHotKey = Field(root, "cursorHotKey", defaults.CursorHotKey),
            PasteLatestPlainTextHotKey = Field(root, "pasteLatestPlainTextHotKey", defaults.PasteLatestPlainTextHotKey),
            PauseHotKey = Field(root, "pauseHotKey", defaults.PauseHotKey),
            AutoPaste = Field(root, "autoPaste", defaults.AutoPaste),
            PlainTextByDefault = Field(root, "plainTextByDefault", defaults.PlainTextByDefault),
            MoveToTopAfterPasting = Field(root, "moveToTopAfterPasting", defaults.MoveToTopAfterPasting),
            PlaysSoundOnCopy = Field(root, "playsSoundOnCopy", defaults.PlaysSoundOnCopy),
            MaxItems = Field(root, "maxItems", defaults.MaxItems),
            RetentionDays = Field(root, "retentionDays", defaults.RetentionDays),
            Exclusion = ReadExclusion(root, "exclusion", defaults.Exclusion),
            Language = Field(root, "language", defaults.Language),
            ChecksForUpdates = Field(root, "checksForUpdates", defaults.ChecksForUpdates),
        };
    }

    private static ExclusionRules ReadExclusion(JsonElement parent, string name, ExclusionRules fallback)
    {
        if (!parent.TryGetProperty(name, out var root) || root.ValueKind != JsonValueKind.Object) return fallback;
        return new ExclusionRules
        {
            AppIds = Field(root, "appIds", fallback.AppIds),
            ClipboardFormats = Field(root, "clipboardFormats", fallback.ClipboardFormats),
            RegexPatterns = Field(root, "regexPatterns", fallback.RegexPatterns),
            // 没有修订号的设置存于引入修订号之前,那时的内置默认项就是第 1 版
            DefaultsRevision = Field(root, "defaultsRevision", 1),
        }.WithNewDefaults();
    }

    /// <summary>字段缺失、为 null 或类型不对时取 <paramref name="fallback"/>,不影响其他字段。</summary>
    private static T Field<T>(JsonElement root, string name, T fallback)
    {
        if (!root.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null) return fallback;
        try
        {
            return element.Deserialize<T>(Options) ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
