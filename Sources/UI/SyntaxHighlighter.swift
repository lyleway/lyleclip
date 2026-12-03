import SwiftUI

/// 轻量代码着色:单遍扫描,覆盖主流 C 系 / Python / Shell / JSON / HTML 的共性语法。
/// 不识别具体语言——剪贴板里的片段通常不完整,通用词法比精确语法更可靠。
enum SyntaxHighlighter {
    enum TokenKind {
        case plain, keyword, type, string, comment, number
    }

    struct Token: Equatable {
        var kind: TokenKind
        var text: Substring
    }

    static let palette: [TokenKind: Color] = [
        .plain: Color(white: 0.92),
        .keyword: Color(red: 0.25, green: 0.66, blue: 0.96),
        .type: Color(red: 1.00, green: 0.33, blue: 0.40),
        .string: Color(red: 0.20, green: 0.78, blue: 0.50),
        .comment: Color(white: 0.52),
        .number: Color(red: 0.95, green: 0.65, blue: 0.25),
    ]

    static func highlight(_ code: String) -> AttributedString {
        var result = AttributedString()
        for token in tokenize(code) {
            var piece = AttributedString(String(token.text))
            piece.foregroundColor = palette[token.kind]
            result.append(piece)
        }
        return result
    }

    static func tokenize(_ code: String) -> [Token] {
        var tokens: [Token] = []
        var index = code.startIndex

        func emit(_ kind: TokenKind, to end: String.Index) {
            let text = code[index..<end]
            // 合并相邻同类 token,减少富文本分段数量
            if let last = tokens.last, last.kind == kind, last.text.endIndex == text.startIndex {
                tokens[tokens.count - 1].text = code[last.text.startIndex..<end]
            } else {
                tokens.append(Token(kind: kind, text: text))
            }
            index = end
        }

        var expectsDeclarationName = false
        while index < code.endIndex {
            let character = code[index]
            if let end = commentEnd(in: code, at: index) {
                emit(.comment, to: end)
            } else if character == "\"" || character == "'" || character == "`" {
                emit(.string, to: stringEnd(in: code, at: index, quote: character))
            } else if character.isNumber && !precededByIdentifier(code, index) {
                emit(.number, to: runEnd(in: code, from: code.index(after: index)) { $0.isHexDigit || $0 == "." || $0 == "x" || $0 == "_" })
            } else if character.isLetter || character == "_" || character == "@" || character == "#" {
                let end = runEnd(in: code, from: code.index(after: index)) { $0.isLetter || $0.isNumber || $0 == "_" }
                let word = String(code[index..<end])
                let kind = classify(word, declaration: expectsDeclarationName)
                expectsDeclarationName = kind == .keyword && declarationKeywords.contains(word)
                emit(kind, to: end)
            } else {
                if !character.isWhitespace { expectsDeclarationName = false }
                emit(.plain, to: code.index(after: index))
            }
        }
        return tokens
    }

    // MARK: - Private

    private static let declarationKeywords: Set<String> = ["func", "def", "function", "fn", "class", "struct", "enum", "protocol", "interface", "trait", "impl"]

    /// 各语言关键字的并集;用空白分隔的字符串构造,避免 Set 字面量出现重复元素时运行期崩溃。
    private static let keywords = Set(
        """
        import from as def class struct enum protocol extension func fn function let var const val if else elif
        for while do switch case default break continue return guard where in is not and or try catch except
        finally throw throws raise async await public private protected internal static final override init self
        this super nil null None true false True False new delete typealias interface implements extends package
        use mod pub impl trait match loop mut lambda yield with pass global assert export void weak unowned lazy
        some any SELECT FROM WHERE INSERT UPDATE DELETE CREATE TABLE INTO VALUES JOIN ORDER BY GROUP LIMIT AND OR
        NOT NULL select insert update
        """.split(whereSeparator: \.isWhitespace).map(String.init)
    )

    private static func classify(_ word: String, declaration: Bool) -> TokenKind {
        if word.hasPrefix("@") || word.hasPrefix("#") { return word.count > 1 ? .keyword : .plain }
        if keywords.contains(word) { return .keyword }
        if declaration { return .type }
        if let first = word.first, first.isUppercase, word.count > 1, word.contains(where: \.isLowercase) { return .type }
        return .plain
    }

    /// 行注释(`//`、行首 `# `)与块注释;命中返回注释结束位置。
    private static func commentEnd(in code: String, at index: String.Index) -> String.Index? {
        let rest = code[index...]
        if rest.hasPrefix("//") || ((rest.hasPrefix("# ") || rest.hasPrefix("#!")) && isLineStart(code, index)) {
            return code[index...].firstIndex(where: \.isNewline) ?? code.endIndex
        }
        if rest.hasPrefix("/*") {
            let searchStart = code.index(index, offsetBy: 2)
            return code[searchStart...].range(of: "*/")?.upperBound ?? code.endIndex
        }
        return nil
    }

    private static func isLineStart(_ code: String, _ index: String.Index) -> Bool {
        var cursor = index
        while cursor > code.startIndex {
            cursor = code.index(before: cursor)
            if code[cursor].isNewline { return true }
            if !code[cursor].isWhitespace { return false }
        }
        return true
    }

    private static func stringEnd(in code: String, at index: String.Index, quote: Character) -> String.Index {
        var cursor = code.index(after: index)
        while cursor < code.endIndex {
            let character = code[cursor]
            if character == "\\" {
                cursor = code.index(cursor, offsetBy: 2, limitedBy: code.endIndex) ?? code.endIndex
                continue
            }
            if character == quote { return code.index(after: cursor) }
            // 普通引号字符串不跨行,避免撇号(如 don't)吞掉后面所有内容
            if character.isNewline && quote != "`" { return cursor }
            cursor = code.index(after: cursor)
        }
        return code.endIndex
    }

    private static func precededByIdentifier(_ code: String, _ index: String.Index) -> Bool {
        guard index > code.startIndex else { return false }
        let previous = code[code.index(before: index)]
        return previous.isLetter || previous == "_"
    }

    private static func runEnd(in code: String, from start: String.Index, while predicate: (Character) -> Bool) -> String.Index {
        var cursor = start
        while cursor < code.endIndex, predicate(code[cursor]) { cursor = code.index(after: cursor) }
        return cursor
    }
}
