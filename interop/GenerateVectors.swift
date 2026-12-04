import Foundation

/// 生成 macOS 与 Windows 两端共用的互通向量。输出一律来自 macOS 版的真实实现,
/// 另一端的测试据此证明自己与它逐字节一致。用法见 interop/generate-vectors.sh。
@main
struct GenerateVectors {
    struct ContentVectors: Codable {
        struct Classification: Codable { var text: String; var kind: String }
        struct Link: Codable { var text: String; var isLink: Bool }
        struct Hash: Codable { var kind: String; var content: String; var hash: String }
        struct Color: Codable { var text: String; var rgba: [Double]? }
        var classification: [Classification]
        var link: [Link]
        var hash: [Hash]
        var color: [Color]
    }

    struct RulesVector: Codable {
        var name: String
        var json: String
    }

    static func main() throws {
        let arguments = CommandLine.arguments
        guard arguments.count == 4 else {
            FileHandle.standardError.write(Data("usage: GenerateVectors <content-input.json> <content-output.json> <rules-output.json>\n".utf8))
            exit(2)
        }
        let input = try JSONDecoder().decode(ContentVectors.self, from: Data(contentsOf: URL(fileURLWithPath: arguments[1])))
        try write(contentVectors(from: input), to: arguments[2])
        try write(smartListRuleVectors(), to: arguments[3])
    }

    private static func contentVectors(from input: ContentVectors) -> ContentVectors {
        ContentVectors(
            classification: input.classification.map { .init(text: $0.text, kind: ContentClassifier.classify($0.text).rawValue) },
            link: input.link.map { .init(text: $0.text, isLink: ContentClassifier.isLink($0.text)) },
            hash: input.hash.map { vector in
                let kind = ClipKind(rawValue: vector.kind)!
                return .init(kind: vector.kind, content: vector.content, hash: ClipBuilder.hash(kind: kind, content: vector.content))
            },
            color: input.color.map { vector in
                let parsed = ColorParser.parse(vector.text)
                return .init(text: vector.text, rgba: parsed.map { [$0.red, $0.green, $0.blue, $0.alpha] })
            }
        )
    }

    private static func smartListRuleVectors() throws -> [RulesVector] {
        let encoder = JSONEncoder()
        encoder.outputFormatting = .sortedKeys
        let cases: [(String, SmartListRules)] = [
            ("empty", SmartListRules()),
            ("all-conditions", SmartListRules(match: .all, conditions: [
                .creationDate(.today), .creationDate(.yesterday), .creationDate(.last7Days), .creationDate(.last30Days),
                .sourceApp(bundleID: "com.apple.Safari"), .contentType(.link), .contentType(.image),
                .textContains("invoice"), .fileExtension("pdf"),
            ])),
            ("any-match", SmartListRules(match: .any, conditions: [
                .contentType(.code), .contentType(.color), .contentType(.file), .contentType(.text),
            ])),
            ("slashes-and-quotes", SmartListRules(conditions: [
                .textContains("https://example.com/a?b=\"c\""), .fileExtension("a\\b"),
            ])),
            ("unicode", SmartListRules(conditions: [
                .textContains("中文 émoji 😀 e\u{301}"), .sourceApp(bundleID: "应用.exe"),
            ])),
            ("control-characters", SmartListRules(conditions: [
                .textContains("tab\tnl\ncr\rbs\u{8}ff\u{c}ctl\u{1}\u{1f}del\u{7f}nul\u{0}x"),
            ])),
            ("line-separators", SmartListRules(conditions: [
                .textContains("\u{2028}\u{2029}<>&'"),
            ])),
        ]
        return try cases.map { RulesVector(name: $0.0, json: String(decoding: try encoder.encode($0.1), as: UTF8.self)) }
    }

    private static func write<Value: Encodable>(_ value: Value, to path: String) throws {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
        try encoder.encode(value).write(to: URL(fileURLWithPath: path))
    }
}
