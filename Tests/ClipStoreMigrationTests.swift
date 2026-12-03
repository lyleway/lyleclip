import Foundation
import Testing

@Suite struct ClipStoreMigrationTests {
    private func makeDirectory() throws -> URL {
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-tests-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        return directory
    }

    @Test func upgradesAVersionOneDatabaseKeepingEveryRowAndList() throws {
        let directory = try makeDirectory()
        defer { try? FileManager.default.removeItem(at: directory) }
        let path = directory.appendingPathComponent("clips.sqlite").path

        do {
            let legacy = try SQLiteDatabase(path: path)
            for statement in shippedVersionOneSchema { try legacy.execute(statement) }
            // 三条内容按时间递增,列表成员以乱序写入:旧版本列表里"最近复制的在前"
            for (index, word) in ["older", "hello", "newer"].enumerated() {
                try legacy.execute(
                    "INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', '\(word)', '\(word)\n', 'h\(index)', \(1_700_000_000 + index * 60), 5)"
                )
            }
            try legacy.execute("INSERT INTO lists(name, color, position) VALUES ('Pinned', 'blue', 1)")
            for clipID in [2, 3, 1] { try legacy.execute("INSERT INTO list_items(list_id, clip_id) VALUES (1, \(clipID))") }
            try legacy.execute("PRAGMA user_version = 1")
        }

        let store = try ClipStore(databasePath: path, imagesDirectory: directory.appendingPathComponent("Images"))
        #expect(try store.db.scalarInt("PRAGMA user_version") == ClipStore.schemaVersion)
        #expect(try store.fullContent(of: 2) == "hello")
        let list = try #require(try store.lists().first)
        #expect(list.name == "Pinned")
        #expect(try store.memberships(of: [2]) == [2: [1]])
        #expect(ids(try store.items(matching: ItemQuery(scope: .list(list)))) == [3, 2, 1])

        // 升级后新增的能力可用:回收区、识别文字、列表内排序
        try store.moveToTrash(ids: [2])
        #expect(try store.restoreFromTrash() == [2])
        try store.moveListItem(clipID: 1, to: 3, in: list.id)
        #expect(ids(try store.items(matching: ItemQuery(scope: .list(list)))) == [1, 3, 2])
    }

    /// 版本 1~3 的哈希把首尾空白也算进内容:"report""report\n"" report " 当时是三条互不相干的记录。
    @Test func upgradingMergesEntriesThatDifferOnlyInSurroundingWhitespace() throws {
        let directory = try makeDirectory()
        defer { try? FileManager.default.removeItem(at: directory) }
        let path = directory.appendingPathComponent("clips.sqlite").path
        let images = directory.appendingPathComponent("Images")
        let base = 1_700_000_000.0
        try FileManager.default.createDirectory(at: images, withIntermediateDirectories: true)
        for file in ["same.png", "same.jpg"] { try Data([1]).write(to: images.appendingPathComponent(file)) }

        do {
            let legacy = try SQLiteDatabase(path: path)
            for statement in shippedVersionOneSchema { try legacy.execute(statement) }
            // id 1~3 是同一段文字的三份(3 最近复制),5 只有一份但带换行,6 是图片
            let rows: [(kind: String, content: String, title: String?, offset: Double)] = [
                ("text", "report", "Weekly", 0), ("text", "report\n", nil, 60), ("text", " report ", nil, 120),
                ("text", "other", nil, 90), ("text", "standalone\n", nil, 180), ("image", "", nil, 30),
            ]
            for (index, row) in rows.enumerated() {
                try legacy.execute(
                    "INSERT INTO clips(kind, content, search_text, title, hash, date, byte_size) VALUES (?, ?, ?, ?, ?, ?, 1)",
                    [.text(row.kind), .text(row.content), .text(row.content), SQLValue(row.title), .text("legacy-\(index + 1)"), .double(base + row.offset)]
                )
            }
            // id 7、8:哈希相同、文件名不同的两张图。升级也要把它们并成一条,否则唯一索引建不起来
            for (file, offset) in [("same.png", 40.0), ("same.jpg", 50.0)] {
                try legacy.execute(
                    "INSERT INTO clips(kind, content, search_text, hash, date, image_file, byte_size) VALUES ('image', '', '', 'same-image', ?, ?, 1)",
                    [.double(base + offset), .text(file)]
                )
            }
            try legacy.execute("INSERT INTO lists(name, color, position) VALUES ('Pinned', 'blue', 1), ('Later', 'green', 2)")
            for (listID, clipID) in [(1, 1), (2, 2), (2, 5)] { try legacy.execute("INSERT INTO list_items(list_id, clip_id) VALUES (\(listID), \(clipID))") }
            try legacy.execute("PRAGMA user_version = 1")
        }

        let store = try ClipStore(databasePath: path, imagesDirectory: images)

        #expect(try store.db.scalarInt("PRAGMA user_version") == ClipStore.schemaVersion)
        #expect(ids(try store.items(matching: ItemQuery())) == [5, 3, 4, 8, 6], "同一内容只剩最近复制的那条")
        #expect(FileManager.default.fileExists(atPath: images.appendingPathComponent("same.jpg").path), "留下的那张图的文件还在")
        #expect(!FileManager.default.fileExists(atPath: images.appendingPathComponent("same.png").path), "被并掉的那张图的文件随之清理")
        #expect(try store.fullContent(of: 3) == " report ", "留下的是最近复制的那份原文")
        #expect(try store.item(id: 3)?.title == "Weekly", "被并掉的那条的标题并入")
        #expect(ids(try store.items(matching: ItemQuery(search: "weekly"))) == [3])
        let lists = try store.lists()
        #expect(try store.memberships(of: [3, 5]) == [3: [lists[0].id, lists[1].id], 5: [lists[1].id]], "列表归属并入留下的这条")
        #expect(ids(try store.items(matching: ItemQuery(scope: .list(lists[1])))) == [5, 3], "列表里仍按各自的位置排")
        #expect(try store.clipID(hash: ClipBuilder.hash(kind: .text, content: "report")) == 3)
        #expect(try store.clipID(hash: ClipBuilder.hash(kind: .text, content: "standalone")) == 5, "没有变体的条目也按新规则重算")
        #expect(try store.clipID(hash: "legacy-6") == 6, "图片的哈希不动")
        #expect(throws: SQLiteError.self) {
            try store.db.execute(
                "INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', 'x', 'x', 'legacy-6', 0, 1)"
            )
        }

        let reopened = try ClipStore(databasePath: path, imagesDirectory: images)
        #expect(ids(try reopened.items(matching: ItemQuery())) == [5, 3, 4, 8, 6], "已升级的库再次打开不再改动")
    }

    @Test func aDatabaseFromANewerVersionIsOpenedAsIs() throws {
        let directory = try makeDirectory()
        defer { try? FileManager.default.removeItem(at: directory) }
        let path = directory.appendingPathComponent("clips.sqlite").path
        let images = directory.appendingPathComponent("Images")

        do {
            let store = try ClipStore(databasePath: path, imagesDirectory: images)
            _ = try store.save(makeDraft("written by this version"))
            try store.db.execute("PRAGMA user_version = 99")
        }

        let reopened = try ClipStore(databasePath: path, imagesDirectory: images)
        #expect(try reopened.db.scalarInt("PRAGMA user_version") == 99)
        #expect(try reopened.count(matching: ItemQuery()) == 1)
    }

    @Test func aFreshDatabaseIsCreatedAtTheLatestVersion() throws {
        let store = try makeStore()
        #expect(try store.db.scalarInt("PRAGMA user_version") == ClipStore.schemaVersion)
    }

    /// 条目级固定(版本 5)已经取消:升级去掉固定列与它的索引,条目、列表与回收区原样可用。
    @Test func upgradingAVersionFiveDatabaseDropsTheItemPinColumnAndKeepsEverythingElse() throws {
        let directory = try makeDirectory()
        defer { try? FileManager.default.removeItem(at: directory) }
        let path = directory.appendingPathComponent("clips.sqlite").path
        let images = directory.appendingPathComponent("Images")
        let base = Date(timeIntervalSince1970: 1_700_000_000)
        var saved: [Int64] = []

        do {
            let store = try ClipStore(databasePath: path, imagesDirectory: images)
            saved = try ["first", "second", "third"].enumerated().map { index, word in
                try store.save(makeDraft(word, date: base + Double(index) * 10))
            }
            try store.setMembership(clipID: saved[0], listID: try store.createList(name: "Saved", color: .blue).id, isMember: true)
            // 还原成版本 5 的结构,并让最早的一条带着固定时刻
            for statement in [
                "ALTER TABLE clips ADD COLUMN pinned_at REAL",
                "ALTER TABLE trashed_clips ADD COLUMN pinned_at REAL",
                "CREATE INDEX clips_listing ON clips(pinned_at DESC, date DESC, id DESC)",
                "UPDATE clips SET pinned_at = \(base.timeIntervalSince1970 + 100) WHERE id = \(saved[0])",
                "PRAGMA user_version = 5",
            ] { try store.db.execute(statement) }
        }

        let store = try ClipStore(databasePath: path, imagesDirectory: images)

        func columns(of table: String) throws -> [String] {
            try store.db.query("PRAGMA table_info(\(table))") { $0.text(1) ?? "" }
        }
        #expect(try store.db.scalarInt("PRAGMA user_version") == ClipStore.schemaVersion)
        #expect(try columns(of: "clips") == ClipStore.clipColumns)
        #expect(try columns(of: "trashed_clips") == ClipStore.clipColumns)
        #expect(try store.db.scalarInt("SELECT COUNT(*) FROM sqlite_master WHERE name = 'clips_listing'") == 0)
        #expect(ids(try store.items(matching: ItemQuery())) == Array(saved.reversed()), "固定过的条目回到按复制时间的位置")
        #expect(try store.fullContent(of: saved[1]) == "second")
        #expect(try store.memberships(of: [saved[0]]).count == 1, "列表归属保留")

        try store.moveToTrash(ids: [saved[0]])
        #expect(try store.restoreFromTrash() == [saved[0]], "回收区仍可撤销删除")
        #expect(try store.db.query("PRAGMA integrity_check") { $0.text(0) } == ["ok"])
    }
}
