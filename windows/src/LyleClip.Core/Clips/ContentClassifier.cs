using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LyleClip.Core.Clips;

/// <summary>
/// 把纯文本判定为 颜色 / 链接 / 代码 / 普通文本。
/// 采用逐行打分的启发式而不是语言解析:剪贴板里的代码片段往往不完整,无法被真正的解析器接受。
/// </summary>
public static partial class ContentClassifier
{
    private const int MaxScoredLines = 60;

    /// <summary>
    /// 判定只依赖行首特征。限定每行参与正则的长度,使分类耗时与文本总长无关:
    /// 采集在界面线程上执行,长度相关的退化会直接冻结整个应用。
    /// </summary>
    private const int MaxScoredLineLength = 256;

    private static readonly JsonReaderOptions JsonOptions = new() { MaxDepth = 512, AllowTrailingCommas = true };

    private static readonly SearchValues<char> LineBreaks = SearchValues.Create("\n\v\f\r\u0085\u2028\u2029");

    public static ClipKind Classify(string text)
    {
        var trimmed = text.Trim();
        if (ColorParser.Parse(trimmed) is not null) return ClipKind.Color;
        if (IsLink(trimmed)) return ClipKind.Link;
        if (LooksLikeCode(trimmed)) return ClipKind.Code;
        return ClipKind.Text;
    }

    public static bool IsLink(string text) => LinkSyntax.IsLink(text);

    public static bool LooksLikeCode(string text)
    {
        if (IsJsonContainer(text)) return true;
        var remaining = text.AsSpan();
        int total = 0, lines = 0;
        while (lines < MaxScoredLines && NextLine(ref remaining, out var line))
        {
            total += Score(line.Trim());
            lines++;
        }
        // 平均每行至少 1.5 分:自然语言偶尔命中一个关键字不会过线
        return lines > 0 && total >= 3 && (double)total / lines >= 1.5;
    }

    /// <summary>取下一个非空行;空行不计入行数,与按换行切分并丢弃空段一致。</summary>
    private static bool NextLine(ref ReadOnlySpan<char> remaining, out ReadOnlySpan<char> line)
    {
        while (!remaining.IsEmpty)
        {
            var end = remaining.IndexOfAny(LineBreaks);
            var length = end < 0 ? remaining.Length : end;
            line = remaining[..length];
            remaining = end < 0 ? [] : remaining[(end + 1)..];
            if (length > 0) return true;
        }
        line = default;
        return false;
    }

    /// <summary>
    /// 只校验、不建文档树,大段 JSON 也不会分配与文本等量的内存。
    /// 与 macOS 版的 JSONSerialization 一样容忍末尾多余的逗号:从 JS 对象字面量复制出来的片段常常带着。
    /// </summary>
    private static bool IsJsonContainer(string text)
    {
        if (text.Length < 2 || (text[0] != '{' && text[0] != '[')) return false;
        var buffer = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetMaxByteCount(text.Length));
        try
        {
            // 孤立的代理项在转码时被替换为 U+FFFD,不会抛异常;这类文本不可能是合法 JSON 的结构部分
            var length = Encoding.UTF8.GetBytes(text, buffer);
            var reader = new Utf8JsonReader(buffer.AsSpan(0, length), JsonOptions);
            while (reader.Read())
            {
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static int Score(ReadOnlySpan<char> line)
    {
        if (line.IsEmpty) return 0;
        var head = line.Length > MaxScoredLineLength ? line[..MaxScoredLineLength] : line;
        var score = 0;
        if (KeywordLine().IsMatch(head)) score += 1;
        if (HtmlTagLine().IsMatch(head)) score += 2;
        if (line.EndsWith("{") || line.EndsWith("}") || line.EndsWith(";") || line.EndsWith("):") || line.EndsWith("};") || line.EndsWith(");")) score += 2;
        if (OperatorToken().IsMatch(head)) score += 1;
        if (CallExpression().IsMatch(head)) score += 1;
        if (line.StartsWith("//") || line.StartsWith("/*") || line.StartsWith("*/") || line.StartsWith("#!")) score += 1;
        return score;
    }

    // 每个备选项都要整行匹配(^…$),所以 "return to sender" 这类自然语言不会因为开头的关键字被判成代码
    private const string KeywordPatterns =
        @"^(?:import\s+[\w.{}*,\s]+(\s+from\s+['""].+['""])?;?)$" +
        @"|^(?:from\s+[\w.]+\s+import\s+.+)$" +
        @"|^(?:(def|func|fn|function|class|struct|enum|interface|protocol|extension|impl)\s+\w+.*)$" +
        @"|^(?:(const|let|var|val)\s+\w+\s*(:[^=]+)?=.*)$" +
        @"|^(?:#(include|define|import|pragma)\s+.+)$" +
        @"|^(?:package\s+[\w.]+;?)$" +
        @"|^(?:(public|private|protected|static|final|override|async)\s+\w+.*)$" +
        @"|^(?:(if|for|while|switch|guard)\s*\(.*)$" +
        @"|^(?:else\s*\{)$" +
        @"|^(?:return\b.*;)$" +
        @"|^(?:(SELECT|INSERT|UPDATE|DELETE|CREATE)\s+.+)$";

    [GeneratedRegex(KeywordPatterns, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeywordLine();

    [GeneratedRegex(@"^</?[a-zA-Z][\w-]*(\s[^>]*)?/?>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagLine();

    [GeneratedRegex(@"=>|->|::|===|!==|==|!=|&&|\|\||\+=|-=", RegexOptions.CultureInvariant)]
    private static partial Regex OperatorToken();

    // (?<!\w) 让匹配只从单词起点开始:否则 \w+ 会在长单词内部的每个位置重新扫一遍,耗时随单词长度平方增长。
    [GeneratedRegex(@"(?<!\w)\w+\(.*\)", RegexOptions.CultureInvariant)]
    private static partial Regex CallExpression();
}
