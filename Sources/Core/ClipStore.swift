import Foundation

/// 剪贴板历史的持久层:SQLite 存元数据与文本,图片落盘为文件。
/// 非线程安全,约定只在主线程使用(采集与界面都在主线程)。
final class ClipStore {
    static let previewLength = 2_000
    private static let searchTextLength = 20_000

    /// 同模块的 ClipStore 扩展也需要访问。
    let db: SQLiteDatabase
    let imagesDirectory: URL
    /// 任何写操作成功后触发,界面据此刷新。批量写入(`batch`)期间合并为结束时的一次。
    var onChange: (() -> Void)?

    private var batchDepth = 0
    private var hasPendingChange = false

    /// 打开库的身份。`owner` 是应用自己:启动时负责迁移结构、清理回收区。
    /// `guest` 是与运行中的应用共用同一个库的其他进程(命令行):只读写数据,这两件事不归它做,
    /// 否则它会抹掉应用里还能撤销的删除,或在应用没有察觉时改动结构。
    enum Access {
        case owner, guest
    }

    init(databasePath: String, imagesDirectory: URL, access: Access = .owner) throws {
        db = try SQLiteDatabase(path: databasePath, createIfMissing: access == .owner)
        self.imagesDirectory = imagesDirectory
        switch access {
        case .owner:
            try migrate()
            // 回收区只服务于当次运行内的"撤销删除",不跨启动保留已删除的内容
            try emptyTrash()
        case .guest:
            try verifySchemaVersion()
        }
    }

    /// 生产入口:数据库与图片放在同一目录。访客不创建目录,库不存在就打开失败。
    static func open(directory: URL, access: Access = .owner) throws -> ClipStore {
        if access == .owner { try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true) }
        return try ClipStore(
            databasePath: directory.appendingPathComponent("clips.sqlite").path,
            imagesDirectory: directory.appendingPathComponent("Images", isDirectory: true),
            access: access
        )
    }

    // MARK: - 写入

    /// 相同内容(哈希相同)只保留一条,重复复制等于把它提到最前。
    @discardableResult
    func save(_ draft: ClipDraft) throws -> Int64 {
        let id: Int64
        if let existing = try clipID(hash: draft.hash) {
            try refresh(existing, with: draft)
            id = existing
        } else {
            id = try insert(draft)
        }
        notifyChange()
        return id
    }

    /// 导入用:库里已有相同内容时保持原样(不改日期与来源),返回 nil。
    func insertIfAbsent(_ draft: ClipDraft) throws -> Int64? {
        guard try clipID(hash: draft.hash) == nil else { return nil }
        let id = try insert(draft)
        notifyChange()
        return id
    }

    func clipID(hash: String) throws -> Int64? {
        try db.query("SELECT id FROM clips WHERE hash = ? LIMIT 1", [.text(hash)]) { $0.int(0) }.first
    }

    /// 除 `id` 这一条之外,哈希相同的条目。
    func clipID(hash: String, excluding id: Int64) throws -> Int64? {
        try db.query("SELECT id FROM clips WHERE hash = ? AND id != ? LIMIT 1", [.text(hash), .int(id)]) { $0.int(0) }.first
    }

    /// 目前最大的条目 id,没有条目时为 0。之后新增的条目 id 都比它大(AUTOINCREMENT),
    /// 导入据此区分"这次新增的"与原有的。
    func newestClipID() throws -> Int64 {
        try db.scalarInt("SELECT COALESCE(MAX(id), 0) FROM clips")
    }

    /// id 大于 `id` 的全部条目 id,从小到大。
    func clipIDs(after id: Int64) throws -> [Int64] {
        try db.query("SELECT id FROM clips WHERE id > ? ORDER BY id", [.int(id)]) { $0.int(0) }
    }

    /// id 大于 `id` 的条目数;不指定时就是全部条目数。
    func clipCount(after id: Int64 = 0) throws -> Int {
        Int(try db.scalarInt("SELECT COUNT(*) FROM clips WHERE id > ?", [.int(id)]))
    }

    /// 把多次写入合并成一个事务和一次界面刷新。可嵌套,只有最外层开启事务。
    func batch<T>(_ body: () throws -> T) throws -> T {
        guard batchDepth == 0 else { return try body() }
        batchDepth += 1
        defer {
            batchDepth -= 1
            if hasPendingChange {
                hasPendingChange = false
                onChange?()
            }
        }
        return try db.transaction(body)
    }

    func notifyChange() {
        if batchDepth > 0 { hasPendingChange = true } else { onChange?() }
    }

    /// 粘贴后把条目提到最前。`ids` 按粘贴顺序给出,提前后保持这个先后顺序:最后一条最新。
    /// 相邻条目相差 1 毫秒,足以排出先后又不会让时间显示出现偏差。
    func touch(ids: [Int64], at date: Date = .now) throws {
        let newest = date.timeIntervalSince1970
        try batch {
            for (offset, id) in ids.reversed().enumerated() {
                try db.execute("UPDATE clips SET date = ? WHERE id = ?", [.double(newest - Double(offset) * 0.001), .int(id)])
            }
        }
    }

    func setTitle(_ title: String?, for id: Int64) throws {
        let normalized = title?.trimmingCharacters(in: .whitespacesAndNewlines)
        let title = normalized?.isEmpty == false ? normalized : nil
        let row = try db.query("SELECT content, ocr_text FROM clips WHERE id = ?", [.int(id)]) {
            (content: $0.text(0) ?? "", recognized: $0.text(1))
        }.first
        guard let row else { return }
        try db.execute(
            "UPDATE clips SET title = ?, search_text = ? WHERE id = ?",
            [SQLValue(title), .text(Self.searchText(content: row.content, title: title, recognizedText: row.recognized)), .int(id)]
        )
        notifyChange()
    }

    /// 编辑文本:内容变了,类型、哈希、搜索文本都要重算,原有的富文本也不再对应,一并丢弃。
    /// 改成了与另一条相同的内容时,两条并成这一条(沿用它的 id,界面上的选中不丢),而不是并存两条。
    func setText(_ text: String, for id: Int64) throws {
        guard let item = try item(id: id), Self.isTextual(item.kind) else { return }
        let kind = ContentClassifier.classify(text)
        let hash = ClipBuilder.hash(kind: kind, content: text)
        try batch {
            if let other = try clipID(hash: hash, excluding: id) { try mergeDuplicate(other, into: id) }
            // 并入时可能沿用了另一条的标题,搜索文本按合并后的标题算
            let title = try self.item(id: id)?.title
            try db.execute(
                "UPDATE clips SET kind = ?, content = ?, search_text = ?, hash = ?, byte_size = ?, rtf = NULL, html = NULL WHERE id = ?",
                [
                    .text(kind.rawValue), .text(text), .text(Self.searchText(content: text, title: title)),
                    .text(hash), .int(Int64(text.utf8.count)), .int(id),
                ]
            )
            notifyChange()
        }
    }

    func delete(id: Int64) throws {
        try deleteRows(where: "id = ?", [.int(id)])
    }

    /// 清空历史,但保留已加入手动列表的条目。清空是彻底的,回收区一并清掉,不再提供撤销。
    func clearHistory() throws {
        try emptyTrash()
        try deleteRows(where: "id NOT IN (SELECT clip_id FROM list_items)")
    }

    /// 按数量与天数裁剪历史;0 表示该项不限。加入手动列表的条目视为用户主动保存,永不清理。
    func trim(maxItems: Int, retentionDays: Int, now: Date = .now) throws {
        let unlisted = "id NOT IN (SELECT clip_id FROM list_items)"
        if maxItems > 0 {
            try deleteRows(
                where: "\(unlisted) AND id NOT IN (SELECT id FROM clips ORDER BY date DESC, id DESC LIMIT ?)",
                [.int(Int64(maxItems))]
            )
        }
        guard retentionDays > 0 else { return }
        let cutoff = now.addingTimeInterval(-Double(retentionDays) * 86_400).timeIntervalSince1970
        try deleteRows(where: "\(unlisted) AND date < ?", [.double(cutoff)])
    }

    // MARK: - 读取

    func item(id: Int64) throws -> ClipItem? {
        try db.query(Self.selectItem + " WHERE c.id = ?", [.int(id)], map: Self.readItem).first
    }

    func items(matching query: ItemQuery, now: Date = .now) throws -> [ClipItem] {
        let parts = Self.queryParts(for: query, now: now)
        let sql = Self.selectItem + parts.join + parts.whereClause + " ORDER BY \(parts.orderBy) LIMIT ?"
        return try db.query(sql, parts.params + [.int(Int64(query.limit))], map: Self.readItem)
    }

    func count(matching query: ItemQuery, now: Date = .now) throws -> Int {
        let parts = Self.queryParts(for: query, now: now)
        return Int(try db.scalarInt("SELECT COUNT(*) FROM clips c" + parts.join + parts.whereClause, parts.params))
    }

    func fullContent(of id: Int64) throws -> String? {
        try db.query("SELECT content FROM clips WHERE id = ?", [.int(id)]) { $0.text(0) }.first ?? nil
    }

    func richData(of id: Int64) throws -> RichPasteboardData? {
        try db.query("SELECT rtf, html FROM clips WHERE id = ?", [.int(id)]) {
            RichPasteboardData(rtf: $0.blob(0), html: $0.blob(1))
        }.first
    }

    func imageURL(for item: ClipItem) -> URL? {
        item.imageFile.map { imagesDirectory.appendingPathComponent($0) }
    }

    // MARK: - Internal

    /// 搜索列预先小写化:SQLite 的 lower() 只处理 ASCII,在 Swift 侧处理才能正确匹配所有语言。
    static func searchText(content: String, title: String?, recognizedText: String? = nil) -> String {
        var text = String(content.prefix(searchTextLength)) + "\n" + (title ?? "")
        if let recognizedText { text += "\n" + recognizedText }
        return text.lowercased()
    }

    /// 删除的是条目行;图片文件只在没有任何行(含回收区)再引用时才移除。
    /// 文件名来自数据库,而备份文件里的内容不可信:只认单纯的文件名,不能借 `../` 删到图片目录之外。
    func removeUnreferencedImageFiles(_ names: [String]) {
        for name in names where Self.isPlainFileName(name) {
            let referenced = (try? db.scalarInt(
                """
                SELECT EXISTS(SELECT 1 FROM clips WHERE image_file = ?1)
                    OR EXISTS(SELECT 1 FROM trashed_clips WHERE image_file = ?1)
                """,
                [.text(name)]
            )) ?? 1
            if referenced == 0 { try? FileManager.default.removeItem(at: imagesDirectory.appendingPathComponent(name)) }
        }
    }

    // MARK: - Private

    /// 单纯的文件名:非空,不是 `.` 或 `..`,不含路径分隔符。
    private static func isPlainFileName(_ name: String) -> Bool {
        !name.isEmpty && name != "." && name != ".." && !name.contains("/")
    }

    private static let selectItem = """
        SELECT c.id, c.kind, substr(c.content, 1, \(previewLength)), c.title, c.source_bundle_id,
               c.source_name, c.date, c.image_file, c.byte_size FROM clips c
        """

    private static func readItem(_ row: SQLRow) -> ClipItem {
        ClipItem(
            id: row.int(0),
            kind: ClipKind(rawValue: row.text(1) ?? "") ?? .text,
            preview: row.text(2) ?? "",
            title: row.text(3),
            sourceBundleID: row.text(4),
            sourceName: row.text(5),
            date: Date(timeIntervalSince1970: row.double(6)),
            imageFile: row.text(7),
            byteSize: Int(row.int(8))
        )
    }

    private struct QueryParts {
        var join = ""
        var conditions: [String] = []
        var params: [SQLValue] = []
        /// 默认最近复制的在前;手动列表按用户排好的位置。
        var orderBy = "c.date DESC, c.id DESC"

        var whereClause: String { conditions.isEmpty ? "" : " WHERE " + conditions.joined(separator: " AND ") }
    }

    /// 参数顺序必须与 SQL 文本中 `?` 出现的顺序一致:JOIN 在最前,其后依次是范围条件、类型条件、时间条件,最后是搜索词。
    private static func queryParts(for query: ItemQuery, now: Date) -> QueryParts {
        var parts = QueryParts()
        if case .list(let list) = query.scope {
            if let rules = list.rules {
                if let predicate = rules.predicate(now: now) {
                    parts.conditions.append(predicate.clause)
                    parts.params += predicate.params
                }
            } else {
                parts.join = " JOIN list_items li ON li.clip_id = c.id AND li.list_id = ?"
                parts.params.append(.int(list.id))
                parts.orderBy = "li.position, c.id DESC"
            }
        }
        if let kind = query.kind {
            parts.conditions.append("c.kind = ?")
            parts.params.append(.text(kind.rawValue))
        }
        if let since = query.since {
            parts.conditions.append("c.date >= ?")
            parts.params.append(.double(since.timeIntervalSince1970))
        }
        for term in query.search.lowercased().split(whereSeparator: \.isWhitespace) {
            parts.conditions.append("instr(c.search_text, ?) > 0")
            parts.params.append(.text(String(term)))
        }
        return parts
    }

    private static func isTextual(_ kind: ClipKind) -> Bool {
        kind == .text || kind == .link || kind == .code || kind == .color
    }

    private func insert(_ draft: ClipDraft) throws -> Int64 {
        let imageFile = try draft.imageData.map { try writeImage($0, name: "\(draft.hash).\(draft.imageExtension ?? "png")") }
        try db.execute(
            """
            INSERT INTO clips(kind, content, search_text, hash, source_bundle_id, source_name, date, image_file, rtf, html, byte_size)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            """,
            [
                .text(draft.kind.rawValue), .text(draft.content), .text(Self.searchText(content: draft.content, title: nil)),
                .text(draft.hash), SQLValue(draft.sourceBundleID), SQLValue(draft.sourceName),
                .double(draft.date.timeIntervalSince1970), SQLValue(imageFile), SQLValue(draft.rtf), SQLValue(draft.html),
                .int(Int64(draft.imageData?.count ?? draft.content.utf8.count)),
            ]
        )
        return db.lastInsertRowID
    }

    /// 同一内容再次复制:提到最前并更新来源。内容只在首尾空白上与库里这份不同时(终端多带的换行等),
    /// 换成刚复制的这一份,之后粘贴出来的就是用户最近一次复制的样子;标题与所属列表不变。
    private func refresh(_ id: Int64, with draft: ClipDraft) throws {
        try db.execute(
            """
            UPDATE clips SET date = ?, source_bundle_id = COALESCE(?, source_bundle_id),
                             source_name = COALESCE(?, source_name) WHERE id = ?
            """,
            [.double(draft.date.timeIntervalSince1970), SQLValue(draft.sourceBundleID), SQLValue(draft.sourceName), .int(id)]
        )
        let stored = try db.query("SELECT content = ?, title FROM clips WHERE id = ?", [.text(draft.content), .int(id)]) {
            (isSame: $0.int(0) == 1, title: $0.text(1))
        }.first
        guard let stored, !stored.isSame else { return }
        try db.execute(
            "UPDATE clips SET content = ?, search_text = ?, byte_size = ?, rtf = ?, html = ? WHERE id = ?",
            [
                .text(draft.content), .text(Self.searchText(content: draft.content, title: stored.title)),
                .int(Int64(draft.content.utf8.count)), SQLValue(draft.rtf), SQLValue(draft.html), .int(id),
            ]
        )
    }

    private func writeImage(_ data: Data, name: String) throws -> String {
        try FileManager.default.createDirectory(at: imagesDirectory, withIntermediateDirectories: true)
        try data.write(to: imagesDirectory.appendingPathComponent(name), options: .atomic)
        return name
    }

    private func deleteRows(where condition: String, _ params: [SQLValue] = []) throws {
        let files = try db.query("SELECT image_file FROM clips WHERE \(condition) AND image_file IS NOT NULL", params) { $0.text(0) }
        try db.execute("DELETE FROM clips WHERE \(condition)", params)
        let removedRows = db.changes
        removeUnreferencedImageFiles(files.compactMap { $0 })
        if removedRows > 0 { notifyChange() }
    }
}
