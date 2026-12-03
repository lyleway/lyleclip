import Foundation

/// PasteNow 的历史库(Core Data 生成的 SQLite)的只读快照。
final class PasteNowLibrary: ExternalHistory {
    /// PasteNow 存放历史库的目录(它的 App Group 容器),供选择文件的面板作为起点。
    static var defaultFolder: URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/Group Containers/KAQ3M6FSM7.app.pastenow.PasteNow/Documents", isDirectory: true)
    }

    private static let libraryFileName = "PasteNow.sqlite"
    private static let requiredTables: Set<String> = ["ZPASTEITEM", "ZPASTEITEMDATA", "ZPASTELIST"]
    /// 用户自建的手动列表的类型值;"全部"是另一种类型,智能列表则带有筛选规则。
    private static let manualListType: Int64 = 0

    /// Core Data 二进制属性的首字节:数据就在属性里,还是存放在库旁的独立文件中。
    private enum Storage {
        static let inline: UInt8 = 0x01
        static let external: UInt8 = 0x02
    }

    /// 一条记录原来剪贴板上的一种格式。
    private struct Entry: Decodable {
        let type: String
        let data: Data
    }

    private let snapshot: SQLiteSnapshot
    /// 体积大的数据 Core Data 不放进库里,而是存成库旁隐藏目录里以 UUID 命名的文件。
    private let externalDataDirectory: URL

    /// `source` 可以是历史库文件,也可以是 PasteNow 的数据目录。
    static func open(copying source: URL) async throws -> PasteNowLibrary {
        let library = source.resolvingLibraryFile(named: libraryFileName)
        let storeName = library.deletingPathExtension().lastPathComponent
        return PasteNowLibrary(
            snapshot: try await SQLiteSnapshot.open(copying: library, requiredTables: requiredTables),
            externalDataDirectory: library.deletingLastPathComponent()
                .appendingPathComponent(".\(storeName)_SUPPORT/_EXTERNAL_DATA", isDirectory: true)
        )
    }

    private init(snapshot: SQLiteSnapshot, externalDataDirectory: URL) {
        self.snapshot = snapshot
        self.externalDataDirectory = externalDataDirectory
    }

    func headers() throws -> [ExternalClipHeader] {
        try snapshot.database.query(
            """
            SELECT i.Z_PK, COALESCE(i.ZTIMESTAMP, 0), i.ZAPPBUNDLEID, i.ZTITLE, l.ZNAME
            FROM ZPASTEITEM i
            LEFT JOIN ZPASTELIST l ON l.Z_PK = i.ZLIST AND l.ZLISTTYPE = ? AND l.ZFILTERRULEDATA IS NULL
            ORDER BY 2 DESC, i.Z_PK DESC
            """,
            [.int(Self.manualListType)]
        ) { row in
            ExternalClipHeader(
                id: row.int(0),
                // Core Data 的时间戳以 2001-01-01 为起点
                copiedAt: Date(timeIntervalSinceReferenceDate: row.double(1)),
                bundleID: Self.nonEmpty(row.text(2)),
                title: Self.nonEmpty(row.text(3)),
                listName: Self.nonEmpty(row.text(4))
            )
        }
    }

    func contents(of id: Int64) throws -> [ExternalClipContent] {
        let stored = try snapshot.database.query(
            "SELECT d.ZDATA FROM ZPASTEITEMDATA d JOIN ZPASTEITEM i ON i.ZITEMDATA = d.Z_PK WHERE i.Z_PK = ?", [.int(id)]
        ) { $0.blob(0) }.first ?? nil
        return stored.flatMap(decodeContents) ?? []
    }

    // MARK: - Private

    private static func nonEmpty(_ text: String?) -> String? {
        text.flatMap { $0.isEmpty ? nil : $0 }
    }

    /// 完整数据是经 LZFSE 压缩的二进制属性列表:一组 {type, data},即当时剪贴板上的全部格式。
    private func decodeContents(from stored: Data) -> [ExternalClipContent]? {
        guard let compressed = payload(of: stored),
              let plist = try? (compressed as NSData).decompressed(using: .lzfse) as Data,
              let entries = try? PropertyListDecoder().decode([Entry].self, from: plist)
        else { return nil }
        return entries.map { ExternalClipContent(type: $0.type, data: $0.data) }
    }

    private func payload(of stored: Data) -> Data? {
        let body = Data(stored.dropFirst())
        switch stored.first {
        case Storage.inline:
            return body
        case Storage.external:
            // 引用是以 NUL 结尾的 UUID 字符串;只认合法的 UUID,构造出来的库也无法借此读取别处的文件
            let name = String(decoding: body.prefix { $0 != 0 }, as: UTF8.self)
            guard UUID(uuidString: name) != nil else { return nil }
            let file = externalDataDirectory.appendingPathComponent(name)
            return try? retryingInterruptedCalls { try Data(contentsOf: file) }
        default:
            return nil
        }
    }
}
