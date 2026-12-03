import Foundation

/// 历史里出现过的来源应用,供智能列表的 "From the App" 条件选择。
struct SourceApp: Identifiable, Hashable {
    let bundleID: String
    let name: String

    var id: String { bundleID }
}

/// 列表(手动列表 + 智能列表)与条目归属。
extension ClipStore {
    /// 按最近使用时间排序。
    func sourceApps() throws -> [SourceApp] {
        try db.query(
            """
            SELECT source_bundle_id, MAX(source_name) FROM clips
            WHERE source_bundle_id IS NOT NULL GROUP BY source_bundle_id ORDER BY MAX(date) DESC
            """
        ) { row in
            let bundleID = row.text(0) ?? ""
            return SourceApp(bundleID: bundleID, name: row.text(1) ?? bundleID)
        }
    }

    func lists() throws -> [ClipList] {
        try db.query("SELECT id, name, color, rules FROM lists ORDER BY position, id") { row in
            ClipList(
                id: row.int(0),
                name: row.text(1) ?? "",
                color: ListColor(rawValue: row.text(2) ?? "") ?? .blue,
                // 规则 JSON 损坏时仍按智能列表处理(空规则),避免它悄悄变成手动列表
                rules: row.text(3).map { Self.decodeRules($0) ?? SmartListRules() }
            )
        }
    }

    @discardableResult
    func createList(name: String, color: ListColor, rules: SmartListRules? = nil) throws -> ClipList {
        let position = try db.scalarInt("SELECT COALESCE(MAX(position), 0) + 1 FROM lists")
        try db.execute(
            "INSERT INTO lists(name, color, rules, position) VALUES (?, ?, ?, ?)",
            [.text(name), .text(color.rawValue), SQLValue(Self.encodeRules(rules)), .int(position)]
        )
        let list = ClipList(id: db.lastInsertRowID, name: name, color: color, rules: rules)
        notifyChange()
        return list
    }

    func update(_ list: ClipList) throws {
        try db.execute(
            "UPDATE lists SET name = ?, color = ?, rules = ? WHERE id = ?",
            [.text(list.name), .text(list.color.rawValue), SQLValue(Self.encodeRules(list.rules)), .int(list.id)]
        )
        notifyChange()
    }

    func deleteList(id: Int64) throws {
        try db.execute("DELETE FROM lists WHERE id = ?", [.int(id)])
        notifyChange()
    }

    /// 把列表在标签栏中向左(负数)或向右(正数)移动 `offset` 格,到头就停在两端。
    /// 移动后位置重新编号为连续整数,新建列表(取最大位置加一)因此始终排在最后。
    func moveList(id: Int64, by offset: Int) throws {
        var order = try db.query("SELECT id FROM lists ORDER BY position, id") { $0.int(0) }
        guard let from = order.firstIndex(of: id) else { return }
        let target = min(max(from + offset, 0), order.count - 1)
        guard target != from else { return }
        order.insert(order.remove(at: from), at: target)
        try batch {
            for (position, listID) in order.enumerated() {
                try db.execute("UPDATE lists SET position = ? WHERE id = ?", [.int(Int64(position)), .int(listID)])
            }
            notifyChange()
        }
    }

    /// 一次查询取回一批条目的列表归属,供界面渲染"加入列表"菜单的勾选状态。
    func memberships(of clipIDs: [Int64]) throws -> [Int64: Set<Int64>] {
        guard !clipIDs.isEmpty else { return [:] }
        let placeholders = Array(repeating: "?", count: clipIDs.count).joined(separator: ",")
        let pairs = try db.query(
            "SELECT clip_id, list_id FROM list_items WHERE clip_id IN (\(placeholders))",
            clipIDs.map(SQLValue.int)
        ) { (clip: $0.int(0), list: $0.int(1)) }
        return Dictionary(grouping: pairs, by: \.clip).mapValues { Set($0.map(\.list)) }
    }

    /// 新加入的条目按它自己的时间排位(越新越靠前),与是谁、以什么顺序加入无关。
    func setMembership(clipID: Int64, listID: Int64, isMember: Bool) throws {
        if isMember {
            try db.execute(
                "INSERT OR IGNORE INTO list_items(list_id, clip_id, position) SELECT ?, id, \(Self.dateOrderedPosition) FROM clips WHERE id = ?",
                [.int(listID), .int(clipID)]
            )
        } else {
            try db.execute("DELETE FROM list_items WHERE list_id = ? AND clip_id = ?", [.int(listID), .int(clipID)])
        }
        notifyChange()
    }

    /// 批量把条目加入/移出一个列表,一次事务、一次刷新。
    func setMembership(clipIDs: [Int64], listID: Int64, isMember: Bool) throws {
        try batch {
            for clipID in clipIDs { try setMembership(clipID: clipID, listID: listID, isMember: isMember) }
        }
    }

    // MARK: - 列表内排序

    /// 手动列表里的成员,从上到下。位置相同的新近加入者在前,与列表查询的排序一致。
    func listOrder(of listID: Int64) throws -> [Int64] {
        try db.query("SELECT clip_id FROM list_items WHERE list_id = ? ORDER BY position, clip_id DESC", [.int(listID)]) { $0.int(0) }
    }

    /// 把条目移到同一列表里另一条目的位置,其余条目的相对顺序不变。
    /// 位置随即重新编号为 0…n-1,新加入的条目(位置为负)因此始终排在最上面。
    func moveListItem(clipID: Int64, to targetClipID: Int64, in listID: Int64) throws {
        var order = try listOrder(of: listID)
        guard let from = order.firstIndex(of: clipID), let to = order.firstIndex(of: targetClipID), from != to else { return }
        order.insert(order.remove(at: from), at: to)
        try setListOrder(order, in: listID)
    }

    /// 按给定顺序为列表成员编号;不在列表里的 id 被忽略。
    func setListOrder(_ clipIDs: [Int64], in listID: Int64) throws {
        try batch {
            for (position, clipID) in clipIDs.enumerated() {
                try db.execute(
                    "UPDATE list_items SET position = ? WHERE list_id = ? AND clip_id = ?",
                    [.int(Int64(position)), .int(listID), .int(clipID)]
                )
            }
            notifyChange()
        }
    }

    /// 放弃手动排列,回到"越新越靠前"。
    func sortListByDate(id listID: Int64) throws {
        try db.execute(
            "UPDATE list_items SET position = (SELECT \(Self.dateOrderedPosition) FROM clips WHERE id = list_items.clip_id) WHERE list_id = ?",
            [.int(listID)]
        )
        notifyChange()
    }

    // MARK: - Private

    private static func encodeRules(_ rules: SmartListRules?) -> String? {
        guard let rules else { return nil }
        let encoder = JSONEncoder()
        encoder.outputFormatting = .sortedKeys
        return (try? encoder.encode(rules)).flatMap { String(data: $0, encoding: .utf8) }
    }

    private static func decodeRules(_ json: String) -> SmartListRules? {
        try? JSONDecoder().decode(SmartListRules.self, from: Data(json.utf8))
    }
}
