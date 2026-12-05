import Foundation
import Testing

/// 命令行以访客身份与运行中的应用共用同一个库:两边的连接各自独立,互不打扰。
@Suite struct ClipStoreGuestAccessTests {
    private final class Failures: @unchecked Sendable {
        private let lock = NSLock()
        private var messages: [String] = []

        func record(_ error: Error) { lock.withLock { messages.append("\(error)") } }
        var all: [String] { lock.withLock { messages } }
    }

    private func makeDirectory() throws -> URL {
        let directory = TestArtifacts.reserveDirectory()
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        return directory
    }

    private func databasePath(in directory: URL) -> String {
        directory.appendingPathComponent("clips.sqlite").path
    }

    @Test func aGuestSeesTheOwnersHistoryAndTheOwnerSeesWhatTheGuestWrites() throws {
        let directory = try makeDirectory()
        let owner = try ClipStore.open(directory: directory)
        try owner.save(makeDraft("from the app"))

        let guest = try ClipStore.open(directory: directory, access: .guest)
        #expect(try guest.items(matching: ItemQuery()).map(\.preview) == ["from the app"])
        try guest.save(makeDraft("from the command line"))
        #expect(try owner.count(matching: ItemQuery()) == 2)
    }

    @Test func openingAsGuestKeepsTheTrashThatOpeningAsOwnerWouldEmpty() throws {
        let directory = try makeDirectory()
        let owner = try ClipStore.open(directory: directory)
        let id = try owner.save(makeDraft("deleted a moment ago"))
        try owner.moveToTrash(ids: [id])
        #expect(owner.hasTrash)

        _ = try ClipStore.open(directory: directory, access: .guest)
        #expect(owner.hasTrash, "应用里的「撤销删除」不能被命令行抹掉")
        #expect(try owner.restoreFromTrash() == [id])

        try owner.moveToTrash(ids: [id])
        _ = try ClipStore.open(directory: directory)
        #expect(!owner.hasTrash, "应用自己启动时才清理回收区")
    }

    @Test func aGuestRefusesAnOlderDatabaseAndDoesNotUpgradeIt() throws {
        let directory = try makeDirectory()
        let path = databasePath(in: directory)
        do {
            let legacy = try SQLiteDatabase(path: path)
            for statement in shippedVersionOneSchema { try legacy.execute(statement) }
            try legacy.execute("PRAGMA user_version = 1")
        }
        #expect(throws: ClipStore.SchemaMismatch(isNewerThanThisVersion: false)) {
            try ClipStore.open(directory: directory, access: .guest)
        }
        #expect(try SQLiteDatabase(path: path).scalarInt("PRAGMA user_version") == 1, "迁移是应用的事")
    }

    @Test func aGuestRefusesADatabaseFromANewerVersion() throws {
        let directory = try makeDirectory()
        _ = try ClipStore.open(directory: directory)
        try SQLiteDatabase(path: databasePath(in: directory)).execute("PRAGMA user_version = \(ClipStore.schemaVersion + 1)")
        #expect(throws: ClipStore.SchemaMismatch(isNewerThanThisVersion: true)) {
            try ClipStore.open(directory: directory, access: .guest)
        }
    }

    @Test func aGuestDoesNotCreateAMissingHistory() throws {
        let missing = TestArtifacts.reserveDirectory()
        #expect(throws: (any Error).self) { try ClipStore.open(directory: missing, access: .guest) }
        #expect(!FileManager.default.fileExists(atPath: missing.path), "访客不创建目录")

        let empty = try makeDirectory()
        #expect(throws: (any Error).self) { try ClipStore.open(directory: empty, access: .guest) }
        #expect(!FileManager.default.fileExists(atPath: databasePath(in: empty)), "也不创建一个空库")
    }

    @Test func aGuestsDeletesStillCascadeToLists() throws {
        let directory = try makeDirectory()
        let owner = try ClipStore.open(directory: directory)
        let id = try owner.save(makeDraft("in a list"))
        let list = try owner.createList(name: "Keep", color: .blue)
        try owner.setMembership(clipID: id, listID: list.id, isMember: true)

        let guest = try ClipStore.open(directory: directory, access: .guest)
        try guest.delete(id: id)
        #expect(try owner.memberships(of: [id]).isEmpty, "访客的连接同样开着外键,不留下指向已删条目的成员记录")
    }

    @Test func aWriterWaitsForAnotherConnectionsTransactionInsteadOfFailing() throws {
        let directory = try makeDirectory()
        let owner = try ClipStore.open(directory: directory)
        let guest = try ClipStore.open(directory: directory, access: .guest)

        try owner.db.execute("BEGIN IMMEDIATE")
        DispatchQueue.global().asyncAfter(deadline: .now() + 0.3) { try? owner.db.execute("COMMIT") }
        let started = ContinuousClock.now
        try guest.save(makeDraft("written while the app held the lock"))
        let waited = ContinuousClock.now - started

        #expect(waited >= .milliseconds(250), "访客等应用提交完,而不是立刻报数据库被锁")
        #expect(try owner.count(matching: ItemQuery()) == 1)
    }

    @Test func twoConnectionsWritingAtTheSameTimeLoseNothing() throws {
        let directory = try makeDirectory()
        let owner = try ClipStore.open(directory: directory)
        let guest = try ClipStore.open(directory: directory, access: .guest)
        let failures = Failures()
        let group = DispatchGroup()

        for (store, label) in [(owner, "app"), (guest, "cli")] {
            DispatchQueue.global().async(group: group) {
                for index in 0..<150 {
                    do {
                        // 命令行的写法:查重与写入在同一个事务里
                        _ = try store.batch { try store.save(makeDraft("\(label) \(index)")) }
                    } catch {
                        failures.record(error)
                    }
                }
            }
        }
        group.wait()

        #expect(failures.all.isEmpty, "并发写入失败:\(failures.all.prefix(3))")
        #expect(try owner.count(matching: ItemQuery()) == 300)
    }

    @Test func theSameContentWrittenByBothSidesAtOnceStaysOneClip() throws {
        let directory = try makeDirectory()
        let owner = try ClipStore.open(directory: directory)
        let guest = try ClipStore.open(directory: directory, access: .guest)
        let failures = Failures()
        let group = DispatchGroup()

        for store in [owner, guest] {
            DispatchQueue.global().async(group: group) {
                for index in 0..<100 {
                    do { _ = try store.batch { try store.save(makeDraft("shared \(index)")) } } catch { failures.record(error) }
                }
            }
        }
        group.wait()

        #expect(failures.all.isEmpty, "\(failures.all.prefix(3))")
        #expect(try owner.count(matching: ItemQuery()) == 100, "相同内容只有一条")
    }
}
