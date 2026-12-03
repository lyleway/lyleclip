import Foundation
import Testing

@Suite struct SQLiteSnapshotTests {
    @Test func theTemporaryCopyIsRemovedWhenTheSnapshotIsReleased() async throws {
        let fixture = try MaccyFixture()
        try fixture.addText("temporary", copiedAt: 700_000_000)

        var copyDirectory: URL?
        do {
            let snapshot = try await SQLiteSnapshot.open(copying: fixture.libraryURL, requiredTables: ["ZHISTORYITEM"])
            copyDirectory = snapshot.workDirectory
            #expect(try snapshot.database.scalarInt("SELECT COUNT(*) FROM ZHISTORYITEM") == 1)
            #expect(FileManager.default.fileExists(atPath: snapshot.workDirectory.path))
        }
        let removed = try #require(copyDirectory)
        #expect(!FileManager.default.fileExists(atPath: removed.path))
    }

    @Test func aMissingTableMeansItIsNotTheExpectedLibrary() async throws {
        let fixture = try MaccyFixture()

        await #expect(throws: DataTransferError.wrongFormat) {
            try await SQLiteSnapshot.open(copying: fixture.libraryURL, requiredTables: ["ZHISTORYITEM", "ZSOMETHINGELSE"])
        }
    }

    @Test func aMissingFileIsReportedAsUnreadable() async {
        let missing = FileManager.default.temporaryDirectory.appendingPathComponent("missing-\(UUID().uuidString).sqlite")

        await #expect(throws: DataTransferError.unreadable) {
            try await SQLiteSnapshot.open(copying: missing, requiredTables: [])
        }
    }
}
