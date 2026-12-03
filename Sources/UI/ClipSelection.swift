import Foundation

/// 面板列表的选择状态:光标(最后操作的那条)、锚点(⇧ 扩选的起点)和多选集合。
/// 与界面无关的纯逻辑,所有变更都要给出当前列表顺序,因为"范围"与"最近的邻居"都取决于它。
struct ClipSelection: Equatable {
    private(set) var cursor: Int64?
    /// 多选集合,包含光标项;为空表示只选了光标这一条。
    private(set) var marked: Set<Int64> = []
    private var anchor: Int64?

    var isMultiple: Bool { marked.count > 1 }
    var count: Int { marked.isEmpty ? (cursor == nil ? 0 : 1) : marked.count }

    func contains(_ id: Int64) -> Bool {
        marked.isEmpty ? id == cursor : marked.contains(id)
    }

    /// 选中项,按列表顺序排列。
    func ids(in order: [Int64]) -> [Int64] {
        marked.isEmpty ? cursor.map { [$0] } ?? [] : order.filter(marked.contains)
    }

    /// 单选;传 nil 清空一切选择。
    mutating func select(_ id: Int64?) {
        cursor = id
        anchor = id
        marked = []
    }

    /// ⌘ 点击:把一条加入或移出多选。只剩一条时回到单选。
    mutating func toggle(_ id: Int64, in order: [Int64]) {
        var set = marked.isEmpty ? Set(cursor.map { [$0] } ?? []) : marked
        if set.contains(id) { set.remove(id) } else { set.insert(id) }
        anchor = id
        let newCursor = set.contains(id) ? id : order.first(where: set.contains)
        collapse(set, cursor: newCursor ?? id)
    }

    /// ⇧ 点击 / ⇧↑↓:选中锚点到 `id` 之间的全部条目;锚点保持不动,方向反过来选区随之收缩。
    mutating func extend(to id: Int64, in order: [Int64]) {
        let start = anchor ?? cursor ?? id
        guard let from = order.firstIndex(of: start), let to = order.firstIndex(of: id) else {
            select(id)
            return
        }
        anchor = start
        collapse(Set(order[min(from, to)...max(from, to)]), cursor: id)
    }

    mutating func selectAll(in order: [Int64]) {
        guard let first = order.first else { return }
        let keepCursor = cursor.flatMap { order.contains($0) ? $0 : nil }
        anchor = anchor ?? keepCursor ?? first
        collapse(Set(order), cursor: keepCursor ?? first)
    }

    /// 选中给定的这些条目(忽略不在列表里的),光标落在列表中最靠前的一条。
    mutating func select(many ids: [Int64], in order: [Int64]) {
        let present = order.filter(ids.contains)
        guard let first = present.first else { return }
        anchor = first
        collapse(Set(present), cursor: first)
    }

    /// 保留光标,放弃多选。
    mutating func clearMarks() {
        marked = []
        anchor = cursor
    }

    /// 列表刷新后丢弃已经不存在的条目;光标没了就落到最靠前的幸存者,都没了就落到列表第一条。
    mutating func prune(to order: [Int64]) {
        let present = Set(order)
        let survivors = marked.intersection(present)
        let cursorSurvives = cursor.map(present.contains) ?? false
        if !cursorSurvives {
            cursor = order.first(where: survivors.contains) ?? order.first
        }
        if anchor.map(present.contains) != true { anchor = cursor }
        marked = survivors.count > 1 ? survivors : []
    }

    // MARK: - Private

    private mutating func collapse(_ set: Set<Int64>, cursor newCursor: Int64) {
        cursor = newCursor
        marked = set.count > 1 ? set : []
    }
}
