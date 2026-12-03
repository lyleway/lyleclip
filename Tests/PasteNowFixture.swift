import Foundation

/// 与真实 PasteNow 历史库同构的夹具:三张表的定义取自真实库(`.schema`),数据的存放方式也与真实库一致——
/// 每条记录的全部剪贴板格式存成"LZFSE 压缩的二进制属性列表",小的直接放在库里(首字节 0x01),
/// 大的存成库旁隐藏目录里以 UUID 命名的文件(库里只留 0x02 + UUID + NUL)。库采用 WAL 模式并关闭自动合并。
final class PasteNowFixture {
    enum Storage {
        case inline, external
    }

    private static let schema = [
        """
        CREATE TABLE ZPASTEITEM ( Z_PK INTEGER PRIMARY KEY, Z_ENT INTEGER, Z_OPT INTEGER, ZCOLORHEX INTEGER, ZCOPYCOUNT INTEGER,
            ZREMOVEDFROMALL INTEGER, ZSYNCED INTEGER, ZAPP INTEGER, ZITEMDATA INTEGER, ZLIST INTEGER, ZTIMESTAMP TIMESTAMP,
            ZUPDATEDATE TIMESTAMP, ZAPPBUNDLEID VARCHAR, ZBASEUNIFORMTYPE VARCHAR, ZCHECKSUM VARCHAR, ZRECORDID VARCHAR,
            ZSECONDARYUNIFORMTYPE VARCHAR, ZTEXT VARCHAR, ZTITLE VARCHAR, ZFILEURLDATA BLOB, ZRECORDDATA BLOB, ZRTFDATA BLOB,
            ZTHUMBNAILIMAGE BLOB, ZURLDATA BLOB, ZTEXTFORMATPOLICY INTEGER, ZSORTORDER INTEGER, ZDIRTYKEYS VARCHAR )
        """,
        """
        CREATE TABLE ZPASTEITEMDATA ( Z_PK INTEGER PRIMARY KEY, Z_ENT INTEGER, Z_OPT INTEGER, ZCOMPRESSED INTEGER, ZSYNCED INTEGER,
            ZPASTEITEM INTEGER, ZUPDATEDATE TIMESTAMP, ZRECORDID VARCHAR, ZDATA BLOB, ZRECORDDATA BLOB, ZDIRTYKEYS VARCHAR )
        """,
        """
        CREATE TABLE ZPASTELIST ( Z_PK INTEGER PRIMARY KEY, Z_ENT INTEGER, Z_OPT INTEGER, ZLISTSTYLE INTEGER, ZLISTTYPE INTEGER,
            ZSORTWEIGHT INTEGER, ZSYNCED INTEGER, ZUPDATEDATE TIMESTAMP, ZNAME VARCHAR, ZRECORDID VARCHAR, ZFILTERRULEDATA BLOB,
            ZRECORDDATA BLOB, ZSORTTYPE INTEGER, ZDIRTYKEYS VARCHAR )
        """,
    ]

    private struct Entry: Encodable {
        let type: String
        let data: Data
    }

    let directory: URL
    var libraryURL: URL { directory.appendingPathComponent("PasteNow.sqlite") }
    var walURL: URL { URL(fileURLWithPath: libraryURL.path + "-wal") }
    var externalDataDirectory: URL { directory.appendingPathComponent(".PasteNow_SUPPORT/_EXTERNAL_DATA", isDirectory: true) }

    private let db: SQLiteDatabase
    private var nextRow: Int64 = 1

    init() throws {
        directory = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-pastenow-fixture-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        db = try SQLiteDatabase(path: directory.appendingPathComponent("PasteNow.sqlite").path)
        try db.execute("PRAGMA journal_mode = WAL")
        try db.execute("PRAGMA wal_autocheckpoint = 0")
        for statement in Self.schema { try db.execute(statement) }
    }

    deinit {
        try? FileManager.default.removeItem(at: directory)
    }

    /// 真实库里"全部"是类型 -1 的列表,手动列表是 0,智能列表带筛选规则。
    @discardableResult
    func addList(_ name: String, type: Int = 0, filterRule: Data? = nil) throws -> Int64 {
        let id = takeRow()
        try db.execute(
            "INSERT INTO ZPASTELIST(Z_PK, ZLISTTYPE, ZNAME, ZFILTERRULEDATA) VALUES (?, ?, ?, ?)",
            [.int(id), .int(Int64(type)), .text(name), SQLValue(filterRule)]
        )
        return id
    }

    /// `timestamp` 是自 2001-01-01 起的秒数,与 Core Data 的存储一致。
    @discardableResult
    func addItem(
        timestamp: Double,
        app: String? = "com.apple.Safari",
        title: String? = nil,
        list: Int64? = nil,
        storage: Storage = .inline,
        _ contents: [String: Data]
    ) throws -> Int64 {
        let payload = try Self.compressedPlist(of: contents)
        switch storage {
        case .inline:
            return try insertItem(timestamp: timestamp, app: app, title: title, list: list, stored: Data([0x01]) + payload)
        case .external:
            let name = UUID().uuidString
            try FileManager.default.createDirectory(at: externalDataDirectory, withIntermediateDirectories: true)
            try payload.write(to: externalDataDirectory.appendingPathComponent(name))
            return try insertItem(
                timestamp: timestamp, app: app, title: title, list: list, stored: Data([0x02]) + Data(name.utf8) + Data([0])
            )
        }
    }

    func addText(_ text: String, timestamp: Double, app: String? = "com.apple.Safari", list: Int64? = nil) throws {
        try addItem(timestamp: timestamp, app: app, list: list, ["public.utf8-plain-text": Data(text.utf8)])
    }

    /// 数据属性原样写入,用来制造损坏、被截断或指向不存在文件的记录。
    @discardableResult
    func addItem(timestamp: Double, storedData: Data) throws -> Int64 {
        try insertItem(timestamp: timestamp, app: nil, title: nil, list: nil, stored: storedData)
    }

    // MARK: - Private

    private static func compressedPlist(of contents: [String: Data]) throws -> Data {
        let encoder = PropertyListEncoder()
        encoder.outputFormat = .binary
        let entries = contents.sorted { $0.key < $1.key }.map { Entry(type: $0.key, data: $0.value) }
        return try (encoder.encode(entries) as NSData).compressed(using: .lzfse) as Data
    }

    private func takeRow() -> Int64 {
        defer { nextRow += 1 }
        return nextRow
    }

    private func insertItem(timestamp: Double, app: String?, title: String?, list: Int64?, stored: Data) throws -> Int64 {
        let itemID = takeRow()
        let dataID = takeRow()
        try db.execute(
            "INSERT INTO ZPASTEITEMDATA(Z_PK, ZCOMPRESSED, ZPASTEITEM, ZDATA) VALUES (?, 1, ?, ?)",
            [.int(dataID), .int(itemID), .blob(stored)]
        )
        try db.execute(
            "INSERT INTO ZPASTEITEM(Z_PK, ZITEMDATA, ZLIST, ZTIMESTAMP, ZAPPBUNDLEID, ZTITLE) VALUES (?, ?, ?, ?, ?, ?)",
            [.int(itemID), .int(dataID), list.map(SQLValue.int) ?? .null, .double(timestamp), SQLValue(app), SQLValue(title)]
        )
        return itemID
    }
}
