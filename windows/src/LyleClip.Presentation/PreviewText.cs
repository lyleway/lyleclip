using System.Collections;
using System.Globalization;

namespace LyleClip.Presentation;

public enum PreviewStyle
{
    /// <summary>普通文字与链接。</summary>
    Prose,

    /// <summary>代码:等宽字体加语法着色。</summary>
    Code,
}

/// <summary>预览里的一个段落:一行文字(过长的行被断成几段),以及它的着色分段。</summary>
public sealed record PreviewParagraph(string Text, IReadOnlyList<SyntaxToken> Tokens);

/// <summary>
/// 预览里要显示的整段文本,按段落组织。界面按段落虚拟化:只有滚动到的段落才会被排版,
/// 2 MB 的文本与一句话打开预览一样快,滚动即可看全。段落在被访问时才生成,不要枚举整个集合。
/// </summary>
public sealed class PreviewText : IReadOnlyList<PreviewParagraph>
{
    /// <summary>
    /// 语法着色只覆盖前这么多个字符:分词耗时与长度成正比,更长的代码,剩下的部分按普通文字显示,不为着色拖慢打开预览。
    /// </summary>
    public const int HighlightLimit = 50_000;

    /// <summary>
    /// 单个段落的字符数上限。压缩过的 JSON、base64 之类整篇只有一行:不断开,排版这一行就要等上许多秒。
    /// 更长的行每隔这么多个字符断开一次,每个段落的排版成本因此有了上限。
    /// </summary>
    public const int ParagraphLimit = 4_096;

    private readonly string _text;
    private readonly (int Start, int Length)[] _paragraphs;

    /// <summary>每个字符的着色类别,只覆盖着色范围之内的部分。</summary>
    private readonly TokenKind[] _kinds;

    public PreviewText(string text, PreviewStyle style)
    {
        _text = text;
        Style = style;
        _paragraphs = SplitParagraphs(text);
        _kinds = style == PreviewStyle.Code ? Classify(text) : [];
    }

    public PreviewStyle Style { get; }

    public int Count => _paragraphs.Length;

    public PreviewParagraph this[int index]
    {
        get
        {
            var (start, length) = _paragraphs[index];
            var text = _text.Substring(start, length);
            return new PreviewParagraph(text, Tokens(start, length, text));
        }
    }

    // MARK: - 分段

    private static (int Start, int Length)[] SplitParagraphs(string text)
    {
        List<(int Start, int Length)> paragraphs = [];
        var start = 0;
        while (start <= text.Length)
        {
            var lineEnd = NewlineIndex(text, start) ?? text.Length;
            AddLine(paragraphs, text, start, lineEnd);
            if (lineEnd == text.Length) break;
            // CRLF 是一个换行
            start = lineEnd + (text[lineEnd] == '\r' && lineEnd + 1 < text.Length && text[lineEnd + 1] == '\n' ? 2 : 1);
        }
        return [.. paragraphs];
    }

    private static void AddLine(List<(int Start, int Length)> paragraphs, string text, int start, int end)
    {
        while (end - start > ParagraphLimit)
        {
            var cut = SafeCut(text, start, start + ParagraphLimit);
            paragraphs.Add((start, cut - start));
            start = cut;
        }
        paragraphs.Add((start, end - start));
    }

    /// <summary>
    /// 断点不能把一个字符拆开:不落在代理对、组合字符、零宽连接符(emoji 序列)中间。
    /// 从候选位置往前退到一个完整字符的开头;整个窗口都是同一个字符簇(无限堆叠的组合符)时无处可退,
    /// 此时只保证不拆开代理对,免得切出无数个单字符段落。
    /// </summary>
    private static int SafeCut(string text, int start, int candidate)
    {
        var cut = candidate;
        while (cut > start + 1 && (IsJoining(text[cut]) || text[cut - 1] == ZeroWidthJoiner)) cut--;
        if (cut > start + 1) return cut;
        return char.IsLowSurrogate(text[candidate]) ? candidate - 1 : candidate;
    }

    private const char ZeroWidthJoiner = '\u200D';

    private static bool IsJoining(char character) =>
        char.IsLowSurrogate(character)
        || character == ZeroWidthJoiner
        || CharUnicodeInfo.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;

    private static int? NewlineIndex(string text, int start)
    {
        var index = text.AsSpan(start).IndexOfAny("\n\r\u2028\u2029\u0085");
        return index < 0 ? null : start + index;
    }

    // MARK: - 着色

    private static TokenKind[] Classify(string text)
    {
        var kinds = new TokenKind[Math.Min(text.Length, HighlightLimit)];
        var position = 0;
        foreach (var token in SyntaxHighlighter.Tokenize(text[..kinds.Length]))
        {
            kinds.AsSpan(position, token.Text.Length).Fill(token.Kind);
            position += token.Text.Length;
        }
        return kinds;
    }

    private List<SyntaxToken> Tokens(int start, int length, string text)
    {
        if (Style == PreviewStyle.Prose || length == 0 || start >= _kinds.Length) return [new SyntaxToken(TokenKind.Plain, text)];

        // 按类别连续的区间分段;着色范围之外的尾部按普通文字显示
        List<SyntaxToken> tokens = [];
        var coloured = Math.Min(length, _kinds.Length - start);
        var runStart = 0;
        for (var offset = 1; offset <= coloured; offset++)
        {
            if (offset < coloured && _kinds[start + offset] == _kinds[start + runStart]) continue;
            tokens.Add(new SyntaxToken(_kinds[start + runStart], text[runStart..offset]));
            runStart = offset;
        }
        if (coloured < length) tokens.Add(new SyntaxToken(TokenKind.Plain, text[coloured..]));
        return tokens;
    }

    public IEnumerator<PreviewParagraph> GetEnumerator()
    {
        for (var index = 0; index < Count; index++) yield return this[index];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
