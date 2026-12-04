using System.Text;

namespace LyleClip.Presentation.Tests;

public sealed class SyntaxHighlighterTests
{
    private static List<(TokenKind Kind, string Text)> Coloured(string code) =>
        [.. SyntaxHighlighter.Tokenize(code).Where(token => token.Kind != TokenKind.Plain).Select(token => (token.Kind, token.Text))];

    private static string Joined(string code) => string.Concat(SyntaxHighlighter.Tokenize(code).Select(token => token.Text));

    [Fact]
    public void ColoursAPythonDeclarationAndString()
    {
        var tokens = Coloured("def hello_world():\n    print(\"Hello, World!\")");

        Assert.Equal([TokenKind.Keyword, TokenKind.Type, TokenKind.String], tokens.Select(token => token.Kind));
        Assert.Equal(["def", "hello_world", "\"Hello, World!\""], tokens.Select(token => token.Text));
    }

    [Fact]
    public void ColoursSwiftAttributesTypesAndComments()
    {
        var tokens = Coloured("@IBOutlet weak var label: UILabel! // note");

        Assert.Equal(["@IBOutlet", "weak", "var", "UILabel", "// note"], tokens.Select(token => token.Text));
        Assert.Equal([TokenKind.Keyword, TokenKind.Keyword, TokenKind.Keyword, TokenKind.Type, TokenKind.Comment], tokens.Select(token => token.Kind));
    }

    [Fact]
    public void AnApostropheDoesNotSwallowFollowingLines()
    {
        var tokens = Coloured("don't stop\nlet x = 1");

        Assert.Contains((TokenKind.Keyword, "let"), tokens);
        Assert.Contains((TokenKind.Number, "1"), tokens);
    }

    [Fact]
    public void BlockCommentsAndHashComments()
    {
        Assert.Equal("/* a\nb */", Coloured("/* a\nb */ x")[0].Text);
        Assert.Equal(TokenKind.Comment, Coloured("# python comment\ny = 2")[0].Kind);
        Assert.Equal(TokenKind.Keyword, Coloured("#include <stdio.h>")[0].Kind);
    }

    [Fact]
    public void AHashInTheMiddleOfALineIsNotAComment() =>
        Assert.DoesNotContain(Coloured("x = 1 # not a comment"), token => token.Kind == TokenKind.Comment);

    [Fact]
    public void AnUnterminatedBlockCommentRunsToTheEnd() => Assert.Equal([(TokenKind.Comment, "/* open\nstill")], Coloured("/* open\nstill"));

    [Fact]
    public void ALineCommentEndsBeforeTheLineBreak()
    {
        Assert.Equal([(TokenKind.Comment, "// a")], Coloured("// a\r\nplain"));
        Assert.Equal("// a\r\nplain", Joined("// a\r\nplain"));
    }

    [Fact]
    public void BackslashEscapesDoNotEndAString() =>
        Assert.Equal([(TokenKind.String, "\"a\\\"b\"")], Coloured("\"a\\\"b\" x"));

    [Fact]
    public void AnEscapedLineBreakContinuesTheString() =>
        Assert.Equal([(TokenKind.String, "\"a\\\r\nb\"")], Coloured("\"a\\\r\nb\" x"));

    [Fact]
    public void OrdinaryStringsStopAtTheLineEndButBackticksSpanLines()
    {
        Assert.Equal([(TokenKind.String, "\"open")], Coloured("\"open\nnext"));
        Assert.Equal([(TokenKind.String, "`two\nlines`")], Coloured("`two\nlines` x"));
    }

    [Fact]
    public void NumbersIncludeHexAndDecimalsButNotDigitsInsideNames()
    {
        Assert.Equal([(TokenKind.Number, "0x1F"), (TokenKind.Number, "3.14")], Coloured("0x1F 3.14"));
        Assert.Empty(Coloured("abc123 _4"));
    }

    [Fact]
    public void WordsAfterADeclarationKeywordAreTypes()
    {
        Assert.Equal([(TokenKind.Keyword, "class"), (TokenKind.Type, "myThing")], Coloured("class myThing"));
        Assert.Equal([(TokenKind.Keyword, "fn"), (TokenKind.Type, "main")], Coloured("fn main()"));
    }

    [Fact]
    public void TerminatesOnUnusualCharacters()
    {
        // ² 与 ½ 满足 IsNumber 但不是十六进制数字,是潜在的死循环输入
        Assert.NotEmpty(SyntaxHighlighter.Tokenize("x² + ½ = ٣"));
        Assert.Empty(SyntaxHighlighter.Tokenize(""));
        Assert.NotEmpty(SyntaxHighlighter.Tokenize("\"unterminated"));
    }

    [Theory]
    [InlineData("func f(_ a: Int) -> String { return \"x\\(a)\" } // end\n/* c */ 0x1F 3.14")]
    [InlineData("emoji 😀 and 𝒜 letters, 汉字 \"字符串\" // 注释\r\n# x")]
    [InlineData("   \r\n\t\u2028\u2029 \u0085 ")]
    [InlineData("\"a\\")]
    [InlineData("/*")]
    [InlineData("'\\")]
    public void TokensCoverTheWholeInputWithoutGaps(string code) => Assert.Equal(code, Joined(code));

    [Fact]
    public void TokensNeverSplitASurrogatePair()
    {
        foreach (var token in SyntaxHighlighter.Tokenize("a😀b \"😀\" // 😀\n😀"))
        {
            Assert.False(char.IsLowSurrogate(token.Text[0]), token.Text);
            Assert.False(char.IsHighSurrogate(token.Text[^1]), token.Text);
        }
    }

    [Fact]
    public void AdjacentTokensOfTheSameKindAreMerged()
    {
        var tokens = SyntaxHighlighter.Tokenize("a + b");
        Assert.Equal(["a + b"], tokens.Select(token => token.Text));
    }

    [Fact]
    public void LargeInputIsTokenizedInLinearTime()
    {
        // 符号与空白逐字符产生词,合并时若反复拷贝整段文字,耗时会随长度平方增长
        var code = new StringBuilder().Insert(0, "+ - ; ", 40_000).ToString();
        SyntaxHighlighter.Tokenize(code);

        var seconds = CpuTime.Of(() => SyntaxHighlighter.Tokenize(code));

        Assert.True(seconds < 1, $"240,000 个字符的分词花了 {seconds:F2} 秒");
    }
}
