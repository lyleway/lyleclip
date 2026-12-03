import Foundation
import Testing

@Suite struct LocalizationTests {
    private static let projectRoot = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent()

    private static func translations() throws -> [String: String] {
        let url = projectRoot.appendingPathComponent("Resources/zh-Hans.lproj/Localizable.strings")
        return try #require(NSDictionary(contentsOf: url) as? [String: String])
    }

    /// 格式占位符(%lld、%@ 等)按出现顺序排列;%% 是字面百分号,不算占位符。
    private static func placeholders(in text: String) -> [String] {
        let pattern = #/%(?:\d+\$)?(?:lld|ld|d|@|f)/#
        return text.matches(of: pattern).map { String($0.output) }
    }

    @Test func translationsKeepTheFormatPlaceholdersOfTheirKeys() throws {
        let mismatched = try Self.translations().filter { key, value in
            Self.placeholders(in: key) != Self.placeholders(in: value)
        }
        #expect(mismatched.isEmpty, "占位符与原文不一致:\(mismatched.keys.sorted())")
    }

    @Test func noTranslationIsEmpty() throws {
        let empty = try Self.translations().filter { $0.value.trimmingCharacters(in: .whitespaces).isEmpty }
        #expect(empty.isEmpty, "空译文:\(empty.keys.sorted())")
    }

    /// 界面层(UI 与 App)的源码:面向用户的文案只会出现在这里。
    private static func interfaceSources() throws -> [String] {
        try ["Sources/UI", "Sources/App"].flatMap { directory in
            try FileManager.default
                .contentsOfDirectory(at: projectRoot.appendingPathComponent(directory), includingPropertiesForKeys: nil)
                .filter { $0.pathExtension == "swift" }
                .map { try String(contentsOf: $0, encoding: .utf8) }
        }
    }

    /// 源码字面量里的插值 `\(…)`(括号可以嵌套)换成 `%`,与译文键里同样归一化后的占位符逐条比较。
    /// 占位符的具体类型(字符串还是数字)不参与比较。
    private static func shape(ofSourceLiteral literal: String) -> String {
        var result = ""
        var index = literal.startIndex
        while index < literal.endIndex {
            guard literal[index...].hasPrefix("\\(") else {
                result.append(literal[index])
                index = literal.index(after: index)
                continue
            }
            var depth = 0
            // 跳过反斜杠,从插值的左括号开始计数
            index = literal.index(after: index)
            repeat {
                switch literal[index] {
                case "(": depth += 1
                case ")": depth -= 1
                default: break
                }
                index = literal.index(after: index)
            } while index < literal.endIndex && depth > 0
            result.append("%")
        }
        return result
    }

    /// 界面源码里匹配 `pattern`(第一个捕获组是字面量)而没有中文译文的文案。
    private static func untranslated(literalsMatching pattern: Regex<(Substring, Substring)>) throws -> [String] {
        let formatSpecifier = #/%(?:\d+\$)?(?:lld|ld|d|@|f)/#
        let table = Set(try translations().keys.map { $0.replacing(formatSpecifier, with: "%") })
        let missing = Set(try interfaceSources()
            .flatMap { $0.matches(of: pattern).map { shape(ofSourceLiteral: String($0.output.1)) } }
            .filter { $0.contains(where: \.isLetter) && !table.contains($0) })
        return missing.sorted()
    }

    /// 界面里写死的文案(含带插值的)都必须有中文译文,否则中文界面里会混进英文。
    /// 不需要翻译的技术标记用 `Text(verbatim:)`,不在检查范围内。
    @Test func everyInterfaceLiteralIsTranslated() throws {
        let pattern = #/\b(?:Text|Button|Toggle|Label|Menu|Section|Picker|TextField|LabeledContent)\("((?:[^"\\]|\\.)*)"/#
        let missing = try Self.untranslated(literalsMatching: pattern)
        #expect(missing.isEmpty, "缺少中文译文:\(missing)")
    }

    /// 对话框、菜单与窗口标题用 `String(localized:)`,不在上面的检查范围内。
    @Test func everyLocalizedStringCallIsTranslated() throws {
        let pattern = #/String\(\s*localized:\s*"((?:[^"\\]|\\.)*)"/#
        let missing = try Self.untranslated(literalsMatching: pattern)
        #expect(missing.isEmpty, "缺少中文译文:\(missing)")
    }
}
