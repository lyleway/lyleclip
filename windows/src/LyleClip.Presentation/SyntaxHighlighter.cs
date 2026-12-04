namespace LyleClip.Presentation;

public enum TokenKind
{
    Plain,
    Keyword,
    Type,
    String,
    Comment,
    Number,
}

public readonly record struct SyntaxToken(TokenKind Kind, string Text);

/// <summary>
/// 轻量代码着色:单遍扫描,覆盖主流 C 系 / Python / Shell / JSON / HTML 的共性语法。
/// 不识别具体语言:剪贴板里的片段通常不完整,通用词法比精确语法更可靠。
/// 各个词首尾相接、覆盖整段输入。
/// </summary>
public static class SyntaxHighlighter
{
    private static readonly HashSet<string> DeclarationKeywords =
        ["func", "def", "function", "fn", "class", "struct", "enum", "protocol", "interface", "trait", "impl"];

    /// <summary>各语言关键字的并集。</summary>
    private static readonly HashSet<string> Keywords = new(
        """
        import from as def class struct enum protocol extension func fn function let var const val if else elif
        for while do switch case default break continue return guard where in is not and or try catch except
        finally throw throws raise async await public private protected internal static final override init self
        this super nil null None true false True False new delete typealias interface implements extends package
        use mod pub impl trait match loop mut lambda yield with pass global assert export void weak unowned lazy
        some any SELECT FROM WHERE INSERT UPDATE DELETE CREATE TABLE INTO VALUES JOIN ORDER BY GROUP LIMIT AND OR
        NOT NULL select insert update
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries),
        StringComparer.Ordinal);

    public static IReadOnlyList<SyntaxToken> Tokenize(string code)
    {
        // 先只记下各词的范围:相邻同类的词合并时只改结束位置,最后才取子串,长段的符号与空白不会反复拷贝
        List<(TokenKind Kind, int Start, int End)> spans = [];
        var index = 0;
        var expectsDeclarationName = false;

        void Emit(TokenKind kind, int end)
        {
            if (spans.Count > 0 && spans[^1].Kind == kind) spans[^1] = (kind, spans[^1].Start, end);
            else spans.Add((kind, index, end));
            index = end;
        }

        while (index < code.Length)
        {
            var character = code[index];
            if (CommentEnd(code, index) is { } commentEnd)
            {
                Emit(TokenKind.Comment, commentEnd);
            }
            else if (character is '"' or '\'' or '`')
            {
                Emit(TokenKind.String, StringEnd(code, index, character));
            }
            else if (char.IsNumber(character) && !PrecededByIdentifier(code, index))
            {
                Emit(TokenKind.Number, RunEnd(code, index + 1, static c => char.IsAsciiHexDigit(c) || c is '.' or 'x' or '_'));
            }
            else if (char.IsLetter(character) || character is '_' or '@' or '#')
            {
                var end = RunEnd(code, index + 1, static c => char.IsLetterOrDigit(c) || c == '_');
                var word = code[index..end];
                var kind = Classify(word, expectsDeclarationName);
                expectsDeclarationName = kind == TokenKind.Keyword && DeclarationKeywords.Contains(word);
                Emit(kind, end);
            }
            else
            {
                if (!char.IsWhiteSpace(character)) expectsDeclarationName = false;
                Emit(TokenKind.Plain, index + 1);
            }
        }
        return [.. spans.Select(span => new SyntaxToken(span.Kind, code[span.Start..span.End]))];
    }

    private static TokenKind Classify(string word, bool declaration)
    {
        if (word[0] is '@' or '#') return word.Length > 1 ? TokenKind.Keyword : TokenKind.Plain;
        if (Keywords.Contains(word)) return TokenKind.Keyword;
        if (declaration) return TokenKind.Type;
        return char.IsUpper(word[0]) && word.Length > 1 && word.Any(char.IsLower) ? TokenKind.Type : TokenKind.Plain;
    }

    /// <summary>行注释(<c>//</c>、行首的 <c># </c> 与 <c>#!</c>)与块注释;命中时返回注释结束的位置。</summary>
    private static int? CommentEnd(string code, int index)
    {
        var rest = code.AsSpan(index);
        if (rest.StartsWith("//", StringComparison.Ordinal)
            || ((rest.StartsWith("# ", StringComparison.Ordinal) || rest.StartsWith("#!", StringComparison.Ordinal)) && IsLineStart(code, index)))
        {
            return NewlineIndex(code, index) ?? code.Length;
        }
        if (!rest.StartsWith("/*", StringComparison.Ordinal)) return null;
        var close = code.IndexOf("*/", index + 2, StringComparison.Ordinal);
        return close < 0 ? code.Length : close + 2;
    }

    private static bool IsLineStart(string code, int index)
    {
        for (var cursor = index - 1; cursor >= 0; cursor--)
        {
            if (IsNewline(code[cursor])) return true;
            if (!char.IsWhiteSpace(code[cursor])) return false;
        }
        return true;
    }

    private static int? NewlineIndex(string code, int start)
    {
        for (var cursor = start; cursor < code.Length; cursor++)
        {
            if (IsNewline(code[cursor])) return cursor;
        }
        return null;
    }

    /// <summary>字符串的结束位置。普通引号的字符串不跨行,免得撇号(如 don't)吞掉后面所有内容;反引号字符串可以跨行。</summary>
    private static int StringEnd(string code, int index, char quote)
    {
        var cursor = index + 1;
        while (cursor < code.Length)
        {
            var character = code[cursor];
            if (character == '\\')
            {
                // 反斜杠后面的字符原样跳过;换行符 CRLF 算一个字符
                var escaped = code.AsSpan(cursor + 1).StartsWith("\r\n", StringComparison.Ordinal) ? 3 : 2;
                cursor = Math.Min(cursor + escaped, code.Length);
                continue;
            }
            if (character == quote) return cursor + 1;
            if (IsNewline(character) && quote != '`') return cursor;
            cursor++;
        }
        return code.Length;
    }

    private static bool PrecededByIdentifier(string code, int index) =>
        index > 0 && (char.IsLetter(code[index - 1]) || code[index - 1] == '_');

    private static int RunEnd(string code, int start, Func<char, bool> accepts)
    {
        var cursor = start;
        while (cursor < code.Length && accepts(code[cursor])) cursor++;
        return cursor;
    }

    private static bool IsNewline(char character) => character is '\n' or '\r' or '\u000B' or '\u000C' or '\u0085' or '\u2028' or '\u2029';
}
