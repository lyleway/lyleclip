using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

public class ClipTextJoinerTests
{
    [Fact]
    public void PlainModesPutEachItemOnItsOwnLine()
    {
        Assert.Equal("a\nb\nc", ClipTextJoiner.Join(["a", "b", "c"], PasteMode.PlainText));
        Assert.Equal("a\nb", ClipTextJoiner.Join(["a", "b"], PasteMode.Original));
        Assert.Equal("only", ClipTextJoiner.Join(["only"], PasteMode.PlainText));
    }

    [Fact]
    public void ListModesPrefixEveryItem()
    {
        Assert.Equal("- a\n- b", ClipTextJoiner.Join(["a", "b"], PasteMode.List(ListMarker.Dash)));
        Assert.Equal("* a\n* b", ClipTextJoiner.Join(["a", "b"], PasteMode.List(ListMarker.Star)));
        Assert.Equal("1. a\n2. b", ClipTextJoiner.Join(["a", "b"], PasteMode.List(ListMarker.Numbered)));
        Assert.Equal("- solo", ClipTextJoiner.Join(["solo"], PasteMode.List(ListMarker.Dash)));
    }

    [Fact]
    public void ContinuationLinesAlignUnderTheirOwnItem()
    {
        Assert.Equal("1. l1\n   l2\n2. x", ClipTextJoiner.Join(["l1\nl2", "x"], PasteMode.List(ListMarker.Numbered)));
        Assert.Equal("- l1\n  l2", ClipTextJoiner.Join(["l1\nl2"], PasteMode.List(ListMarker.Dash)));
    }

    [Fact]
    public void BlankLinesInsideAnItemStayBlank() =>
        Assert.Equal("- a\n\n  b", ClipTextJoiner.Join(["a\n\nb"], PasteMode.List(ListMarker.Dash)));

    [Fact]
    public void NumberingGrowsPastNineWithMatchingIndent()
    {
        var texts = Enumerable.Range(1, 10).Select(index => $"item{index}").Append("x\ny").ToList();
        var joined = ClipTextJoiner.Join(texts, PasteMode.List(ListMarker.Numbered));
        Assert.Contains("\n10. item10\n", joined, StringComparison.Ordinal);
        Assert.EndsWith("11. x\n    y", joined, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyInputProducesEmptyText()
    {
        Assert.Empty(ClipTextJoiner.Join([], PasteMode.List(ListMarker.Dash)));
        Assert.Empty(ClipTextJoiner.Join([], PasteMode.PlainText));
    }
}
