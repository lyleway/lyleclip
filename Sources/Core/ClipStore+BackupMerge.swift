import Foundation

/// 把备份库并入当前库。备份库必须已升级到当前结构,并以 `backup` 为名 ATTACH 到这个连接上。
extension ClipStore {
    /// 备份里将要导入的条目:内容与当前库不重复(哈希不同;备份自身重复的只取最早一条),且可信。
    /// 备份来自外部文件:内容类型必须是已知类型,图片文件名必须只是个单纯的文件名,不能借 `../` 指向图片目录之外。
    private static var importableBackupClips: String {
        let kinds = ClipKind.allCases.map { "'\($0.rawValue)'" }.joined(separator: ", ")
        return """
        FROM backup.clips b
        WHERE NOT EXISTS (SELECT 1 FROM main.clips m WHERE m.hash = b.hash)
          AND b.id = (SELECT MIN(d.id) FROM backup.clips d WHERE d.hash = b.hash)
          AND b.kind IN (\(kinds))
          AND (b.image_file IS NULL OR (b.image_file NOT IN ('', '.', '..') AND instr(b.image_file, '/') = 0))
        """
    }

    func backupClipCount() throws -> Int {
        Int(try db.scalarInt("SELECT COUNT(*) FROM backup.clips"))
    }

    /// 将要导入的条目所引用的图片文件名。
    func backupImageFilesToImport() throws -> [String] {
        try db.query("SELECT DISTINCT b.image_file \(Self.importableBackupClips) AND b.image_file IS NOT NULL") { $0.text(0) }
            .compactMap { $0 }
    }

    func backupImage(named file: String) throws -> Data? {
        try db.query("SELECT data FROM backup.backup_images WHERE file = ?", [.text(file)]) { $0.blob(0) }.first ?? nil
    }

    /// 并入备份(须在 `batch` 内调用,与随后的裁剪同属一个事务)。
    /// 当前库里已有的内容保持原样,只补上它在备份里所属的列表;列表按名称与规则识别,同名同规则的合并。
    func mergeBackup() throws {
        let columns = Self.clipColumns.dropFirst()
        try db.execute(
            """
            INSERT INTO clips(\(columns.joined(separator: ", ")))
            SELECT \(columns.map { "b.\($0)" }.joined(separator: ", ")) \(Self.importableBackupClips)
            ORDER BY b.date, b.id
            """
        )
        try db.execute(
            """
            INSERT INTO lists(name, color, rules, position)
            SELECT l.name, l.color, l.rules,
                   (SELECT COALESCE(MAX(position), 0) FROM main.lists) + ROW_NUMBER() OVER (ORDER BY l.position, l.id)
            FROM backup.lists l
            WHERE NOT EXISTS (SELECT 1 FROM main.lists m WHERE m.name = l.name AND m.rules IS l.rules)
            """
        )
        try db.execute(
            """
            INSERT OR IGNORE INTO list_items(list_id, clip_id, position)
            SELECT ml.id, mc.id, bi.position
            FROM backup.list_items bi
            JOIN backup.lists bl ON bl.id = bi.list_id
            JOIN backup.clips bc ON bc.id = bi.clip_id
            JOIN main.lists ml ON ml.name = bl.name AND ml.rules IS bl.rules
            JOIN main.clips mc ON mc.hash = bc.hash
            """
        )
        notifyChange()
    }
}
