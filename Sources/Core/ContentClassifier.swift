import Foundation

/// 把纯文本判定为 颜色 / 链接 / 代码 / 普通文本。
/// 采用逐行打分的启发式而不是语言解析:剪贴板里的代码片段往往不完整,无法被真正的解析器接受。
enum ContentClassifier {
    static func classify(_ text: String) -> ClipKind {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if ColorParser.parse(trimmed) != nil { return .color }
        if isLink(trimmed) { return .link }
        if looksLikeCode(trimmed) { return .code }
        return .text
    }

    static func isLink(_ text: String) -> Bool {
        guard !text.isEmpty, !text.contains(where: \.isWhitespace),
              let components = URLComponents(string: text),
              let scheme = components.scheme?.lowercased(),
              linkSchemes.contains(scheme) else { return false }
        return scheme == "mailto" || !(components.host ?? "").isEmpty
    }

    static func looksLikeCode(_ text: String) -> Bool {
        if isJSONContainer(text) { return true }
        let lines = text.split(whereSeparator: \.isNewline).prefix(Self.maxScoredLines)
        guard !lines.isEmpty else { return false }
        let total = lines.reduce(0) { $0 + score(of: $1.trimmingCharacters(in: .whitespaces)) }
        // 平均每行至少 1.5 分:自然语言偶尔命中一个关键字不会过线
        return total >= 3 && Double(total) / Double(lines.count) >= 1.5
    }

    // MARK: - Private

    private static let maxScoredLines = 60
    /// 判定只依赖行首特征。限定每行参与正则的长度,使分类耗时与文本总长无关:
    /// 采集在主线程上执行,长度相关的退化会直接冻结整个应用。
    private static let maxScoredLineLength = 256
    private static let linkSchemes: Set<String> = ["http", "https", "ftp", "ftps", "ssh", "mailto"]

    private static func isJSONContainer(_ text: String) -> Bool {
        guard let first = text.first, first == "{" || first == "[", text.count >= 2,
              let data = text.data(using: .utf8) else { return false }
        return (try? JSONSerialization.jsonObject(with: data)) != nil
    }

    private static let keywordLine = try! NSRegularExpression(pattern: [
        #"import\s+[\w.{}*,\s]+(\s+from\s+['"].+['"])?;?"#,
        #"from\s+[\w.]+\s+import\s+.+"#,
        #"(def|func|fn|function|class|struct|enum|interface|protocol|extension|impl)\s+\w+.*"#,
        #"(const|let|var|val)\s+\w+\s*(:[^=]+)?=.*"#,
        #"#(include|define|import|pragma)\s+.+"#,
        #"package\s+[\w.]+;?"#,
        #"(public|private|protected|static|final|override|async)\s+\w+.*"#,
        #"(if|for|while|switch|guard)\s*\(.*"#,
        #"else\s*\{"#,
        #"return\b.*;"#,
        #"(SELECT|INSERT|UPDATE|DELETE|CREATE)\s+.+"#,
    ].map { "^(?:\($0))$" }.joined(separator: "|"), options: [.caseInsensitive])

    private static let htmlTagLine = try! NSRegularExpression(pattern: #"^</?[a-zA-Z][\w-]*(\s[^>]*)?/?>"#)
    private static let operatorToken = try! NSRegularExpression(pattern: #"=>|->|::|===|!==|==|!=|&&|\|\||\+=|-="#)
    // (?<!\w) 让匹配只从单词起点开始:否则 \w+ 会在长单词内部的每个位置重新扫一遍,耗时随单词长度平方增长。
    private static let callExpression = try! NSRegularExpression(pattern: #"(?<!\w)\w+\(.*\)"#)

    private static func score(of line: String) -> Int {
        guard !line.isEmpty else { return 0 }
        let head = String(line.prefix(maxScoredLineLength))
        let range = NSRange(head.startIndex..., in: head)
        var score = 0
        if keywordLine.firstMatch(in: head, range: range) != nil { score += 1 }
        if htmlTagLine.firstMatch(in: head, range: range) != nil { score += 2 }
        if [ "{", "}", ";", "):", "};", ");" ].contains(where: line.hasSuffix) { score += 2 }
        if operatorToken.firstMatch(in: head, range: range) != nil { score += 1 }
        if callExpression.firstMatch(in: head, range: range) != nil { score += 1 }
        if line.hasPrefix("//") || line.hasPrefix("/*") || line.hasPrefix("*/") || line.hasPrefix("#!") { score += 1 }
        return score
    }
}
