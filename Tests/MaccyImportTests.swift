import Foundation
import Testing

@MainActor
@Suite struct MaccyImportTests {
    private static let referenceDay = 700_000_000.0

    private func library(_ url: URL) async throws -> MaccyLibrary {
        try await MaccyLibrary.open(copying: url, pinnedListName: "From Maccy")
    }

    private func allItems(_ store: ClipStore) throws -> [ClipItem] {
        try store.items(matching: ItemQuery())
    }

    // MARK: - Reading

    @Test func importsTextWithOriginalDateSourceAndRichFormats() async throws {
        let fixture = try MaccyFixture()
        let rtf = makeRTFData("Hello")
        try fixture.addItem(
            copiedAt: Self.referenceDay, app: "com.apple.Notes",
            ["public.utf8-plain-text": Data("Hello".utf8), "public.rtf": rtf, "public.html": Data("<b>Hello</b>".utf8)]
        )
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 1, skipped: 0))
        let item = try #require(try allItems(store).first)
        #expect(item.preview == "Hello")
        #expect(item.date == Date(timeIntervalSinceReferenceDate: Self.referenceDay))
        #expect(item.sourceBundleID == "com.apple.Notes")
        #expect(item.sourceName == "App com.apple.Notes")
        #expect(try store.richData(of: item.id) == RichPasteboardData(rtf: rtf, html: Data("<b>Hello</b>".utf8)))
    }

    @Test func readsRecordsThatOnlyExistInTheWriteAheadLog() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("first", copiedAt: Self.referenceDay)
        try fixture.addText("second", copiedAt: Self.referenceDay + 1)

        // 夹具自检:只拷主库文件什么都读不到,数据确实还在 WAL 里
        let mainOnly = FileManager.default.temporaryDirectory.appendingPathComponent("main-only-\(UUID().uuidString).sqlite")
        defer { try? FileManager.default.removeItem(at: mainOnly) }
        try FileManager.default.copyItem(at: fixture.libraryURL, to: mainOnly)
        #expect(try SQLiteDatabase(path: mainOnly.path).scalarInt("SELECT COUNT(*) FROM sqlite_master") == 0)

        let store = try makeStore()
        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))
        #expect(summary.imported == 2)
    }

    @Test func restoresImagesFilesAndEveryTextEncoding() async throws {
        let fixture = try MaccyFixture()
        let png = makePNGData()
        let tiff = Data([0x49, 0x49, 0x2A, 0x00, 1, 2, 3])
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("maccy-fixture-\(UUID().uuidString).txt")
        try fixture.addItem(copiedAt: Self.referenceDay, ["public.png": png])
        try fixture.addItem(copiedAt: Self.referenceDay + 1, ["public.tiff": tiff])
        try fixture.addItem(copiedAt: Self.referenceDay + 2, ["public.file-url": Data(file.absoluteString.utf8)])
        try fixture.addItem(copiedAt: Self.referenceDay + 3, ["public.utf16-external-plain-text": try #require("héllo 世界".data(using: .utf16))])
        try fixture.addItem(copiedAt: Self.referenceDay + 4, ["public.utf16-plain-text": try #require("plain sixteen".data(using: .utf16LittleEndian))])
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary.imported == 5)
        let byKind = Dictionary(grouping: try allItems(store), by: \.kind)
        let images = try #require(byKind[.image]).sorted { $0.date < $1.date }
        #expect(images.count == 2)
        #expect(images[0].imageFile?.hasSuffix(".png") == true)
        #expect(images[1].imageFile?.hasSuffix(".tiff") == true)
        let pngURL = try #require(store.imageURL(for: images[0]))
        let tiffURL = try #require(store.imageURL(for: images[1]))
        #expect(try Data(contentsOf: pngURL) == png)
        #expect(try Data(contentsOf: tiffURL) == tiff)
        let fileItem = try #require(byKind[.file]?.first)
        #expect(try store.fullContent(of: fileItem.id) == file.path)
        let texts = try #require(byKind[.text]).map(\.preview)
        #expect(Set(texts) == ["héllo 世界", "plain sixteen"])
    }

    @Test func importsLargeHistoriesInChunksAndReportsProgress() async throws {
        let fixture = try MaccyFixture()
        for index in 0..<60 { try fixture.addText("item \(index)", copiedAt: Self.referenceDay + Double(index)) }
        let store = try makeStore()
        var notifications = 0
        store.onChange = { notifications += 1 }
        var reports: [[Int]] = []

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL)) { done, total in reports.append([done, total]) }

        #expect(summary.imported == 60)
        #expect(reports == [[25, 60], [50, 60], [60, 60]])
        #expect(notifications == 3)
        #expect(try store.count(matching: ItemQuery()) == 60)
    }

    // MARK: - Filtering

    @Test func appliesTheUsersExclusionRulesJustLikeLiveCapture() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("from a password manager", copiedAt: Self.referenceDay, app: "com.1password.1password")
        try fixture.addItem(
            copiedAt: Self.referenceDay + 1,
            ["public.utf8-plain-text": Data("hidden".utf8), "org.nspasteboard.ConcealedType": Data()]
        )
        try fixture.addText("sk-abcdefgh1234", copiedAt: Self.referenceDay + 2)
        try fixture.addText("kept", copiedAt: Self.referenceDay + 3)
        var rules = ExclusionRules()
        rules.regexPatterns = [#"^sk-[A-Za-z0-9]{8,}$"#]
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store, policy: ExclusionPolicy(rules: rules)).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 1, skipped: 3))
        #expect(try allItems(store).map(\.preview) == ["kept"])
    }

    @Test func skipsContentLyleClipCannotRestore() async throws {
        let fixture = try MaccyFixture()
        try fixture.addItem(copiedAt: Self.referenceDay, ["org.chromium.web-custom-data": Data([1, 2, 3])])
        try fixture.addItem(copiedAt: Self.referenceDay + 1, ["public.heic": Data([0xFF, 0xD8])])
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))
        #expect(summary == ImportSummary(imported: 0, skipped: 2))
    }

    @Test func leavesOutItemsThatRetentionWouldDeleteImmediatelyButKeepsPinned() async throws {
        let fixture = try MaccyFixture()
        let now = Date(timeIntervalSinceReferenceDate: Self.referenceDay + 30 * 86_400)
        try fixture.addText("ancient", copiedAt: Self.referenceDay)
        try fixture.addText("ancient but pinned", copiedAt: Self.referenceDay + 1, pin: "b")
        try fixture.addText("recent", copiedAt: Self.referenceDay + 29 * 86_400)
        let store = try makeStore()

        let importer = makeHistoryImporter(store, retentionDays: 7, now: now)
        let summary = try await importer.importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 2, skipped: 1, leftOutByLimits: 1))
        #expect(Set(try allItems(store).map(\.preview)) == ["recent", "ancient but pinned"])
    }

    // MARK: - Merging

    @Test func existingHistoryIsNeverRewritten() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("already here", copiedAt: Self.referenceDay)
        let store = try makeStore()
        let existing = Date(timeIntervalSince1970: 1_900_000_000)
        let id = try store.save(makeDraft("already here", source: "com.apple.Terminal", date: existing))

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 0, skipped: 1))
        let item = try #require(try store.item(id: id))
        #expect(item.date == existing)
        #expect(item.sourceBundleID == "com.apple.Terminal")
        #expect(try store.count(matching: ItemQuery()) == 1)
    }

    @Test func duplicateRecordsKeepTheNewestCopy() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("copied twice", copiedAt: Self.referenceDay)
        try fixture.addText("copied twice", copiedAt: Self.referenceDay + 500)
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 1, skipped: 1))
        #expect(try allItems(store).first?.date == Date(timeIntervalSinceReferenceDate: Self.referenceDay + 500))
    }

    @Test func pinnedItemsJoinOneManualListAndReimportingIsHarmless() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("pinned one", copiedAt: Self.referenceDay, pin: "a")
        try fixture.addText("pinned two", copiedAt: Self.referenceDay + 1, pin: "b")
        try fixture.addText("not pinned", copiedAt: Self.referenceDay + 2)
        let store = try makeStore()
        let importer = makeHistoryImporter(store)

        _ = try await importer.importHistory(from: library(fixture.libraryURL))
        let second = try await importer.importHistory(from: library(fixture.libraryURL))

        #expect(second.imported == 0)
        let lists = try store.lists()
        let list = try #require(lists.first)
        #expect(lists.count == 1)
        #expect(list.name == "From Maccy" && !list.isSmart)
        let members = try store.items(matching: ItemQuery(scope: .list(list)))
        #expect(Set(members.map(\.preview)) == ["pinned one", "pinned two"])
    }

    @Test func pinnedItemsAlreadyInHistoryStillJoinTheList() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("shared", copiedAt: Self.referenceDay, pin: "z")
        let store = try makeStore()
        let id = try store.save(makeDraft("shared"))
        let existingList = try store.createList(name: "From Maccy", color: .blue)

        _ = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(try store.lists().count == 1)
        #expect(try store.memberships(of: [id]) == [id: [existingList.id]])
    }

    // MARK: - Failure and safety

    @Test func rejectsFilesThatAreNotMaccyLibraries() async throws {
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent("not-maccy-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: directory) }
        let store = try makeStore()
        let importer = makeHistoryImporter(store)

        let text = directory.appendingPathComponent("notes.txt")
        try Data("just words".utf8).write(to: text)
        await #expect(throws: DataTransferError.wrongFormat) { try await importer.importHistory(from: library(text)) }

        let unrelated = directory.appendingPathComponent("other.sqlite")
        try SQLiteDatabase(path: unrelated.path).execute("CREATE TABLE something(x)")
        await #expect(throws: DataTransferError.wrongFormat) { try await importer.importHistory(from: library(unrelated)) }

        let missing = directory.appendingPathComponent("missing.sqlite")
        await #expect(throws: DataTransferError.unreadable) { try await importer.importHistory(from: library(missing)) }
        #expect(try store.count(matching: ItemQuery()) == 0)
    }

    @Test func acceptsMaccysDataFolderAsWellAsTheLibraryFile() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("via folder", copiedAt: Self.referenceDay)
        // 目录地址末尾不一定带斜杠,必须都能认出这是目录
        let withoutTrailingSlash = URL(filePath: fixture.directory.path, directoryHint: .notDirectory)
        #expect(!withoutTrailingSlash.hasDirectoryPath)

        for folder in [fixture.directory, withoutTrailingSlash] {
            let store = try makeStore()
            let summary = try await makeHistoryImporter(store).importHistory(from: library(folder))
            #expect(summary.imported == 1)
        }
    }

    @Test func neverModifiesMaccysOriginalFiles() async throws {
        let fixture = try MaccyFixture()
        for index in 0..<30 { try fixture.addText("item \(index)", copiedAt: Self.referenceDay + Double(index)) }
        let mainBefore = try Data(contentsOf: fixture.libraryURL)
        let walBefore = try Data(contentsOf: fixture.walURL)
        let directoryBefore = try FileManager.default.contentsOfDirectory(atPath: fixture.directory.path).sorted()
        let store = try makeStore()

        _ = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(try Data(contentsOf: fixture.libraryURL) == mainBefore)
        #expect(try Data(contentsOf: fixture.walURL) == walBefore)
        #expect(try FileManager.default.contentsOfDirectory(atPath: fixture.directory.path).sorted() == directoryBefore)
    }
}
