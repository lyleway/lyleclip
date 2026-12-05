import Foundation
import SQLite3
import Testing

/// 命令行打不开或用不了历史库时,给用户的说明与退出码。
@MainActor @Suite struct CLIOpenStoreTests {
    private func makeDirectory() throws -> URL {
        let directory = TestArtifacts.reserveDirectory()
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        return directory
    }

    private func unavailable(_ directory: URL) -> CLIError? {
        do { _ = try CLIRunner.openSharedStore(in: directory) } catch let error as CLIError { return error }
        catch { return nil }
        return nil
    }

    // MARK: - 打开

    @Test func aMissingHistoryTellsToOpenTheAppOnce() throws {
        let expected = CLIError.databaseUnavailable("No LyleClip history found. Open LyleClip once, then try again.")
        #expect(unavailable(TestArtifacts.reserveDirectory()) == expected)
        #expect(unavailable(try makeDirectory()) == expected, "目录在、库不在,也是一样")
    }

    @Test func aHistoryOfAnotherVersionTellsWhatToDo() throws {
        let newer = try makeDirectory()
        _ = try ClipStore.open(directory: newer)
        try SQLiteDatabase(path: newer.appendingPathComponent("clips.sqlite").path).execute("PRAGMA user_version = \(ClipStore.schemaVersion + 1)")
        #expect(unavailable(newer) == .databaseUnavailable("The history was saved by a newer version of LyleClip. Update LyleClip, then try again."))

        let older = try makeDirectory()
        let legacy = try SQLiteDatabase(path: older.appendingPathComponent("clips.sqlite").path)
        for statement in shippedVersionOneSchema { try legacy.execute(statement) }
        try legacy.execute("PRAGMA user_version = 1")
        #expect(unavailable(older) == .databaseUnavailable("The history needs to be upgraded. Open LyleClip once, then try again."))
    }

    @Test func aFileThatIsNotAHistoryIsReportedWithoutTheStatement() throws {
        let directory = try makeDirectory()
        try Data(repeating: 0x41, count: 4_096).write(to: directory.appendingPathComponent("clips.sqlite"))
        let error = try #require(unavailable(directory))
        #expect(error.exitCode == 4)
        #expect(error.message.hasPrefix("The history can't be opened: "))
        #expect(!error.message.contains("PRAGMA"), "数据库语句不是用户该读的东西")
    }

    @Test func aHealthyHistoryOpensAsAGuest() throws {
        let directory = try makeDirectory()
        let owner = try ClipStore.open(directory: directory)
        try owner.save(makeDraft("hello"))
        let guest = try CLIRunner.openSharedStore(in: directory)
        #expect(try guest.count(matching: ItemQuery()) == 1)
    }

    // MARK: - 数据库出错

    @Test func aBlockedWriterIsBusyAndAnythingElseIsNot() throws {
        let path = try makeDirectory().appendingPathComponent("busy.sqlite").path
        let holder = try SQLiteDatabase(path: path)
        try holder.execute("BEGIN IMMEDIATE")
        let waiter = try SQLiteDatabase(path: path)
        try waiter.execute("PRAGMA busy_timeout = 0")

        let blocked = #expect(throws: SQLiteError.self) { try waiter.execute("BEGIN IMMEDIATE") }
        #expect(blocked?.isBusy == true)
        let syntax = #expect(throws: SQLiteError.self) { try waiter.execute("SELEKT 1") }
        #expect(syntax?.isBusy == false)
    }

    @Test func aBusyHistoryAsksToTryAgainAndHidesTheStatement() throws {
        let rig = try CLIRig()
        let busy = SQLiteError(message: "database is locked", sql: "BEGIN IMMEDIATE", code: SQLITE_BUSY)
        #expect(rig.runner { throw busy }.run(["add", "x"]) == CLIResult(
            errorOutput: "lyleclip: LyleClip is busy with the history. Try again in a moment.\n", exitCode: 4
        ))
    }

    @Test func otherDatabaseErrorsKeepOnlyTheReason() throws {
        let rig = try CLIRig()
        let broken = SQLiteError(message: "disk I/O error", sql: "SELECT secret FROM clips", code: SQLITE_IOERR)
        #expect(rig.runner { throw broken }.run(["search"]) == CLIResult(
            errorOutput: "lyleclip: Something went wrong: disk I/O error.\n", exitCode: 1
        ))
        #expect(CLIRunner.cliError(for: broken, whenOpening: true) == .databaseUnavailable("The history can't be opened: disk I/O error."))
    }
}
