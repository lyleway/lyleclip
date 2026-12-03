import Foundation

/// 与真实 Maccy 2.x 历史库同构的夹具:两张表的定义取自真实库(`.schema`),采用 WAL 模式并关闭自动合并,
/// 写入的数据只存在于 -wal 文件里,正是 Maccy 运行时的状态。
final class MaccyFixture {
    private static let schema = [
        """
        CREATE TABLE ZHISTORYITEM ( Z_PK INTEGER PRIMARY KEY, Z_ENT INTEGER, Z_OPT INTEGER, ZNUMBEROFCOPIES INTEGER,
            ZFIRSTCOPIEDAT TIMESTAMP, ZLASTCOPIEDAT TIMESTAMP, ZAPPLICATION VARCHAR, ZPIN VARCHAR, ZTITLE VARCHAR )
        """,
        "CREATE TABLE ZHISTORYITEMCONTENT ( Z_PK INTEGER PRIMARY KEY, Z_ENT INTEGER, Z_OPT INTEGER, ZITEM INTEGER, ZTYPE VARCHAR, ZVALUE BLOB )",
        "CREATE INDEX ZHISTORYITEMCONTENT_ZITEM_INDEX ON ZHISTORYITEMCONTENT (ZITEM)",
    ]

    let directory: URL
    var libraryURL: URL { directory.appendingPathComponent("Storage.sqlite") }
    var walURL: URL { URL(fileURLWithPath: libraryURL.path + "-wal") }

    private let db: SQLiteDatabase
    private var nextItem: Int64 = 1

    init() throws {
        directory = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-maccy-fixture-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        db = try SQLiteDatabase(path: directory.appendingPathComponent("Storage.sqlite").path)
        try db.execute("PRAGMA journal_mode = WAL")
        try db.execute("PRAGMA wal_autocheckpoint = 0")
        for statement in Self.schema { try db.execute(statement) }
    }

    deinit {
        try? FileManager.default.removeItem(at: directory)
    }

    /// `copiedAt` 是自 2001-01-01 起的秒数,与 SwiftData 的存储一致。
    @discardableResult
    func addItem(
        copiedAt: Double,
        app: String? = "com.apple.Safari",
        pin: String? = nil,
        _ contents: [String: Data]
    ) throws -> Int64 {
        let id = nextItem
        nextItem += 1
        try db.execute(
            "INSERT INTO ZHISTORYITEM(Z_PK, ZNUMBEROFCOPIES, ZFIRSTCOPIEDAT, ZLASTCOPIEDAT, ZAPPLICATION, ZPIN) VALUES (?, 1, ?, ?, ?, ?)",
            [.int(id), .double(copiedAt), .double(copiedAt), SQLValue(app), SQLValue(pin)]
        )
        for (type, data) in contents.sorted(by: { $0.key < $1.key }) {
            try db.execute("INSERT INTO ZHISTORYITEMCONTENT(ZITEM, ZTYPE, ZVALUE) VALUES (?, ?, ?)", [.int(id), .text(type), .blob(data)])
        }
        return id
    }

    func addText(_ text: String, copiedAt: Double, app: String? = "com.apple.Safari", pin: String? = nil) throws {
        try addItem(copiedAt: copiedAt, app: app, pin: pin, ["public.utf8-plain-text": Data(text.utf8)])
    }
}
