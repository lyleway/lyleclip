import Foundation
import Testing

/// interop/ 下的向量由本实现生成,Windows 版以同一份文件证明自己与 macOS 版逐字节一致。
/// 这里反过来保证:提交的向量与当前代码的行为一致,实现一变就必须重新生成并让另一端同步。
@Suite struct InteropVectorTests {
    private struct ContentVectors: Decodable {
        struct Classification: Decodable { let text: String; let kind: String }
        struct Link: Decodable { let text: String; let isLink: Bool }
        struct Hash: Decodable { let kind: String; let content: String; let hash: String }
        struct Color: Decodable { let text: String; let rgba: [Double]? }
        let classification: [Classification]
        let link: [Link]
        let hash: [Hash]
        let color: [Color]
    }

    private struct RulesVector: Decodable {
        let name: String
        let json: String
    }

    private static let directory = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent().appendingPathComponent("interop")

    private static func load<Value: Decodable>(_ file: String, as type: Value.Type = Value.self) throws -> Value {
        try JSONDecoder().decode(Value.self, from: Data(contentsOf: directory.appendingPathComponent(file)))
    }

    @Test func classificationVectorsMatch() throws {
        let vectors = try Self.load("content-vectors.json", as: ContentVectors.self).classification
        #expect(!vectors.isEmpty)
        for vector in vectors {
            #expect(ContentClassifier.classify(vector.text).rawValue == vector.kind, "\(vector.text.debugDescription)")
        }
    }

    @Test func linkVectorsMatch() throws {
        let vectors = try Self.load("content-vectors.json", as: ContentVectors.self).link
        #expect(!vectors.isEmpty)
        for vector in vectors {
            #expect(ContentClassifier.isLink(vector.text) == vector.isLink, "\(vector.text.debugDescription)")
        }
    }

    @Test func hashVectorsMatch() throws {
        let vectors = try Self.load("content-vectors.json", as: ContentVectors.self).hash
        #expect(!vectors.isEmpty)
        for vector in vectors {
            let kind = try #require(ClipKind(rawValue: vector.kind))
            #expect(ClipBuilder.hash(kind: kind, content: vector.content) == vector.hash, "\(vector.content.debugDescription)")
        }
    }

    @Test func colorVectorsMatch() throws {
        let vectors = try Self.load("content-vectors.json", as: ContentVectors.self).color
        #expect(!vectors.isEmpty)
        for vector in vectors {
            let parsed = ColorParser.parse(vector.text).map { [$0.red, $0.green, $0.blue, $0.alpha] }
            #expect(parsed == vector.rgba, "\(vector.text.debugDescription)")
        }
    }

    /// 向量里的规则 JSON 解码后再编码必须原样不变:既证明向量没被手改过,也证明两端的转义规则一致。
    @Test func smartListRuleVectorsAreEncoderFixedPoints() throws {
        let vectors = try Self.load("smart-list-rules.json", as: [RulesVector].self)
        #expect(!vectors.isEmpty)
        let encoder = JSONEncoder()
        encoder.outputFormatting = .sortedKeys
        for vector in vectors {
            let rules = try JSONDecoder().decode(SmartListRules.self, from: Data(vector.json.utf8))
            #expect(String(decoding: try encoder.encode(rules), as: UTF8.self) == vector.json, "\(vector.name)")
        }
    }
}
