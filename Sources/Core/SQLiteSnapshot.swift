import Foundation

/// 另一个应用的 SQLite 库的只读快照。读取的是临时副本,不会触碰原始文件,原应用正在运行也不受影响。
final class SQLiteSnapshot {
    private static let copyAttempts = 3

    let database: SQLiteDatabase
    /// 副本所在的临时目录,实例释放时一并删除。
    let workDirectory: URL

    /// 复制并校验要读完整个库(真实的 PasteNow 库有 200 MB,在繁忙的磁盘上要几秒),所以放到后台线程,调用方的界面不会被卡住。
    /// 快照交回调用方之后只在调用方的线程上使用,不会被两个线程同时访问。
    /// `requiredTables` 缺任何一张,都说明这不是预期的库。
    static func open(copying library: URL, requiredTables: Set<String>) async throws -> SQLiteSnapshot {
        try await Task.detached(priority: .userInitiated) {
            try SQLiteSnapshot(copying: library, requiredTables: requiredTables)
        }.value
    }

    private init(copying library: URL, requiredTables: Set<String>) throws {
        let directory = FileManager.default.temporaryDirectory
            .appendingPathComponent("lyleclip-import-\(UUID().uuidString)", isDirectory: true)
        do {
            database = try Self.openSnapshot(of: library, requiredTables: requiredTables, in: directory)
        } catch {
            try? FileManager.default.removeItem(at: directory)
            throw error
        }
        workDirectory = directory
    }

    deinit {
        try? FileManager.default.removeItem(at: workDirectory)
    }

    /// 复制主库与 WAL(最新的记录可能还在 WAL 里,尚未合并进主库),再校验副本完整。
    /// 不复制 -shm:没有它时 SQLite 会按 WAL 内容重建索引,得到的是最完整的一致视图。
    /// 原应用运行时可能恰好在拷贝期间写入,校验不过就整体重拷。
    private static func openSnapshot(of source: URL, requiredTables: Set<String>, in directory: URL) throws -> SQLiteDatabase {
        let files = FileManager.default
        for attempt in 0..<copyAttempts {
            let folder = directory.appendingPathComponent("\(attempt)", isDirectory: true)
            let copy = folder.appendingPathComponent(source.lastPathComponent)
            do {
                try files.createDirectory(at: folder, withIntermediateDirectories: true)
                try copyFile(from: source, to: copy)
                let wal = URL(fileURLWithPath: source.path + "-wal")
                // WAL 存在却读不到时必须报错,否则会悄悄漏掉最近的记录
                if files.fileExists(atPath: wal.path) {
                    try copyFile(from: wal, to: URL(fileURLWithPath: copy.path + "-wal"))
                }
            } catch {
                throw DataTransferError.unreadable
            }
            guard let db = try? SQLiteDatabase(path: copy.path) else { throw DataTransferError.unreadable }
            guard let tables = try? db.query("SELECT name FROM sqlite_master WHERE type = 'table'", map: { $0.text(0) }),
                  requiredTables.isSubset(of: Set(tables.compactMap { $0 }))
            else { throw DataTransferError.wrongFormat }
            if (try? db.query("PRAGMA quick_check(1)", map: { $0.text(0) }))?.first == "ok" { return db }
        }
        throw DataTransferError.unreadable
    }

    /// 被信号打断时先清掉可能留下的半成品再重来,否则重试会因目标已存在而失败。
    private static func copyFile(from source: URL, to destination: URL) throws {
        try retryingInterruptedCalls {
            try? FileManager.default.removeItem(at: destination)
            try FileManager.default.copyItem(at: source, to: destination)
        }
    }
}
