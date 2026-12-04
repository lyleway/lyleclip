using System.Text.RegularExpressions;

namespace LyleClip.Core.Settings;

/// <summary>ExclusionRules 的编译形式:正则只编译一次,采集热路径上直接匹配。</summary>
public sealed class ExclusionPolicy
{
    /// <summary>用户写的正则可能慢到卡住界面线程;超时按"没命中"处理,宁可多记一条,也不能冻结应用。</summary>
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

    private readonly HashSet<string> _appIds;
    private readonly HashSet<string> _formats;
    private readonly Regex[] _regexes;

    public ExclusionPolicy(ExclusionRules rules)
    {
        // Windows 的文件名与已注册的剪贴板格式名都不分大小写
        _appIds = new HashSet<string>(rules.AppIds, StringComparer.OrdinalIgnoreCase);
        _formats = new HashSet<string>(rules.ClipboardFormats, StringComparer.OrdinalIgnoreCase);
        // 非法正则直接丢弃:设置界面会在输入时校验,这里只负责不让坏数据拖垮采集
        _regexes = rules.RegexPatterns.Where(IsValidPattern).Select(pattern => new Regex(pattern, RegexOptions.None, MatchTimeout)).ToArray();
    }

    public bool ShouldIgnore(string? sourceAppId, IEnumerable<string> formats, string? text)
    {
        if (sourceAppId is not null && _appIds.Contains(sourceAppId)) return true;
        if (formats.Any(_formats.Contains)) return true;
        return text is not null && _regexes.Any(regex => Matches(regex, text));
    }

    public static bool IsValidPattern(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.None, MatchTimeout);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool Matches(Regex regex, string text)
    {
        try
        {
            return regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
