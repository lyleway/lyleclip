import Foundation

/// 生成 macOS 与 Windows 两端共用的互通夹具。输出一律来自 macOS 版的真实实现,
/// 另一端的测试据此证明自己与它逐字节一致。用法见 interop/generate-fixtures.sh。
@main
struct GenerateInterop {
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

    @MainActor
    static func main() async throws {
        guard CommandLine.arguments.count == 2 else {
            FileHandle.standardError.write(Data("usage: GenerateInterop <interop-directory>\n".utf8))
            exit(2)
        }
        let directory = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
        let contentFile = directory.appendingPathComponent("content-vectors.json")
        let input = try JSONDecoder().decode(ContentVectors.self, from: Data(contentsOf: contentFile))
        try write(contentVectors(from: input), to: contentFile)
        try write(smartListRuleVectors(), to: directory.appendingPathComponent("smart-list-rules.json"))
        try await writeBackup(to: directory.appendingPathComponent("macos-backup.lyleclip"))
    }

    // MARK: - 向量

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

    private static func write<Value: Encodable>(_ value: Value, to url: URL) throws {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
        try encoder.encode(value).write(to: url)
    }

    // MARK: - 备份

    /// 一份由 macOS 版真实导出的备份:每种内容、标题、识别出的文字、图片、手动排列的列表与带规则的智能列表。
    /// 两端测试对它的预期写在各自的 InteropBackupTests 里,改动这里的数据时要一起改。
    @MainActor
    private static func writeBackup(to destination: URL) async throws {
        let work = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-interop-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: work, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: work) }
        let store = try ClipStore(databasePath: ":memory:", imagesDirectory: work.appendingPathComponent("Images", isDirectory: true))
        let base = Date(timeIntervalSince1970: 1_700_000_000)
        let policy = ExclusionPolicy(rules: ExclusionRules())

        func text(_ content: String, source: String, name: String, at offset: TimeInterval) throws -> Int64 {
            var draft = ClipBuilder.draft(text: content, now: base + offset)!
            draft.sourceBundleID = source
            draft.sourceName = name
            return try store.save(draft)
        }

        let note = try text("alpha note", source: "com.apple.Notes", name: "Notes", at: 0)
        _ = try text("https://example.com/page", source: "com.apple.Safari", name: "Safari", at: 10)
        _ = try text("def f():\n    return 1", source: "com.apple.dt.Xcode", name: "Xcode", at: 20)
        _ = try text("#5F2EEA", source: "com.apple.Notes", name: "Notes", at: 30)
        let image = try store.save(ClipBuilder.draft(
            from: PasteboardSnapshot(imageData: tinyPNG, imageExtension: "png", sourceBundleID: "com.apple.Preview", sourceName: "Preview"),
            policy: policy, now: base + 40
        )!)
        let files = try store.save(ClipBuilder.draft(
            from: PasteboardSnapshot(
                fileURLs: [URL(fileURLWithPath: "/Users/demo/report.pdf"), URL(fileURLWithPath: "/Users/demo/notes.txt")],
                sourceBundleID: "com.apple.finder", sourceName: "Finder"
            ),
            policy: policy, now: base + 50
        )!)
        try store.setTitle("Greeting", for: note)
        try store.setRecognizedText("invoice total 42", for: image)

        let work1 = try store.createList(name: "Work", color: .blue)
        for id in [note, image, files] { try store.setMembership(clipID: id, listID: work1.id, isMember: true) }
        try store.moveListItem(clipID: note, to: files, in: work1.id)
        try store.createList(name: "Images", color: .green, rules: SmartListRules(conditions: [.contentType(.image)]))
        try store.createList(name: "Notes this week", color: .orange, rules: SmartListRules(match: .any, conditions: [
            .creationDate(.last7Days), .sourceApp(bundleID: "com.apple.Notes"), .textContains("note / \"x\""), .fileExtension("pdf"),
        ]))

        try? FileManager.default.removeItem(at: destination)
        _ = try await ClipArchive(store: store).export(to: destination)
    }

    /// 1×1 的红色 PNG。
    private static let tinyPNG = Data(base64Encoded: "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==")!
}
