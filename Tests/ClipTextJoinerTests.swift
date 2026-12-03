import Testing

@Suite struct ClipTextJoinerTests {
    @Test func plainModesPutEachItemOnItsOwnLine() {
        #expect(ClipTextJoiner.join(["a", "b", "c"], mode: .plainText) == "a\nb\nc")
        #expect(ClipTextJoiner.join(["a", "b"], mode: .original) == "a\nb")
        #expect(ClipTextJoiner.join(["only"], mode: .plainText) == "only")
    }

    @Test func listModesPrefixEveryItem() {
        #expect(ClipTextJoiner.join(["a", "b"], mode: .list(.dash)) == "- a\n- b")
        #expect(ClipTextJoiner.join(["a", "b"], mode: .list(.star)) == "* a\n* b")
        #expect(ClipTextJoiner.join(["a", "b"], mode: .list(.numbered)) == "1. a\n2. b")
        #expect(ClipTextJoiner.join(["solo"], mode: .list(.dash)) == "- solo")
    }

    @Test func continuationLinesAlignUnderTheirOwnItem() {
        #expect(ClipTextJoiner.join(["l1\nl2", "x"], mode: .list(.numbered)) == "1. l1\n   l2\n2. x")
        #expect(ClipTextJoiner.join(["l1\nl2"], mode: .list(.dash)) == "- l1\n  l2")
    }

    @Test func blankLinesInsideAnItemStayBlank() {
        #expect(ClipTextJoiner.join(["a\n\nb"], mode: .list(.dash)) == "- a\n\n  b")
    }

    @Test func numberingGrowsPastNineWithMatchingIndent() {
        var texts = (1...10).map { "item\($0)" }
        texts.append("x\ny")
        let joined = ClipTextJoiner.join(texts, mode: .list(.numbered))
        #expect(joined.contains("\n10. item10\n"))
        #expect(joined.hasSuffix("11. x\n    y"))
    }

    @Test func emptyInputProducesEmptyText() {
        #expect(ClipTextJoiner.join([], mode: .list(.dash)).isEmpty)
        #expect(ClipTextJoiner.join([], mode: .plainText).isEmpty)
    }
}
