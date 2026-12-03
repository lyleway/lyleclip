import Foundation

/// 同一内容在库里只有一条:内容身份就是 `ClipBuilder.hash`,由 `clips_hash_unique` 索引兜底。
extension ClipStore {
    /// 整理存量数据时一次读取的行数:大库分批读,不会把所有文本同时读进内存。
    private static let scanChunkSize = 50

    /// 把条目 `victim` 并入 `survivor` 后删除它:所属列表并入(`survivor` 已在的列表保持原位,
    /// 其余沿用 `victim` 的位置),`survivor` 没有标题时沿用 `victim` 的,时间取两者中较新的。
    /// 图片文件由调用方在事务提交后清理。
    func mergeDuplicate(_ victim: Int64, into survivor: Int64) throws {
        try db.execute(
            "INSERT OR IGNORE INTO list_items(list_id, clip_id, position) SELECT list_id, ?, position FROM list_items WHERE clip_id = ?",
            [.int(survivor), .int(victim)]
        )
        let titles = try db.query("SELECT id, title FROM clips WHERE id IN (?, ?)", [.int(victim), .int(survivor)]) {
            (id: $0.int(0), title: $0.text(1))
        }
        let survivorTitle = titles.first { $0.id == survivor }?.title
        if survivorTitle == nil, let victimTitle = titles.first(where: { $0.id == victim })?.title {
            try setTitle(victimTitle, for: survivor)
        }
        try db.execute(
            "UPDATE clips SET date = MAX(date, (SELECT date FROM clips WHERE id = ?)) WHERE id = ?",
            [.int(victim), .int(survivor)]
        )
        // 归属行由外键级联删除,已在上面并入
        try db.execute("DELETE FROM clips WHERE id = ?", [.int(victim)])
        notifyChange()
    }

    /// 让每一条的哈希都等于它当前的内容身份,身份相同的并成一条,留下最近复制的那份(含它的原文)。
    /// 此前的哈希把首尾空白也算进了内容,仅这点不同的条目被当成了不同内容。
    /// 每条最终的哈希就是它所在组的身份,不同组身份互异,所以之后建唯一索引不会失败。
    /// 升级数据库时调用,须在事务内。返回被并掉的条目引用过的图片文件名,文件要等事务提交后再清理。
    func normalizeIdentities() throws -> [String] {
        var entriesByIdentity: [String: [(id: Int64, date: Double, imageFile: String?)]] = [:]
        var staleHashes: [Int64: String] = [:]
        var lastID: Int64 = 0
        while true {
            let rows = try db.query(
                "SELECT id, kind, hash, date, image_file, content FROM clips WHERE id > ? ORDER BY id LIMIT ?",
                [.int(lastID), .int(Int64(Self.scanChunkSize))]
            ) {
                (id: $0.int(0), kind: ClipKind(rawValue: $0.text(1) ?? ""), hash: $0.text(2) ?? "", date: $0.double(3),
                 imageFile: $0.text(4), content: $0.text(5) ?? "")
            }
            guard let last = rows.last else { break }
            lastID = last.id
            for row in rows {
                // 图片的哈希来自图片数据,无从按文字重算,以存下的为准
                let identity: String
                if let kind = row.kind, kind != .image {
                    identity = ClipBuilder.hash(kind: kind, content: row.content)
                } else {
                    identity = row.hash
                }
                entriesByIdentity[identity, default: []].append((row.id, row.date, row.imageFile))
                if identity != row.hash { staleHashes[row.id] = identity }
            }
        }
        var orphanedFiles: [String] = []
        for var entries in entriesByIdentity.values where entries.count > 1 {
            entries.sort { ($0.date, $0.id) > ($1.date, $1.id) }
            for victim in entries.dropFirst() {
                try mergeDuplicate(victim.id, into: entries[0].id)
                staleHashes[victim.id] = nil
                if let file = victim.imageFile { orphanedFiles.append(file) }
            }
        }
        for (id, hash) in staleHashes {
            try db.execute("UPDATE clips SET hash = ? WHERE id = ?", [.text(hash), .int(id)])
        }
        return orphanedFiles
    }
}
