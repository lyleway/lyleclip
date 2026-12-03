import Foundation
import Testing

@Suite struct ClipStoreTrashTests {
    private let base = Date(timeIntervalSince1970: 1_700_000_000)

    private func imageFileExists(_ store: ClipStore, _ id: Int64) throws -> Bool {
        let item = try #require(try store.item(id: id))
        let url = try #require(store.imageURL(for: item))
        return FileManager.default.fileExists(atPath: url.path)
    }

    @Test func movedItemsLeaveHistoryAndReturnWithOriginalDatesAndLists() throws {
        let store = try makeStore()
        let keep = try store.save(makeDraft("keep", date: base))
        let first = try store.save(makeDraft("first", date: base + 10))
        let second = try store.save(makeDraft("second", date: base + 20))
        let list = try store.createList(name: "Work", color: .blue)
        try store.setMembership(clipID: first, listID: list.id, isMember: true)

        try store.moveToTrash(ids: [first, second])
        #expect(ids(try store.items(matching: ItemQuery())) == [keep])
        #expect(store.hasTrash)

        let restored = try store.restoreFromTrash()
        #expect(restored == [second, first])
        #expect(!store.hasTrash)
        #expect(ids(try store.items(matching: ItemQuery())) == [second, first, keep])
        #expect(try store.item(id: first)?.date == base + 10)
        #expect(try store.memberships(of: [first, second]) == [first: [list.id]])
    }

    @Test func aLaterDeletionReplacesTheEarlierTrash() throws {
        let store = try makeStore()
        let first = try store.save(makeDraft("first"))
        let second = try store.save(makeDraft("second"))

        try store.moveToTrash(ids: [first])
        try store.moveToTrash(ids: [second])
        #expect(try store.restoreFromTrash() == [second])
        #expect(try store.item(id: first) == nil)
    }

    @Test func trashIsEmptiedWhenTheStoreIsReopened() throws {
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-tests-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: directory) }
        let images = directory.appendingPathComponent("Images", isDirectory: true)
        let databasePath = directory.appendingPathComponent("clips.sqlite").path

        do {
            let store = try ClipStore(databasePath: databasePath, imagesDirectory: images)
            let id = try store.save(makeImageDraft("deleted-image"))
            try store.moveToTrash(ids: [id])
            #expect(store.hasTrash)
        }

        let reopened = try ClipStore(databasePath: databasePath, imagesDirectory: images)
        #expect(!reopened.hasTrash)
        #expect(try reopened.restoreFromTrash().isEmpty)
        #expect(try FileManager.default.contentsOfDirectory(atPath: images.path).isEmpty)
    }

    @Test func imageFilesStayWhileTrashedAndGoWhenTheTrashIsEmptied() throws {
        let store = try makeStore()
        let id = try store.save(makeImageDraft("photo"))
        let item = try #require(try store.item(id: id))
        let url = try #require(store.imageURL(for: item))

        try store.moveToTrash(ids: [id])
        #expect(FileManager.default.fileExists(atPath: url.path))

        try store.emptyTrash()
        #expect(!FileManager.default.fileExists(atPath: url.path))
    }

    @Test func aTrashedImageKeepsItsFileWhenTheSameImageIsCopiedAndPrunedAgain() throws {
        let store = try makeStore()
        let original = try store.save(makeImageDraft("same-image"))
        try store.moveToTrash(ids: [original])

        let recopied = try store.save(makeImageDraft("same-image"))
        try store.delete(id: recopied)

        let restored = try store.restoreFromTrash()
        #expect(restored == [original])
        #expect(try imageFileExists(store, original))
    }

    @Test func restoringMergesWithAnItemCopiedAgainMeanwhile() throws {
        let store = try makeStore()
        let list = try store.createList(name: "Snippets", color: .green)
        let original = try store.save(makeDraft("duplicate"))
        try store.setMembership(clipID: original, listID: list.id, isMember: true)
        try store.moveToTrash(ids: [original])

        let recopied = try store.save(makeDraft("duplicate"))
        let restored = try store.restoreFromTrash()

        #expect(restored == [recopied])
        #expect(try store.count(matching: ItemQuery()) == 1)
        #expect(try store.memberships(of: [recopied]) == [recopied: [list.id]])
    }

    @Test func listsDeletedWhileTrashedAreNotRecreated() throws {
        let store = try makeStore()
        let list = try store.createList(name: "Temp", color: .red)
        let id = try store.save(makeDraft("member"))
        try store.setMembership(clipID: id, listID: list.id, isMember: true)
        try store.moveToTrash(ids: [id])
        try store.deleteList(id: list.id)

        #expect(try store.restoreFromTrash() == [id])
        #expect(try store.memberships(of: [id]).isEmpty)
    }

    @Test func clearingHistoryAlsoDiscardsTheTrash() throws {
        let store = try makeStore()
        let id = try store.save(makeDraft("secret"))
        try store.moveToTrash(ids: [id])

        try store.clearHistory()
        #expect(!store.hasTrash)
        #expect(try store.restoreFromTrash().isEmpty)
    }

    /// 备份文件来自外部,库里的图片文件名不可信:只能清理图片目录里的文件,不能借 `../` 够到别处。
    @Test func imageFileNamesFromTheDatabaseCannotReachOutsideTheImagesDirectory() throws {
        let store = try makeStore()
        try FileManager.default.createDirectory(at: store.imagesDirectory, withIntermediateDirectories: true)
        let sentinel = store.imagesDirectory.deletingLastPathComponent()
            .appendingPathComponent("lyleclip-sentinel-\(UUID().uuidString).txt")
        try Data("keep".utf8).write(to: sentinel)
        defer { try? FileManager.default.removeItem(at: sentinel) }
        try store.db.execute(
            "INSERT INTO trashed_clips(kind, content, search_text, hash, date, byte_size, image_file) VALUES ('image', '', '', 'forged', 0, 1, ?)",
            [.text("../" + sentinel.lastPathComponent)]
        )

        try store.emptyTrash()

        #expect(FileManager.default.fileExists(atPath: sentinel.path))
    }

    @Test func trashingMoreItemsThanOneStatementCanHandleStillRoundTrips() throws {
        let store = try makeStore()
        let all = try store.batch { try (0..<1_200).map { try store.save(makeDraft("item \($0)", date: base + Double($0))) } }

        try store.moveToTrash(ids: all)
        #expect(try store.count(matching: ItemQuery()) == 0)
        #expect(try store.restoreFromTrash().count == 1_200)
        #expect(try store.count(matching: ItemQuery()) == 1_200)
    }

    @Test func trashTableMirrorsEveryColumnOfTheClipsTable() throws {
        let store = try makeStore()
        func columns(of table: String) throws -> [String] {
            try store.db.query("PRAGMA table_info(\(table))") { $0.text(1) ?? "" }
        }
        #expect(try columns(of: "clips") == ClipStore.clipColumns)
        #expect(try columns(of: "trashed_clips") == ClipStore.clipColumns)
    }

    @Test func batchedWritesNotifyOnceWhenTheyFinish() throws {
        let store = try makeStore()
        var notifications = 0
        store.onChange = { notifications += 1 }

        let saved = try store.batch { try (0..<5).map { try store.save(makeDraft("batched \($0)")) } }
        #expect(notifications == 1)

        try store.moveToTrash(ids: saved)
        #expect(notifications == 2)
        try store.restoreFromTrash()
        #expect(notifications == 3)
    }

    @Test func aFailedBatchRollsBackEveryWrite() throws {
        struct Abort: Error {}
        let store = try makeStore()
        #expect(throws: Abort.self) {
            try store.batch {
                _ = try store.save(makeDraft("rolled back"))
                throw Abort()
            }
        }
        #expect(try store.count(matching: ItemQuery()) == 0)
        // 回滚后事务状态必须干净,后续写入照常
        _ = try store.save(makeDraft("after"))
        #expect(try store.count(matching: ItemQuery()) == 1)
    }

    @Test func touchingSeveralItemsKeepsTheirRelativeOrder() throws {
        let store = try makeStore()
        let oldest = try store.save(makeDraft("oldest", date: base))
        let middle = try store.save(makeDraft("middle", date: base + 10))
        let newest = try store.save(makeDraft("newest", date: base + 20))
        let other = try store.save(makeDraft("other", date: base + 30))

        // 按粘贴顺序给出:先粘贴 oldest,再粘贴 newest;提前后 newest 仍是最新的一条
        try store.touch(ids: [oldest, newest], at: base + 100)
        #expect(ids(try store.items(matching: ItemQuery())) == [newest, oldest, other, middle])
        #expect(try store.item(id: newest)?.date == base + 100)
    }
}
