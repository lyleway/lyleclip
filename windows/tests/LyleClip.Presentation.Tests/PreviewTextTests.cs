using System.Globalization;
using System.Text;

namespace LyleClip.Presentation.Tests;

public sealed class PreviewTextTests
{
    private const int Limit = PreviewText.ParagraphLimit;

    private static string[] Lines(PreviewText text) => [.. text.Select(paragraph => paragraph.Text)];

    /// <summary>各段落拼起来:与原文相比只少了换行符。</summary>
    private static string Rejoined(PreviewText text) => string.Concat(Lines(text));

    private static string WithoutBreaks(string text) =>
        string.Concat(text.Where(character => character is not ('\n' or '\r' or '\u2028' or '\u2029' or '\u0085')));

    /// <summary>不含换行的文本里,第 <paramref name="offset"/> 个字符所在的词。</summary>
    private static SyntaxToken TokenAt(PreviewText text, int offset)
    {
        foreach (var paragraph in text)
        {
            foreach (var token in paragraph.Tokens)
            {
                if (offset < token.Text.Length) return token;
                offset -= token.Text.Length;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(offset));
    }

    // MARK: - 分段

    [Fact]
    public void EachLineIsAParagraphAndBlankLinesAreKept() =>
        Assert.Equal(["a", "b", "", "c"], Lines(new PreviewText("a\nb\n\nc", PreviewStyle.Prose)));

    [Fact]
    public void EveryKindOfLineBreakStartsANewParagraph() =>
        Assert.Equal(["a", "b", "c", "d", "e", "f"], Lines(new PreviewText("a\r\nb\rc\u2028d\u2029e\u0085f", PreviewStyle.Prose)));

    [Fact]
    public void ACrlfIsOneBreakNotTwo() => Assert.Equal(["a", "b"], Lines(new PreviewText("a\r\nb", PreviewStyle.Prose)));

    [Fact]
    public void ATrailingBreakLeavesAnEmptyLastParagraph() => Assert.Equal(["a", ""], Lines(new PreviewText("a\n", PreviewStyle.Prose)));

    [Fact]
    public void EmptyTextIsOneEmptyParagraph()
    {
        var text = new PreviewText("", PreviewStyle.Prose);
        var paragraph = Assert.Single(text);
        Assert.Equal("", paragraph.Text);
        Assert.Equal([new SyntaxToken(TokenKind.Plain, "")], paragraph.Tokens);
    }

    [Fact]
    public void LinesWithinTheLimitAreLeftAlone()
    {
        foreach (var line in new[] { "短文本", new string('z', Limit), new string('z', Limit - 1) })
        {
            Assert.Equal([line], Lines(new PreviewText(line, PreviewStyle.Prose)));
        }
    }

    [Fact]
    public void ALongLineIsSplitWithoutLosingText()
    {
        var line = new string('z', 2 * Limit + 1);
        var text = new PreviewText(line, PreviewStyle.Prose);

        Assert.Equal(3, text.Count);
        Assert.All(text, paragraph => Assert.InRange(paragraph.Text.Length, 1, Limit));
        Assert.Equal(line, Rejoined(text));
    }

    [Fact]
    public void SplittingNeverCutsACharacterInHalf()
    {
        // 表情是两个 UTF-16 单元、"é" 与 emoji 序列是基字符加后续字符:让它们正好跨在断点上
        var family = "👨\u200D👩\u200D👧";
        foreach (var straddler in new[] { "😀", "e\u0301", family, "\U0001F44D\U0001F3FD" })
        {
            var line = new string('a', Limit - 1) + straddler + new string('b', 3 * Limit);
            var text = new PreviewText(line, PreviewStyle.Prose);

            Assert.Equal(line, Rejoined(text));
            Assert.Contains(text, paragraph => paragraph.Text.Contains(straddler, StringComparison.Ordinal));
            foreach (var paragraph in text)
            {
                Assert.False(char.IsLowSurrogate(paragraph.Text[0]), "段落以代理对的后半开头");
                Assert.False(char.IsHighSurrogate(paragraph.Text[^1]), "段落以代理对的前半结尾");
            }
        }
    }

    [Fact]
    public void LinesAfterALongOneAreSplitIndependently()
    {
        var text = new PreviewText(new string('a', Limit + 5) + "\r\n" + new string('é', Limit + 5) + "\n\n" + new string('x', 2 * Limit), PreviewStyle.Prose);

        Assert.Equal(new string('a', Limit + 5) + new string('é', Limit + 5) + new string('x', 2 * Limit), Rejoined(text));
        Assert.Contains(text, paragraph => paragraph.Text.Length == 0);
    }

    [Fact]
    public void AnEndlessRunOfCombiningMarksStillMakesProgress()
    {
        var line = "a" + new string('\u0301', 3 * Limit);
        var text = new PreviewText(line, PreviewStyle.Prose);

        Assert.Equal(line, Rejoined(text));
        // 无处可退时在窗口边界断开,而不是切出成千上万个单字符段落
        Assert.InRange(text.Count, 1, 6);
    }

    // MARK: - 着色

    [Fact]
    public void ProseIsOnePlainRun()
    {
        var paragraph = new PreviewText("let x = 1", PreviewStyle.Prose)[0];
        Assert.Equal([new SyntaxToken(TokenKind.Plain, "let x = 1")], paragraph.Tokens);
    }

    [Fact]
    public void CodeIsColouredByKind()
    {
        var paragraph = new PreviewText("let x = \"hi\"", PreviewStyle.Code)[0];

        Assert.Equal(
            [
                new SyntaxToken(TokenKind.Keyword, "let"),
                new SyntaxToken(TokenKind.Plain, " x = "),
                new SyntaxToken(TokenKind.String, "\"hi\""),
            ],
            paragraph.Tokens);
    }

    [Fact]
    public void AColourCarriesAcrossLineBreaks()
    {
        var text = new PreviewText("/* a\nb */ x", PreviewStyle.Code);

        Assert.Equal([new SyntaxToken(TokenKind.Comment, "/* a")], text[0].Tokens);
        Assert.Equal([new SyntaxToken(TokenKind.Comment, "b */"), new SyntaxToken(TokenKind.Plain, " x")], text[1].Tokens);
    }

    [Fact]
    public void CodeBeyondTheHighlightLimitStaysPlain()
    {
        var text = new PreviewText(string.Concat(Enumerable.Repeat("let ", PreviewText.HighlightLimit / 4 + 10)), PreviewStyle.Code);

        Assert.Equal(TokenKind.Keyword, TokenAt(text, 0).Kind);
        Assert.Equal(TokenKind.Plain, TokenAt(text, PreviewText.HighlightLimit + 4).Kind);
    }

    [Fact]
    public void AParagraphStraddlingTheLimitIsColouredUpToItAndPlainAfter()
    {
        // 限额恰好落在一个段落中间:前半着色,后半不着色,文字一个不少
        var text = new PreviewText(string.Concat(Enumerable.Repeat("let ", PreviewText.HighlightLimit / 4 + 10)), PreviewStyle.Code);
        var straddling = text.First(paragraph => paragraph.Tokens.Any(token => token.Kind != TokenKind.Plain) && paragraph.Tokens[^1].Kind == TokenKind.Plain && paragraph.Tokens.Count > 1 && paragraph.Tokens[^1].Text.Length > 4);

        Assert.Equal(straddling.Text, string.Concat(straddling.Tokens.Select(token => token.Text)));
    }

    [Theory]
    [InlineData(PreviewStyle.Prose)]
    [InlineData(PreviewStyle.Code)]
    public void EveryCharacterIsKeptIncludingBeyondTheHighlightLimit(PreviewStyle style)
    {
        var builder = new StringBuilder();
        for (var index = 0; builder.Length < PreviewText.HighlightLimit * 2 + 7; index++)
        {
            builder.Append(CultureInfo.InvariantCulture, $"    let value{index} = compute(input{index % 7}, scale: {index}) // note\n");
        }
        var text = new PreviewText(builder.ToString(), style);

        Assert.Equal(WithoutBreaks(builder.ToString()), Rejoined(text));
        Assert.All(text, paragraph => Assert.Equal(paragraph.Text, string.Concat(paragraph.Tokens.Select(token => token.Text))));
    }

    // MARK: - 规模

    [Fact]
    public void TheLargestTextOpensQuicklyAndParagraphsAreMadeOnDemand()
    {
        var shortLines = string.Concat(Enumerable.Range(0, 300_000).Select(index => $"line {index}\n"))[..2_000_000];
        var minified = string.Concat(Enumerable.Range(0, 200_000).Select(index => $",\"k{index}\":\"v{index}\""))[..2_000_000];
        _ = new PreviewText("warm up", PreviewStyle.Code);

        PreviewText? lines = null;
        PreviewText? oneLine = null;
        var linesSeconds = CpuTime.Of(() => lines = new PreviewText(shortLines, PreviewStyle.Code));
        var oneLineSeconds = CpuTime.Of(() => oneLine = new PreviewText(minified, PreviewStyle.Code));
        var firstScreen = CpuTime.Of(() =>
        {
            for (var index = 0; index < 40; index++)
            {
                _ = lines![index];
                _ = oneLine![index];
            }
        });

        TestContext.Current.SendDiagnosticMessage(FormattableString.Invariant(
            $"PREVIEW 2MB lines: open={linesSeconds * 1000:F0}ms ({lines!.Count} paragraphs), one line: open={oneLineSeconds * 1000:F0}ms ({oneLine!.Count} paragraphs), first screen={firstScreen * 1000:F1}ms"));
        // 实测在几十到一两百毫秒;留出一个数量级的余量,只拦截退回整段处理(数秒以上)的情形
        Assert.True(linesSeconds < 2, $"{linesSeconds:F2}s");
        Assert.True(oneLineSeconds < 2, $"{oneLineSeconds:F2}s");
        Assert.True(firstScreen < 0.2, $"{firstScreen:F3}s");
    }
}
