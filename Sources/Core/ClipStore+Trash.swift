import Foundation

/// 回收区:只保留最近一次删除的那一批条目(含列表归属),供"撤销删除"。
/// 条目被移入回收区后从历史里消失,图片文件原样保留,还原时无需重新生成。
extension ClipStore {
    /// SQLite 变量个数有上限,删除再多条目也按这个大小分批执行。
    private static let chunkSize = 500

    var hasTrash: Bool {
        ((try? db.scalarInt("SELECT EXISTS(SELECT 1 FROM trashed_clips)")) ?? 0) == 1
    }

    /// 移入回收区。更早的回收内容在此时被永久清除,所以撤销只针对最近一次删除。
    func moveToTrash(ids: [Int64]) throws {
        guard !ids.isEmpty else { return }
        let columns = Self.clipColumns.joined(separator: ", ")
        let orphanedFiles: [String] = try batch {
            let orphaned = try purgeTrashRows()
            for start in stride(from: 0, to: ids.count, by: Self.chunkSize) {
                let chunk = Array(ids[start..<min(start + Self.chunkSize, ids.count)])
                let marks = Array(repeating: "?", count: chunk.count).joined(separator: ",")
                let params = chunk.map(SQLValue.int)
                try db.execute("INSERT INTO trashed_clips(\(columns)) SELECT \(columns) FROM clips WHERE id IN (\(marks))", params)
                try db.execute(
                    """
                    INSERT INTO trashed_list_items(list_id, clip_id, position)
                    SELECT list_id, clip_id, position FROM list_items WHERE clip_id IN (\(marks))
                    """,
                    params
                )
                // list_items 中的归属行由外键级联删除
                try db.execute("DELETE FROM clips WHERE id IN (\(marks))", params)
            }
            notifyChange()
            return orphaned
        }
        removeUnreferencedImageFiles(orphanedFiles)
    }

    /// 还原回收区的全部条目,返回它们现在在历史里的 id(按时间从新到旧)。
    /// 回收期间同内容又被复制过时不重复插入,归属并入那一条。
    @discardableResult
    func restoreFromTrash() throws -> [Int64] {
        let columns = Self.clipColumns.joined(separator: ", ")
        return try batch {
            try db.execute(
                """
                INSERT INTO clips(\(columns)) SELECT \(columns) FROM trashed_clips t
                WHERE NOT EXISTS (SELECT 1 FROM clips c WHERE c.hash = t.hash)
                """
            )
            try db.execute(
                """
                INSERT OR IGNORE INTO list_items(list_id, clip_id, position)
                SELECT tl.list_id, c.id, tl.position FROM trashed_list_items tl
                JOIN trashed_clips t ON t.id = tl.clip_id
                JOIN clips c ON c.hash = t.hash
                JOIN lists l ON l.id = tl.list_id
                """
            )
            let restored = try db.query(
                "SELECT c.id FROM clips c WHERE c.hash IN (SELECT hash FROM trashed_clips) ORDER BY c.date DESC, c.id DESC"
            ) { $0.int(0) }
            try db.execute("DELETE FROM trashed_clips")
            try db.execute("DELETE FROM trashed_list_items")
            notifyChange()
            return restored
        }
    }

    /// 永久清除回收区。
    func emptyTrash() throws {
        let orphaned = try batch { try purgeTrashRows() }
        removeUnreferencedImageFiles(orphaned)
    }

    // MARK: - Private

    /// 清空回收区的行,返回它们引用过的图片文件名;文件要等事务提交后再删。
    private func purgeTrashRows() throws -> [String] {
        let files = try db.query("SELECT DISTINCT image_file FROM trashed_clips WHERE image_file IS NOT NULL") { $0.text(0) }
        try db.execute("DELETE FROM trashed_clips")
        try db.execute("DELETE FROM trashed_list_items")
        return files.compactMap { $0 }
    }
}
