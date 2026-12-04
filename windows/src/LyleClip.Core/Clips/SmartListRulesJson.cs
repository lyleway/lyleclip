using System.Globalization;
using System.Text;
using System.Text.Json;

namespace LyleClip.Core.Clips;

/// <summary>
/// 规则在数据库里的 JSON 形态,与 macOS 版逐字节一致:备份合并按"名称 + 规则文本"判断两个列表是不是同一个,
/// 两端把同一份规则存成不同的文本,就会合并出重复的列表。因此不用通用序列化器,按固定的键序与转义规则手写。
/// </summary>
internal static class SmartListRulesJson
{
    public static string Encode(SmartListRules rules)
    {
        var json = new StringBuilder("{\"conditions\":[");
        for (var index = 0; index < rules.Conditions.Count; index++)
        {
            if (index > 0) json.Append(',');
            AppendCondition(json, rules.Conditions[index]);
        }
        json.Append("],\"match\":");
        AppendString(json, rules.Match == SmartMatch.All ? "all" : "any");
        return json.Append('}').ToString();
    }

    /// <summary>任何一处结构不对都返回 null,由调用方当作"没有条件"处理。</summary>
    public static SmartListRules? Decode(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("match", out var match)
                || !root.TryGetProperty("conditions", out var conditions)
                || conditions.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var parsed = new List<SmartCondition>();
            foreach (var element in conditions.EnumerateArray())
            {
                if (DecodeCondition(element) is not { } condition) return null;
                parsed.Add(condition);
            }

            return match.GetString() switch
            {
                "all" => new SmartListRules { Match = SmartMatch.All, Conditions = parsed },
                "any" => new SmartListRules { Match = SmartMatch.Any, Conditions = parsed },
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            // 字段类型与预期不符(比如 match 不是字符串)
            return null;
        }
    }

    private static void AppendCondition(StringBuilder json, SmartCondition condition)
    {
        switch (condition)
        {
            case SmartCondition.CreationDate date:
                AppendCase(json, "creationDate", "_0", PeriodName(date.Period));
                break;
            case SmartCondition.SourceApp source:
                AppendCase(json, "sourceApp", "bundleID", source.AppId);
                break;
            case SmartCondition.ContentType content:
                AppendCase(json, "contentType", "_0", content.Kind.RawValue());
                break;
            case SmartCondition.TextContains text:
                AppendCase(json, "textContains", "_0", text.Text);
                break;
            case SmartCondition.FileExtension extension:
                AppendCase(json, "fileExtension", "_0", extension.Extension);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(condition));
        }
    }

    private static SmartCondition? DecodeCondition(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        using var properties = element.EnumerateObject();
        if (!properties.MoveNext()) return null;
        var (name, payload) = (properties.Current.Name, properties.Current.Value);
        if (properties.MoveNext() || payload.ValueKind != JsonValueKind.Object) return null;

        return name switch
        {
            "creationDate" => Argument(payload, "_0") is { } period && ParsePeriod(period) is { } parsed
                ? new SmartCondition.CreationDate(parsed)
                : null,
            "sourceApp" => Argument(payload, "bundleID") is { } appId ? new SmartCondition.SourceApp(appId) : null,
            "contentType" => ClipKindNames.Parse(Argument(payload, "_0")) is { } kind ? new SmartCondition.ContentType(kind) : null,
            "textContains" => Argument(payload, "_0") is { } text ? new SmartCondition.TextContains(text) : null,
            "fileExtension" => Argument(payload, "_0") is { } extension ? new SmartCondition.FileExtension(extension) : null,
            _ => null,
        };
    }

    private static string? Argument(JsonElement payload, string key) =>
        payload.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static void AppendCase(StringBuilder json, string name, string argument, string value)
    {
        json.Append("{\"").Append(name).Append("\":{\"").Append(argument).Append("\":");
        AppendString(json, value);
        json.Append("}}");
    }

    private static string PeriodName(DatePeriod period) => period switch
    {
        DatePeriod.Today => "today",
        DatePeriod.Yesterday => "yesterday",
        DatePeriod.Last7Days => "last7Days",
        DatePeriod.Last30Days => "last30Days",
        _ => throw new ArgumentOutOfRangeException(nameof(period)),
    };

    private static DatePeriod? ParsePeriod(string name) => Enum.GetValues<DatePeriod>().Cast<DatePeriod?>().FirstOrDefault(period => PeriodName(period!.Value) == name);

    /// <summary>转义规则与 Swift 的 JSONEncoder 相同:"/" 也转义,控制字符用小写十六进制,其余字符(含 emoji)原样输出。</summary>
    private static void AppendString(StringBuilder json, string value)
    {
        json.Append('"');
        foreach (var character in value)
        {
            switch (character)
            {
                case '"': json.Append("\\\""); break;
                case '\\': json.Append("\\\\"); break;
                case '/': json.Append("\\/"); break;
                case '\b': json.Append("\\b"); break;
                case '\f': json.Append("\\f"); break;
                case '\n': json.Append("\\n"); break;
                case '\r': json.Append("\\r"); break;
                case '\t': json.Append("\\t"); break;
                case < ' ': json.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture)); break;
                default: json.Append(character); break;
            }
        }
        json.Append('"');
    }
}
