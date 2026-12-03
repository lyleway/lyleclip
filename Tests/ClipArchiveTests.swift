import Foundation
import Testing

@MainActor
@Suite struct ClipArchiveTests {
    private let base = Date(timeIntervalSince1970: 1_700_000_000)

    /// 每个测试一个临时目录:备份文件与各个库的图片目录都在里面。
    private struct Workspace {
        let directory: URL

        init() throws {
            directory = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-archive-\(UUID().uuidString)", isDirectory: true)
            try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        }

        var backup: URL { directory.appendingPathComponent("test.lyleclip") }

        func store(_ name: String) throws -> ClipStore {
            try ClipStore(databasePath: ":memory:", imagesDirectory: directory.appendingPathComponent("\(name)-images", isDirectory: true))
        }

        func remove() { try? FileManager.default.removeItem(at: directory) }
    }

    private func importBackup(
        _ url: URL, into store: ClipStore, maxItems: Int = 10_000, progress: (Int, Int) -> Void = { _, _ in }
    ) async throws -> ImportSummary {
        try await ClipArchive(store: store).importBackup(from: url, maxItems: maxItems, retentionDays: 0, progress: progress)
    }

    // MARK: - 往返

    @Test func aBackupRestoresHistoryTitlesRecognizedTextImagesAndLists() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        let text = try source.save(makeDraft("alpha note", date: base))
        _ = try source.save(makeDraft("https://example.com/page", date: base + 10))
        let image = try source.save(makeImageDraft("photo", date: base + 20))
        let file = try source.save(makeDraft("/tmp/report.pdf", kind: .file, date: base + 30))
        try source.setTitle("Greeting", for: text)
        try source.setRecognizedText("invoice total 42", for: image)
        let work = try source.createList(name: "Work", color: .blue)
        for id in [text, image, file] { try source.setMembership(clipID: id, listID: work.id, isMember: true) }
        try source.moveListItem(clipID: text, to: file, in: work.id)
        let smartRules = SmartListRules(conditions: [.contentType(.image)])
        try source.createList(name: "Images", color: .green, rules: smartRules)

        #expect(try await ClipArchive(store: source).export(to: space.backup) == 4)

        let fresh = try space.store("fresh")
        let summary = try await importBackup(space.backup, into: fresh)

        #expect(summary == ImportSummary(imported: 4, skipped: 0))
        let items = try fresh.items(matching: ItemQuery())
        #expect(items.map(\.kind) == [.file, .image, .link, .text])
        #expect(items.map(\.date) == [base + 30, base + 20, base + 10, base], "条目的时间原样保留")
        #expect(items.last?.title == "Greeting")

        let restoredImage = try #require(items.first { $0.kind == .image })
        let imageURL = try #require(fresh.imageURL(for: restoredImage))
        #expect(try Data(contentsOf: imageURL) == Data("photo".utf8))
        #expect(ids(try fresh.items(matching: ItemQuery(search: "invoice"))) == [restoredImage.id], "识别出的文字随备份一起恢复")

        let lists = try fresh.lists()
        #expect(lists.map(\.name) == ["Work", "Images"])
        #expect(lists.map(\.color) == [.blue, .green])
        #expect(lists[1].rules == smartRules)
        #expect(try fresh.items(matching: ItemQuery(scope: .list(lists[0]))).map(\.kind) == [.text, .file, .image], "手动排列的顺序保留")
    }

    @Test func importingTheSameBackupAgainChangesNothing() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        let id = try source.save(makeDraft("kept", date: base))
        let list = try source.createList(name: "Work", color: .blue)
        try source.setMembership(clipID: id, listID: list.id, isMember: true)
        _ = try await ClipArchive(store: source).export(to: space.backup)

        let target = try space.store("target")
        _ = try await importBackup(space.backup, into: target)
        let second = try await importBackup(space.backup, into: target)

        #expect(second == ImportSummary(imported: 0, skipped: 1))
        #expect(try target.count(matching: ItemQuery()) == 1)
        let lists = try target.lists()
        #expect(lists.count == 1)
        #expect(try target.listOrder(of: try #require(lists.first).id).count == 1)
    }

    // MARK: - 合并

    @Test func importingIntoAnExistingHistoryAddsOnlyWhatIsNew() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        let shared = try source.save(makeDraft("shared snippet", date: base))
        _ = try source.save(makeDraft("only in the backup", date: base + 5))
        let backupList = try source.createList(name: "Work", color: .blue)
        try source.setMembership(clipID: shared, listID: backupList.id, isMember: true)
        _ = try await ClipArchive(store: source).export(to: space.backup)

        let local = try space.store("local")
        let localShared = try local.save(makeDraft("shared snippet", date: base + 100))
        _ = try local.save(makeDraft("only here", date: base + 50))
        let localList = try local.createList(name: "Work", color: .red)
        var notifications = 0
        local.onChange = { notifications += 1 }

        let summary = try await importBackup(space.backup, into: local)

        #expect(summary == ImportSummary(imported: 1, skipped: 1))
        #expect(try local.count(matching: ItemQuery()) == 3)
        #expect(try local.item(id: localShared)?.date == base + 100, "已有的条目保持原样")
        #expect(try local.lists() == [localList], "同名同规则的列表合并,保留本地的设置")
        #expect(try local.memberships(of: [localShared]) == [localShared: [localList.id]], "备份里它所属的列表补到了本地列表上")
        #expect(notifications == 1, "整个导入只触发一次界面刷新")
    }

    @Test func listsWithTheSameNameButDifferentRulesStayApart() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        try source.createList(name: "Recent", color: .blue, rules: SmartListRules(conditions: [.contentType(.image)]))
        _ = try await ClipArchive(store: source).export(to: space.backup)

        let local = try space.store("local")
        try local.createList(name: "Recent", color: .blue, rules: SmartListRules(conditions: [.contentType(.link)]))
        _ = try await importBackup(space.backup, into: local)

        let lists = try local.lists()
        #expect(lists.map(\.name) == ["Recent", "Recent"])
        #expect(Set(lists.compactMap(\.rules)).count == 2)
    }

    @Test func importHonoursTheHistoryLimitsAndReportsWhatActuallyStayed() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        for index in 0..<5 { _ = try source.save(makeDraft("clip \(index)", date: base + Double(index))) }
        _ = try await ClipArchive(store: source).export(to: space.backup)

        let target = try space.store("target")
        let summary = try await importBackup(space.backup, into: target, maxItems: 2)

        #expect(summary == ImportSummary(imported: 2, skipped: 3, leftOutByLimits: 3))
        #expect(try target.items(matching: ItemQuery()).map(\.preview) == ["clip 4", "clip 3"], "留下的是最新的")
    }

    // MARK: - 隐私与安全

    @Test func recentlyDeletedItemsNeverReachTheBackup() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        let secret = "SECRET-\(UUID().uuidString)"
        _ = try source.save(makeDraft("kept"))
        let secretID = try source.save(makeDraft(secret))
        try source.moveToTrash(ids: [secretID])

        _ = try await ClipArchive(store: source).export(to: space.backup)

        // 搜索列存的是小写形式,两种写法都不能出现在文件里,连同数据库的空闲页
        let bytes = try Data(contentsOf: space.backup)
        #expect(bytes.range(of: Data(secret.utf8)) == nil)
        #expect(bytes.range(of: Data(secret.lowercased().utf8)) == nil)
        #expect(try source.restoreFromTrash() == [secretID], "导出不影响当前库的撤销删除")
    }

    @Test func imagesAndKindsThatPointOutsideTheLibraryAreNeverImported() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        _ = try source.save(makeImageDraft("photo", date: base))
        _ = try source.save(makeDraft("odd kind", date: base + 1))
        _ = try source.save(makeDraft("fine", date: base + 2))
        _ = try await ClipArchive(store: source).export(to: space.backup)
        do {
            let tampered = try SQLiteDatabase(path: space.backup.path)
            try tampered.execute("UPDATE clips SET image_file = '../escape.png' WHERE image_file IS NOT NULL")
            try tampered.execute("UPDATE backup_images SET file = '../escape.png'")
            try tampered.execute("UPDATE clips SET kind = 'unknown' WHERE content = 'odd kind'")
        }

        let target = try space.store("target")
        let summary = try await importBackup(space.backup, into: target)

        #expect(summary == ImportSummary(imported: 1, skipped: 2))
        #expect(try target.items(matching: ItemQuery()).map(\.preview) == ["fine"])
        #expect(!FileManager.default.fileExists(atPath: space.directory.appendingPathComponent("escape.png").path))
    }

    @Test func theBackupFileItselfIsNeverModifiedByImporting() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        _ = try source.save(makeDraft("kept", date: base))
        _ = try source.save(makeImageDraft("photo", date: base + 1))
        _ = try await ClipArchive(store: source).export(to: space.backup)
        let before = try Data(contentsOf: space.backup)

        _ = try await importBackup(space.backup, into: try space.store("target"))

        #expect(try Data(contentsOf: space.backup) == before)
    }

    // MARK: - 文件格式

    @Test func filesThatAreNotUsableBackupsAreRejectedWithAReason() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let notDatabase = space.directory.appendingPathComponent("notes.lyleclip")
        try Data("just some text".utf8).write(to: notDatabase)
        let foreign = space.directory.appendingPathComponent("foreign.lyleclip")
        do { try SQLiteDatabase(path: foreign.path).execute("CREATE TABLE unrelated(x)") }
        let missing = space.directory.appendingPathComponent("missing.lyleclip")
        let source = try space.store("source")
        _ = try source.save(makeDraft("kept"))
        _ = try await ClipArchive(store: source).export(to: space.backup)
        do { try SQLiteDatabase(path: space.backup.path).execute("PRAGMA user_version = 99") }

        let target = try space.store("target")
        await #expect(throws: DataTransferError.wrongFormat) { try await importBackup(notDatabase, into: target) }
        await #expect(throws: DataTransferError.wrongFormat) { try await importBackup(foreign, into: target) }
        await #expect(throws: DataTransferError.unreadable) { try await importBackup(missing, into: target) }
        await #expect(throws: DataTransferError.newerVersion) { try await importBackup(space.backup, into: target) }
        #expect(try target.count(matching: ItemQuery()) == 0)
    }

    /// 版本 1 的备份文件:结构与哈希都是旧版本的样子(哈希是占位值,与现在的算法无关)。条目按给定顺序、每条晚一分钟。
    private func writeVersionOneBackup(_ contents: [String], in space: Workspace) throws {
        let legacy = try SQLiteDatabase(path: space.backup.path)
        for statement in shippedVersionOneSchema { try legacy.execute(statement) }
        for (index, content) in contents.enumerated() {
            try legacy.execute(
                "INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', ?, ?, ?, ?, ?)",
                [.text(content), .text(content), .text("h\(index)"), .double(Double(1_700_000_000 + index * 60)), .int(Int64(content.utf8.count))]
            )
        }
        try legacy.execute("CREATE TABLE backup_images(file TEXT PRIMARY KEY, data BLOB NOT NULL) WITHOUT ROWID")
        try legacy.execute("PRAGMA application_id = \(ClipArchive.applicationID)")
        try legacy.execute("PRAGMA user_version = 1")
    }

    @Test func aBackupMadeByAnOlderVersionIsUpgradedOnImport() async throws {
        let space = try Workspace()
        defer { space.remove() }
        try writeVersionOneBackup(["older", "newer"], in: space)
        do {
            let legacy = try SQLiteDatabase(path: space.backup.path)
            try legacy.execute("INSERT INTO lists(name, color, position) VALUES ('Pinned', 'blue', 1)")
            for clipID in [1, 2] { try legacy.execute("INSERT INTO list_items(list_id, clip_id) VALUES (1, \(clipID))") }
        }

        let target = try space.store("target")
        let summary = try await importBackup(space.backup, into: target)

        #expect(summary == ImportSummary(imported: 2, skipped: 0))
        let list = try #require(try target.lists().first)
        #expect(try target.items(matching: ItemQuery(scope: .list(list))).map(\.preview) == ["newer", "older"])
        #expect(try SQLiteDatabase(path: space.backup.path).scalarInt("PRAGMA user_version") == 1, "原文件仍是旧版本")
    }

    /// 旧版本把"report\n"与"report"当成两条;导入时它们先在备份里合并,再与当前库比对,不会带进重复。
    @Test func anOlderBackupsWhitespaceVariantsDoNotDuplicateExistingOrEachOther() async throws {
        let space = try Workspace()
        defer { space.remove() }
        try writeVersionOneBackup(["report\n", "fresh", "fresh\n"], in: space)
        let target = try space.store("target")
        let existing = try target.save(makeDraft("report", date: base + 500))

        let summary = try await importBackup(space.backup, into: target)

        #expect(summary == ImportSummary(imported: 1, skipped: 1))
        #expect(try target.items(matching: ItemQuery()).map(\.preview) == ["report", "fresh\n"], "备份里的两份 fresh 只留最近复制的")
        #expect(try target.fullContent(of: existing) == "report", "当前库里已有的内容保持原样")
    }

    // MARK: - 导出文件与进度

    @Test func exportingOverAnExistingFileReplacesItAndLeavesNoTemporaryFiles() async throws {
        let space = try Workspace()
        defer { space.remove() }
        try Data("stale".utf8).write(to: space.backup)
        let source = try space.store("source")
        _ = try source.save(makeDraft("fresh"))

        _ = try await ClipArchive(store: source).export(to: space.backup)

        #expect(try FileManager.default.contentsOfDirectory(atPath: space.directory.path) == ["test.lyleclip"])
        #expect(try await importBackup(space.backup, into: try space.store("target")).imported == 1)
    }

    @Test func aFailedExportLeavesNothingBehind() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        _ = try source.save(makeDraft("kept"))
        let impossible = space.directory.appendingPathComponent("missing-folder/backup.lyleclip")

        await #expect(throws: (any Error).self) { try await ClipArchive(store: source).export(to: impossible) }

        #expect(try FileManager.default.contentsOfDirectory(atPath: space.directory.path).isEmpty)
    }

    @Test func progressIsReportedPerChunkOfImagesInBothDirections() async throws {
        let space = try Workspace()
        defer { space.remove() }
        let source = try space.store("source")
        for index in 0..<45 { _ = try source.save(makeImageDraft("image \(index)", date: base + Double(index))) }

        var exported: [[Int]] = []
        _ = try await ClipArchive(store: source).export(to: space.backup) { exported.append([$0, $1]) }
        var imported: [[Int]] = []
        let summary = try await importBackup(space.backup, into: try space.store("target")) { imported.append([$0, $1]) }

        #expect(exported == [[20, 45], [40, 45], [45, 45]])
        #expect(imported == exported)
        #expect(summary.imported == 45)
    }
}
