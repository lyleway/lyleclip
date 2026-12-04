import Foundation
import Testing

/// 两端的备份互通:interop/ 里的两份备份分别由 macOS 版和 Windows 版导出,这里都必须能完整导入。
/// Windows 版的测试对同一份数据给出同样的预期(windows/tests/LyleClip.Core.Tests/InteropBackupTests.cs)。
@MainActor
@Suite struct InteropBackupTests {
    private struct Source: Equatable {
        let id: String
        let name: String
    }

    /// 数据集里随平台而异的部分:各条内容的来源应用,以及文件条目的路径写法。
    private struct Dataset {
        let notes: Source
        let browser: Source
        let editor: Source
        let preview: Source
        let files: Source
        let filePaths: String
    }

    private static let macOS = Dataset(
        notes: Source(id: "com.apple.Notes", name: "Notes"), browser: Source(id: "com.apple.Safari", name: "Safari"),
        editor: Source(id: "com.apple.dt.Xcode", name: "Xcode"), preview: Source(id: "com.apple.Preview", name: "Preview"),
        files: Source(id: "com.apple.finder", name: "Finder"), filePaths: "/Users/demo/report.pdf\n/Users/demo/notes.txt"
    )

    private static let windows = Dataset(
        notes: Source(id: "notepad.exe", name: "Notepad"), browser: Source(id: "chrome.exe", name: "Google Chrome"),
        editor: Source(id: "code.exe", name: "Visual Studio Code"), preview: Source(id: "mspaint.exe", name: "Paint"),
        files: Source(id: "explorer.exe", name: "File Explorer"), filePaths: "C:\\Users\\demo\\report.pdf\nC:\\Users\\demo\\notes.txt"
    )

    private static let tinyPNG = Data(base64Encoded: "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==")!
    private static let tinyPNGHash = "c414cd0e204de974f73753c7e28d7638"
    private static let base = Date(timeIntervalSince1970: 1_700_000_000)

    private static func fixture(_ name: String) -> URL {
        URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("interop").appendingPathComponent(name)
    }

    @Test func aBackupExportedByTheMacAppImportsCompletely() async throws {
        let store = try makeStore()
        let summary = try await ClipArchive(store: store).importBackup(from: Self.fixture("macos-backup.lyleclip"), maxItems: 10_000, retentionDays: 0)
        #expect(summary == ImportSummary(imported: 6, skipped: 0))
        try assertDataset(store, Self.macOS)
    }

    @Test func theBackupExportedByTheWindowsAppImportsCompletely() async throws {
        let store = try makeStore()
        let summary = try await ClipArchive(store: store).importBackup(from: Self.fixture("windows-backup.lyleclip"), maxItems: 10_000, retentionDays: 0)
        #expect(summary == ImportSummary(imported: 6, skipped: 0))
        try assertDataset(store, Self.windows)
    }

    /// 夹具带着结构版本号:结构升级后必须重新生成,而不是让互通悄悄失效。
    @Test(arguments: ["macos-backup.lyleclip", "windows-backup.lyleclip"])
    func fixturesAreWrittenWithTheCurrentSchemaVersion(name: String) throws {
        let backup = try SQLiteDatabase(path: Self.fixture(name).path)
        #expect(try backup.scalarInt("PRAGMA user_version") == Int64(ClipStore.schemaVersion))
        #expect(try backup.scalarInt("PRAGMA application_id") == ClipArchive.applicationID)
    }

    private func assertDataset(_ store: ClipStore, _ data: Dataset) throws {
        let base = Self.base
        let items = try store.items(matching: ItemQuery())
        #expect(items.map(\.kind) == [.file, .image, .color, .code, .link, .text])
        #expect(items.map(\.date) == [50, 40, 30, 20, 10, 0].map { base + $0 })
        #expect(items.map { Source(id: $0.sourceBundleID ?? "", name: $0.sourceName ?? "") }
            == [data.files, data.preview, data.notes, data.editor, data.browser, data.notes])
        #expect(items.map(\.preview) == [data.filePaths, "", "#5F2EEA", "def f():\n    return 1", "https://example.com/page", "alpha note"])
        #expect(items.map(\.title) == [nil, nil, nil, nil, nil, "Greeting"])

        let image = items[1]
        let imageURL = try #require(store.imageURL(for: image))
        #expect(imageURL.lastPathComponent == "\(Self.tinyPNGHash).png")
        #expect(try Data(contentsOf: imageURL) == Self.tinyPNG)
        #expect(ids(try store.items(matching: ItemQuery(search: "invoice"))) == [image.id])

        let lists = try store.lists()
        #expect(lists.map(\.name) == ["Work", "Images", "Notes this week"])
        #expect(lists.map(\.color) == [.blue, .green, .orange])
        #expect(lists[0].rules == nil)
        #expect(lists[1].rules == SmartListRules(conditions: [.contentType(.image)]))
        #expect(lists[2].rules == SmartListRules(match: .any, conditions: [
            .creationDate(.last7Days), .sourceApp(bundleID: data.notes.id), .textContains("note / \"x\""), .fileExtension("pdf"),
        ]))
        #expect(try store.items(matching: ItemQuery(scope: .list(lists[0]))).map(\.kind) == [.text, .file, .image])

        try assertSameContentDeduplicates(store, items, image)
    }

    /// 备份里的哈希是另一端算的:这一端对同样的内容必须算出同样的哈希,否则导入之后再复制一遍同样的内容就会出现重复条目。
    private func assertSameContentDeduplicates(_ store: ClipStore, _ items: [ClipItem], _ image: ClipItem) throws {
        for item in items where item.kind != .image {
            #expect(try store.clipID(hash: ClipBuilder.hash(kind: item.kind, content: item.preview)) == item.id)
        }
        let recopied = try #require(ClipBuilder.draft(
            from: PasteboardSnapshot(imageData: Self.tinyPNG), policy: ExclusionPolicy(rules: ExclusionRules())
        ))
        #expect(recopied.hash == Self.tinyPNGHash)
        #expect(try store.save(recopied) == image.id)
        #expect(try store.count(matching: ItemQuery()) == items.count)
    }
}
