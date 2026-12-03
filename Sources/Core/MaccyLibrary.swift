import Foundation

/// Maccy 2.x 历史库(SwiftData 生成的 SQLite)的只读快照。
final class MaccyLibrary: ExternalHistory {
    /// Maccy 存放历史库的目录,供选择文件的面板作为起点。
    static var defaultFolder: URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/Containers/org.p0deje.Maccy/Data/Library/Application Support/Maccy", isDirectory: true)
    }

    private static let requiredTables: Set<String> = ["ZHISTORYITEM", "ZHISTORYITEMCONTENT"]

    private let snapshot: SQLiteSnapshot
    /// Maccy 里置顶的条目归入这个列表名下。
    private let pinnedListName: String

    /// `source` 可以是历史库文件,也可以是 Maccy 的数据目录。
    static func open(copying source: URL, pinnedListName: String) async throws -> MaccyLibrary {
        let library = source.resolvingLibraryFile(named: "Storage.sqlite")
        let snapshot = try await SQLiteSnapshot.open(copying: library, requiredTables: requiredTables)
        return MaccyLibrary(snapshot: snapshot, pinnedListName: pinnedListName)
    }

    private init(snapshot: SQLiteSnapshot, pinnedListName: String) {
        self.snapshot = snapshot
        self.pinnedListName = pinnedListName
    }

    func headers() throws -> [ExternalClipHeader] {
        try snapshot.database.query(
            "SELECT Z_PK, COALESCE(ZLASTCOPIEDAT, ZFIRSTCOPIEDAT, 0), ZAPPLICATION, ZPIN FROM ZHISTORYITEM ORDER BY 2 DESC, Z_PK DESC"
        ) { [pinnedListName] row in
            ExternalClipHeader(
                id: row.int(0),
                // SwiftData/Core Data 的时间戳以 2001-01-01 为起点
                copiedAt: Date(timeIntervalSinceReferenceDate: row.double(1)),
                bundleID: row.text(2).flatMap { $0.isEmpty ? nil : $0 },
                // Maccy 的标题是它按内容自动生成的菜单文字,不是用户起的名字
                title: nil,
                listName: (row.text(3) ?? "").isEmpty ? nil : pinnedListName
            )
        }
    }

    func contents(of id: Int64) throws -> [ExternalClipContent] {
        try snapshot.database.query("SELECT ZTYPE, ZVALUE FROM ZHISTORYITEMCONTENT WHERE ZITEM = ?", [.int(id)]) { row in
            ExternalClipContent(type: row.text(0) ?? "", data: row.blob(1) ?? Data())
        }
    }
}
