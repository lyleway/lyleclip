import Foundation

/// LyleClip 备份:一个自包含的 SQLite 文件,装着历史、列表(规则与排列)、标题、图片里识别出的文字,以及图片本身。
/// 一个文件就能经隔空投送、U 盘或网盘带到另一台 Mac,在那里并入已有的历史。
@MainActor
struct ClipArchive {
    static let fileExtension = "lyleclip"

    /// 文件头里的标识("CLIP"),用来认出这是 LyleClip 的备份,而不是随便哪个 SQLite 文件。
    static let applicationID: Int64 = 0x434C_4950
    /// 每处理这么多张图片就让出一次主线程,界面保持响应。
    private static let imageChunkSize = 20

    let store: ClipStore

    // MARK: - 导出

    /// 把当前历史连同图片写成备份,返回导出的条目数。
    /// 先写到目标旁边的临时文件,成功后才替换目标:中途失败既不会留下半截备份,也不会毁掉原有的备份。
    func export(to destination: URL, progress: (_ done: Int, _ total: Int) -> Void = { _, _ in }) async throws -> Int {
        let partial = destination.deletingLastPathComponent().appendingPathComponent(".\(UUID().uuidString).partial")
        defer { try? FileManager.default.removeItem(at: partial) }
        try store.db.execute("VACUUM INTO ?", [.text(partial.path)])
        let count = try await embedImages(intoSnapshotAt: partial, progress: progress)
        if FileManager.default.fileExists(atPath: destination.path) {
            _ = try FileManager.default.replaceItemAt(destination, withItemAt: partial)
        } else {
            try FileManager.default.moveItem(at: partial, to: destination)
        }
        return count
    }

    private func embedImages(intoSnapshotAt url: URL, progress: (Int, Int) -> Void) async throws -> Int {
        let snapshot = try SQLiteDatabase(path: url.path)
        try snapshot.execute("PRAGMA application_id = \(Self.applicationID)")
        if store.hasTrash {
            // 回收区是刚删除、还能撤销的内容,不属于备份。VACUUM 让被删内容不残留在文件的空闲页里
            try snapshot.execute("DELETE FROM trashed_clips")
            try snapshot.execute("DELETE FROM trashed_list_items")
            try snapshot.execute("VACUUM")
        }
        try snapshot.execute("CREATE TABLE backup_images(file TEXT PRIMARY KEY, data BLOB NOT NULL) WITHOUT ROWID")
        let files = try snapshot.query("SELECT DISTINCT image_file FROM clips WHERE image_file IS NOT NULL") { $0.text(0) }.compactMap { $0 }
        for start in stride(from: 0, to: files.count, by: Self.imageChunkSize) {
            let end = min(start + Self.imageChunkSize, files.count)
            try snapshot.transaction {
                for file in files[start..<end] {
                    // 图片文件缺失的条目照常导出,界面本来就会显示"图片不可用"
                    guard let data = try? Data(contentsOf: store.imagesDirectory.appendingPathComponent(file)) else { continue }
                    try snapshot.execute("INSERT INTO backup_images(file, data) VALUES (?, ?)", [.text(file), .blob(data)])
                }
            }
            progress(end, files.count)
            await Task.yield()
        }
        return Int(try snapshot.scalarInt("SELECT COUNT(*) FROM clips"))
    }

    // MARK: - 导入

    /// 把备份并入当前历史。沿用当前的历史保留设置:超出数量上限或保留期限的旧内容不会导入,
    /// 而不是导入之后在下一次复制时被悄悄清掉。备份文件本身不会被改动。
    func importBackup(
        from source: URL,
        maxItems: Int,
        retentionDays: Int,
        progress: (_ done: Int, _ total: Int) -> Void = { _, _ in }
    ) async throws -> ImportSummary {
        let workDirectory = FileManager.default.temporaryDirectory
            .appendingPathComponent("lyleclip-backup-\(UUID().uuidString)", isDirectory: true)
        defer { try? FileManager.default.removeItem(at: workDirectory) }
        let copy = try Self.upgradedCopy(of: source, in: workDirectory)

        try store.db.execute("ATTACH DATABASE ? AS backup", [.text(copy.path)])
        defer { try? store.db.execute("DETACH DATABASE backup") }

        let total = try store.backupClipCount()
        let writtenImages = try await extractImages(progress: progress)
        let lastID = try store.newestClipID()
        var merged = 0
        do {
            try store.batch {
                try store.mergeBackup()
                merged = try store.clipCount(after: lastID)
                try store.trim(maxItems: maxItems, retentionDays: retentionDays)
            }
        } catch {
            store.removeUnreferencedImageFiles(writtenImages)
            throw error
        }
        // 裁剪掉的不算,"已导入"才是真正留下的数量
        let imported = try store.clipCount(after: lastID)
        return ImportSummary(imported: imported, skipped: total - imported, leftOutByLimits: merged - imported)
    }

    /// 先于写库把需要的图片写进图片目录(已有的不动):中途失败只会留下几个无人引用的图片(随后清理),
    /// 不会出现指向缺失图片的条目。返回新写入的文件名。
    private func extractImages(progress: (Int, Int) -> Void) async throws -> [String] {
        let directory = store.imagesDirectory
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        let files = try store.backupImageFilesToImport()
            .filter { !FileManager.default.fileExists(atPath: directory.appendingPathComponent($0).path) }
        var written: [String] = []
        do {
            for start in stride(from: 0, to: files.count, by: Self.imageChunkSize) {
                let end = min(start + Self.imageChunkSize, files.count)
                for file in files[start..<end] {
                    guard let data = try store.backupImage(named: file) else { continue }
                    try data.write(to: directory.appendingPathComponent(file), options: .atomic)
                    written.append(file)
                }
                progress(end, files.count)
                await Task.yield()
            }
        } catch {
            store.removeUnreferencedImageFiles(written)
            throw error
        }
        return written
    }

    /// 把备份复制到临时目录并升级到当前结构:升级会写文件,而用户的备份不该被改动;
    /// 结构比当前旧的备份因此也能导入。
    private static func upgradedCopy(of source: URL, in directory: URL) throws -> URL {
        let copy = directory.appendingPathComponent("backup.sqlite")
        do {
            try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
            try FileManager.default.copyItem(at: source, to: copy)
        } catch {
            throw DataTransferError.unreadable
        }
        try validate(copy)
        _ = try ClipStore(databasePath: copy.path, imagesDirectory: directory.appendingPathComponent("Images", isDirectory: true))
        return copy
    }

    private static func validate(_ file: URL) throws {
        do {
            let probe = try SQLiteDatabase(path: file.path)
            guard try probe.scalarInt("PRAGMA application_id") == applicationID,
                  try probe.scalarInt("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'backup_images'") == 1
            else { throw DataTransferError.wrongFormat }
            guard try probe.scalarInt("PRAGMA user_version") <= Int64(ClipStore.schemaVersion) else { throw DataTransferError.newerVersion }
            guard try probe.query("PRAGMA quick_check(1)", map: { $0.text(0) }).first == "ok" else { throw DataTransferError.unreadable }
        } catch let error as DataTransferError {
            throw error
        } catch {
            // 不是 SQLite 文件时,第一条语句就会失败
            throw DataTransferError.wrongFormat
        }
    }
}
