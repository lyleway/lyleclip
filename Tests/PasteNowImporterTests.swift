import Foundation
import Testing

@MainActor
@Suite struct PasteNowImporterTests {
    private static let referenceDay = 700_000_000.0

    private func library(_ url: URL) async throws -> PasteNowLibrary {
        try await PasteNowLibrary.open(copying: url)
    }

    private func allItems(_ store: ClipStore) throws -> [ClipItem] {
        try store.items(matching: ItemQuery())
    }

    // MARK: - Reading

    @Test func importsTextWithOriginalDateSourceTitleAndRichFormats() async throws {
        let fixture = try PasteNowFixture()
        let rtf = makeRTFData("Hello")
        try fixture.addItem(
            timestamp: Self.referenceDay, app: "com.apple.Notes", title: "A greeting",
            ["public.utf8-plain-text": Data("Hello".utf8), "public.rtf": rtf, "public.html": Data("<b>Hello</b>".utf8)]
        )
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 1, skipped: 0))
        let item = try #require(try allItems(store).first)
        #expect(item.preview == "Hello")
        #expect(item.title == "A greeting")
        #expect(item.date == Date(timeIntervalSinceReferenceDate: Self.referenceDay))
        #expect(item.sourceBundleID == "com.apple.Notes")
        #expect(item.sourceName == "App com.apple.Notes")
        #expect(try store.richData(of: item.id) == RichPasteboardData(rtf: rtf, html: Data("<b>Hello</b>".utf8)))
    }

    @Test func recordsWithoutASourceAppStillImport() async throws {
        let fixture = try PasteNowFixture()
        try fixture.addText("from nowhere", timestamp: Self.referenceDay, app: nil)
        let store = try makeStore()

        _ = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        let item = try #require(try allItems(store).first)
        #expect(item.sourceBundleID == nil)
        #expect(item.sourceName == nil)
    }

    @Test func readsRecordsThatOnlyExistInTheWriteAheadLog() async throws {
        let fixture = try PasteNowFixture()
        try fixture.addText("first", timestamp: Self.referenceDay)
        try fixture.addText("second", timestamp: Self.referenceDay + 1)

        // 夹具自检:只拷主库文件什么都读不到,数据确实还在 WAL 里
        let mainOnly = FileManager.default.temporaryDirectory.appendingPathComponent("main-only-\(UUID().uuidString).sqlite")
        defer { try? FileManager.default.removeItem(at: mainOnly) }
        try FileManager.default.copyItem(at: fixture.libraryURL, to: mainOnly)
        #expect(try SQLiteDatabase(path: mainOnly.path).scalarInt("SELECT COUNT(*) FROM sqlite_master") == 0)

        let store = try makeStore()
        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))
        #expect(summary.imported == 2)
    }

    @Test func restoresImagesFilesAndLargeContentFromBothStorageLocations() async throws {
        let fixture = try PasteNowFixture()
        let png = makePNGData()
        let tiff = Data([0x49, 0x49, 0x2A, 0x00, 1, 2, 3])
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("pastenow-fixture-\(UUID().uuidString).txt")
        let longText = String(repeating: "A long paragraph copied from a web page. ", count: 8_000)
        try fixture.addItem(timestamp: Self.referenceDay, ["public.png": png])
        try fixture.addItem(timestamp: Self.referenceDay + 1, storage: .external, ["public.tiff": tiff])
        try fixture.addItem(timestamp: Self.referenceDay + 2, ["public.file-url": Data(file.absoluteString.utf8)])
        try fixture.addItem(timestamp: Self.referenceDay + 3, storage: .external, ["public.utf8-plain-text": Data(longText.utf8)])
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary.imported == 4)
        let byKind = Dictionary(grouping: try allItems(store), by: \.kind)
        let images = try #require(byKind[.image]).sorted { $0.date < $1.date }
        #expect(images.count == 2)
        #expect(try Data(contentsOf: try #require(store.imageURL(for: images[0]))) == png)
        #expect(try Data(contentsOf: try #require(store.imageURL(for: images[1]))) == tiff, "存放在库外文件里的图片同样导入")
        #expect(images[1].imageFile?.hasSuffix(".tiff") == true)
        let fileItem = try #require(byKind[.file]?.first)
        #expect(try store.fullContent(of: fileItem.id) == file.path)
        let textItem = try #require(byKind[.text]?.first)
        #expect(try store.fullContent(of: textItem.id) == longText)
    }

    @Test func skipsRecordsWhoseDataIsMissingOrDamagedWithoutStoppingTheImport() async throws {
        let fixture = try PasteNowFixture()
        try fixture.addText("kept", timestamp: Self.referenceDay + 10)
        try fixture.addItem(timestamp: Self.referenceDay + 1, storage: .external, ["public.utf8-plain-text": Data("file gone".utf8)])
        for file in try FileManager.default.contentsOfDirectory(at: fixture.externalDataDirectory, includingPropertiesForKeys: nil) {
            try FileManager.default.removeItem(at: file)
        }
        try fixture.addItem(timestamp: Self.referenceDay + 2, storedData: Data([0x01]) + Data("not a compressed plist".utf8))
        try fixture.addItem(timestamp: Self.referenceDay + 3, storedData: Data([0x07, 1, 2, 3]))
        try fixture.addItem(timestamp: Self.referenceDay + 4, storedData: Data())
        try fixture.addItem(timestamp: Self.referenceDay + 5, storedData: Data([0x02]) + Data("../../etc/passwd".utf8) + Data([0]))
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 1, skipped: 5))
        #expect(try allItems(store).map(\.preview) == ["kept"])
    }

    @Test func contentBeyondLyleClipsSizeLimitIsSkipped() async throws {
        let fixture = try PasteNowFixture()
        let huge = String(repeating: "x", count: CaptureLimits().maxTextBytes + 1)
        try fixture.addItem(timestamp: Self.referenceDay, storage: .external, ["public.utf8-plain-text": Data(huge.utf8)])
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 0, skipped: 1))
    }

    @Test func importsLargeHistoriesInChunksAndReportsProgress() async throws {
        let fixture = try PasteNowFixture()
        for index in 0..<60 { try fixture.addText("item \(index)", timestamp: Self.referenceDay + Double(index)) }
        let store = try makeStore()
        var notifications = 0
        store.onChange = { notifications += 1 }
        var reports: [[Int]] = []

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL)) { done, total in
            reports.append([done, total])
        }

        #expect(summary.imported == 60)
        #expect(reports == [[25, 60], [50, 60], [60, 60]])
        #expect(notifications == 3)
    }

    // MARK: - Lists

    @Test func manualListsAreCarriedOverAndReimportingIsHarmless() async throws {
        let fixture = try PasteNowFixture()
        let pinned = try fixture.addList("📌")
        let work = try fixture.addList("Work")
        try fixture.addText("pinned one", timestamp: Self.referenceDay, list: pinned)
        try fixture.addText("pinned two", timestamp: Self.referenceDay + 1, list: pinned)
        try fixture.addText("work note", timestamp: Self.referenceDay + 2, list: work)
        try fixture.addText("loose", timestamp: Self.referenceDay + 3)
        let store = try makeStore()
        let importer = makeHistoryImporter(store)

        _ = try await importer.importHistory(from: library(fixture.libraryURL))
        let second = try await importer.importHistory(from: library(fixture.libraryURL))

        #expect(second.imported == 0)
        let lists = try store.lists()
        #expect(Set(lists.map(\.name)) == ["📌", "Work"])
        #expect(lists.allSatisfy { !$0.isSmart })
        for list in lists {
            let members = Set(try store.items(matching: ItemQuery(scope: .list(list))).map(\.preview))
            #expect(members == (list.name == "📌" ? ["pinned one", "pinned two"] : ["work note"]))
        }
    }

    @Test func theAllListAndSmartListsAreNotImportedAsLists() async throws {
        let fixture = try PasteNowFixture()
        let everything = try fixture.addList("All", type: -1)
        let smart = try fixture.addList("Images", type: 1, filterRule: Data([1, 2, 3]))
        try fixture.addText("in all", timestamp: Self.referenceDay, list: everything)
        try fixture.addText("in smart", timestamp: Self.referenceDay + 1, list: smart)
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary.imported == 2)
        #expect(try store.lists().isEmpty)
    }

    @Test func itemsAlreadyInHistoryJoinTheirListWithoutBeingRewritten() async throws {
        let fixture = try PasteNowFixture()
        let work = try fixture.addList("Work")
        try fixture.addItem(timestamp: Self.referenceDay, title: "From PasteNow", list: work, ["public.utf8-plain-text": Data("shared".utf8)])
        let store = try makeStore()
        let id = try store.save(makeDraft("shared"))
        try store.setTitle("Mine", for: id)
        let existingList = try store.createList(name: "Work", color: .blue)

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 0, skipped: 1))
        #expect(try store.lists() == [existingList], "同名的手动列表复用,不重复创建")
        #expect(try store.memberships(of: [id]) == [id: [existingList.id]])
        #expect(try store.item(id: id)?.title == "Mine", "已有条目的标题保持用户自己的")
    }

    // MARK: - Filtering

    @Test func appliesTheUsersExclusionRulesJustLikeLiveCapture() async throws {
        let fixture = try PasteNowFixture()
        try fixture.addText("from a password manager", timestamp: Self.referenceDay, app: "com.1password.1password")
        try fixture.addItem(
            timestamp: Self.referenceDay + 1,
            ["public.utf8-plain-text": Data("hidden".utf8), "org.nspasteboard.ConcealedType": Data()]
        )
        try fixture.addText("sk-abcdefgh1234", timestamp: Self.referenceDay + 2)
        try fixture.addText("kept", timestamp: Self.referenceDay + 3)
        var rules = ExclusionRules()
        rules.regexPatterns = [#"^sk-[A-Za-z0-9]{8,}$"#]
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store, policy: ExclusionPolicy(rules: rules)).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 1, skipped: 3))
        #expect(try allItems(store).map(\.preview) == ["kept"])
    }

    @Test func leavesOutItemsThatRetentionWouldDeleteImmediatelyButKeepsListedOnes() async throws {
        let fixture = try PasteNowFixture()
        let work = try fixture.addList("Work")
        let now = Date(timeIntervalSinceReferenceDate: Self.referenceDay + 30 * 86_400)
        try fixture.addText("ancient", timestamp: Self.referenceDay)
        try fixture.addText("ancient but listed", timestamp: Self.referenceDay + 1, list: work)
        try fixture.addText("recent", timestamp: Self.referenceDay + 29 * 86_400)
        let store = try makeStore()

        let importer = makeHistoryImporter(store, retentionDays: 7, now: now)
        let summary = try await importer.importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 2, skipped: 1, leftOutByLimits: 1))
        #expect(Set(try allItems(store).map(\.preview)) == ["recent", "ancient but listed"])
    }

    @Test func duplicateRecordsKeepTheNewestCopy() async throws {
        let fixture = try PasteNowFixture()
        try fixture.addText("copied twice", timestamp: Self.referenceDay)
        try fixture.addText("copied twice", timestamp: Self.referenceDay + 500)
        let store = try makeStore()

        let summary = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(summary == ImportSummary(imported: 1, skipped: 1))
        #expect(try allItems(store).first?.date == Date(timeIntervalSinceReferenceDate: Self.referenceDay + 500))
    }

    // MARK: - Failure and safety

    @Test func rejectsFilesThatAreNotPasteNowLibraries() async throws {
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent("not-pastenow-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: directory) }
        let store = try makeStore()
        let importer = makeHistoryImporter(store)

        let text = directory.appendingPathComponent("notes.txt")
        try Data("just words".utf8).write(to: text)
        await #expect(throws: DataTransferError.wrongFormat) { try await importer.importHistory(from: library(text)) }

        let maccy = try MaccyFixture()
        await #expect(throws: DataTransferError.wrongFormat) { try await importer.importHistory(from: library(maccy.libraryURL)) }

        let missing = directory.appendingPathComponent("missing.sqlite")
        await #expect(throws: DataTransferError.unreadable) { try await importer.importHistory(from: library(missing)) }
        #expect(try store.count(matching: ItemQuery()) == 0)
    }

    @Test func acceptsPasteNowsDataFolderAsWellAsTheLibraryFile() async throws {
        let fixture = try PasteNowFixture()
        try fixture.addText("via folder", timestamp: Self.referenceDay)
        // 目录地址末尾不一定带斜杠,必须都能认出这是目录
        let withoutTrailingSlash = URL(filePath: fixture.directory.path, directoryHint: .notDirectory)
        #expect(!withoutTrailingSlash.hasDirectoryPath)

        for folder in [fixture.directory, withoutTrailingSlash] {
            let store = try makeStore()
            let summary = try await makeHistoryImporter(store).importHistory(from: library(folder))
            #expect(summary.imported == 1)
        }
    }

    @Test func neverModifiesPasteNowsOriginalFiles() async throws {
        let fixture = try PasteNowFixture()
        for index in 0..<10 { try fixture.addText("item \(index)", timestamp: Self.referenceDay + Double(index)) }
        try fixture.addItem(timestamp: Self.referenceDay + 20, storage: .external, ["public.utf8-plain-text": Data("big".utf8)])
        func listing() throws -> [String] {
            try [fixture.directory, fixture.externalDataDirectory].flatMap {
                try FileManager.default.contentsOfDirectory(atPath: $0.path).sorted()
            }
        }
        let mainBefore = try Data(contentsOf: fixture.libraryURL)
        let walBefore = try Data(contentsOf: fixture.walURL)
        let listingBefore = try listing()
        let store = try makeStore()

        _ = try await makeHistoryImporter(store).importHistory(from: library(fixture.libraryURL))

        #expect(try Data(contentsOf: fixture.libraryURL) == mainBefore)
        #expect(try Data(contentsOf: fixture.walURL) == walBefore)
        #expect(try listing() == listingBefore)
    }
}
