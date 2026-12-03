import Testing

@Suite struct SyntaxHighlighterTests {
    private func kinds(_ code: String) -> [(SyntaxHighlighter.TokenKind, String)] {
        SyntaxHighlighter.tokenize(code)
            .filter { $0.kind != .plain }
            .map { ($0.kind, String($0.text)) }
    }

    @Test func coloursPythonDeclarationAndString() {
        let tokens = kinds("def hello_world():\n    print(\"Hello, World!\")")
        #expect(tokens.map(\.0) == [.keyword, .type, .string])
        #expect(tokens.map(\.1) == ["def", "hello_world", "\"Hello, World!\""])
    }

    @Test func coloursSwiftAttributesTypesAndComments() {
        let tokens = kinds("@IBOutlet weak var label: UILabel! // note")
        #expect(tokens.map(\.1) == ["@IBOutlet", "weak", "var", "UILabel", "// note"])
        #expect(tokens.map(\.0) == [.keyword, .keyword, .keyword, .type, .comment])
    }

    @Test func apostropheDoesNotSwallowFollowingLines() {
        let tokens = kinds("don't stop\nlet x = 1")
        #expect(tokens.contains { $0.0 == .keyword && $0.1 == "let" })
        #expect(tokens.contains { $0.0 == .number && $0.1 == "1" })
    }

    @Test func blockCommentsAndHashComments() {
        #expect(kinds("/* a\nb */ x").first?.1 == "/* a\nb */")
        #expect(kinds("# python comment\ny = 2").first?.0 == .comment)
        #expect(kinds("#include <stdio.h>").first?.0 == .keyword)
    }

    @Test func terminatesOnUnusualCharacters() {
        // ² 与 ½ 满足 isNumber 但不是十六进制数字,曾是潜在的死循环输入
        #expect(!SyntaxHighlighter.tokenize("x² + ½ = ٣").isEmpty)
        #expect(SyntaxHighlighter.tokenize("").isEmpty)
        #expect(!SyntaxHighlighter.tokenize("\"unterminated").isEmpty)
    }

    @Test func tokensCoverTheWholeInputWithoutGaps() {
        let code = "func f(_ a: Int) -> String { return \"x\\(a)\" } // end\n/* c */ 0x1F 3.14"
        #expect(SyntaxHighlighter.tokenize(code).map { String($0.text) }.joined() == code)
    }
}
