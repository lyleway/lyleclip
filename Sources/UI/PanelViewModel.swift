import Foundation
import Observation

@MainActor @Observable
final class PanelViewModel {
    let store: ClipStore
    let settings: SettingsStore
    @ObservationIgnored var actions = PanelActions()

    private(set) var items: [ClipItem] = []
    private(set) var lists: [ClipList] = []
    private(set) var itemCount = 0
    private(set) var memberships: [Int64: Set<Int64>] = [:]
    private(set) var scope: ListScope = .all
    /// 只看某一种类型;nil 为不限。每次唤出面板都回到不限:否则 ↩ 粘贴的就不再是最近一次复制的内容。
    private(set) var kindFilter: ClipKind?

    var searchText = "" {
        didSet {
            guard searchText != oldValue else { return }
            selection.clearMarks()
            resetPaging()
            reload()
        }
    }
    /// 光标项:预览、滚动定位与单条操作都以它为准。
    var selectedID: Int64? {
        get { selection.cursor }
        set { selection.select(newValue) }
    }
    private(set) var selection = ClipSelection()
    /// 选中卡片在面板坐标系中的位置,预览窗口据此对齐箭头。
    var selectedCardFrame: CGRect?
    var isPreviewing = false
    var isRecordingPaused = false
    /// 最近一次删除的条目数,供页脚显示"撤销"。撤销、再次唤出面板或清空历史后归零。
    private(set) var lastDeletedCount = 0
    /// 递增即请求搜索框重新获得焦点。
    private(set) var focusToken = 0
    /// 固定后面板留在屏幕上:点击别处、粘贴、拷贝都不会收起它,直到取消固定。不持久化,每次启动都是未固定。
    private(set) var isPinned = false
    /// 自动粘贴已开启却没有辅助功能权限:不提示的话,按下 ↩ 后用户只会看到面板关闭而没有任何粘贴。
    private(set) var needsAccessibilityGrant = false

    /// 距离已加载列表末尾还剩多少张卡片时就预取下一页,滚动到底之前新内容已经就绪。
    private static let prefetchDistance = 30
    /// 当前已加载的条目上限:接近末尾时按页增长,查询变化时回到第一页。
    private var loadedLimit = ItemQuery.pageSize

    init(store: ClipStore, settings: SettingsStore) {
        self.store = store
        self.settings = settings
        store.onChange = { [weak self] in
            // onChange 在 store 写操作内同步触发,下一个 runloop 周期再刷新,避免在写入过程中重入
            Task { @MainActor in self?.reload() }
        }
        reload()
    }

    // MARK: - 数据

    func reload() {
        do {
            lists = try store.lists()
            if case .list(let current) = scope {
                scope = lists.first { $0.id == current.id }.map(ListScope.list) ?? .all
            }
            let query = ItemQuery(search: searchText, scope: scope, kind: kindFilter, limit: loadedLimit)
            items = try store.items(matching: query)
            itemCount = try store.count(matching: query)
            memberships = try store.memberships(of: items.map(\.id))
            selection.prune(to: items.map(\.id))
            if items.isEmpty { isPreviewing = false }
        } catch {
            Log.error("reload failed: \(error)")
        }
    }

    func showScope(_ newScope: ListScope) {
        scope = newScope
        selection.select(nil)
        resetPaging()
        reload()
    }

    /// ⌃⇥ / ⌃⇧⇥:按标签栏的顺序(全部 → 各列表)循环切换,首尾相接。没有列表时无事可做。
    func cycleScope(by offset: Int) {
        guard !lists.isEmpty else { return }
        showScope(Self.cycle([ListScope.all] + lists.map(ListScope.list), from: scope, by: offset))
    }

    func showKind(_ kind: ClipKind?) {
        guard kind != kindFilter else { return }
        kindFilter = kind
        selection.select(nil)
        resetPaging()
        reload()
    }

    /// ⌥⇥ / ⌥⇧⇥:按筛选菜单的顺序(不限 → 各类型)循环切换,首尾相接。
    func cycleKind(by offset: Int) {
        showKind(Self.cycle(ClipKind.filterChoices, from: kindFilter, by: offset))
    }

    /// 可见卡片的下标接近已加载列表末尾,且库里还有更多条目时,追加一页。
    /// 重复调用是安全的:追加后末尾离得更远,不会再次触发。
    func loadMoreIfNeeded(visibleIndex index: Int) {
        guard index >= items.count - Self.prefetchDistance, items.count < itemCount else { return }
        loadedLimit += ItemQuery.pageSize
        reload()
    }

    /// 每次唤出面板:先采集剪贴板,清空搜索与类型筛选、选中第一条、请求搜索框焦点。保留上次查看的列表。
    func prepareForShow() {
        actions.captureClipboard()
        refreshAccessibilityHint()
        resetPaging()
        searchText = ""
        kindFilter = nil
        isPreviewing = false
        lastDeletedCount = 0
        selection.select(nil)
        reload()
        focusToken += 1
    }

    /// 固定的面板常驻屏幕,用户在系统设置里授权回来后,提示条要能随之更新,不必等下一次唤出。
    func refreshAccessibilityHint() {
        needsAccessibilityGrant = settings.settings.autoPaste && !actions.isAccessibilityGranted()
    }

    // MARK: - 选择

    var columns: Int { settings.settings.listStyle == .grid ? 2 : 1 }
    var selectedItem: ClipItem? { items.first { $0.id == selectedID } }

    /// 操作的目标:多选时是全部选中项(列表顺序),否则是光标所在的那一条。
    var selectedItems: [ClipItem] {
        selection.isMultiple ? items.filter { selection.contains($0.id) } : selectedItem.map { [$0] } ?? []
    }

    func isSelected(_ item: ClipItem) -> Bool { selection.contains(item.id) }

    /// 右键菜单的作用对象:在多选范围内右键作用于全部选中项,在范围外右键只作用于这一条。
    func contextTargets(for item: ClipItem) -> [ClipItem] {
        selection.isMultiple && selection.contains(item.id) ? selectedItems : [item]
    }

    func select(_ item: ClipItem) { selection.select(item.id) }
    func toggleSelection(of item: ClipItem) { selection.toggle(item.id, in: items.map(\.id)) }
    func extendSelection(to item: ClipItem) { selection.extend(to: item.id, in: items.map(\.id)) }

    /// 点击一张卡片:⇧ 扩选、⌘ 增减;不带修饰键时单击只选中(预览与键盘操作都以选中项为准),双击才粘贴,与 ↩ 相同。
    /// 双击只粘贴被点的这一条:第一下点击已经把多选收拢到它身上。
    func click(_ item: ClipItem, count: Int, shift: Bool = false, command: Bool = false) {
        if shift {
            extendSelection(to: item)
        } else if command {
            toggleSelection(of: item)
        } else {
            select(item)
            if count >= 2 { paste(item) }
        }
    }

    /// ⌘A:选中当前查询下的全部条目,包括还没翻到的页。
    func selectAll() {
        guard itemCount > 0 else { return }
        if items.count < itemCount {
            loadedLimit = itemCount
            reload()
        }
        selection.selectAll(in: items.map(\.id))
    }

    func moveSelection(by offset: Int, extending: Bool = false) {
        guard !items.isEmpty else { return }
        let current = items.firstIndex { $0.id == selectedID } ?? (offset > 0 ? -1 : items.count)
        let target = min(max(current + offset, 0), items.count - 1)
        if extending {
            selection.extend(to: items[target].id, in: items.map(\.id))
        } else {
            selection.select(items[target].id)
        }
        // 键盘跳转时目标卡片可能没有经过预取触发点,这里补上
        loadMoreIfNeeded(visibleIndex: target)
    }

    func togglePreview() {
        isPreviewing = selectedItem != nil && !isPreviewing
    }

    func previewPayload() -> PreviewPayload? {
        guard isPreviewing, let item = selectedItem else { return nil }
        let text = (try? store.fullContent(of: item.id)) ?? item.preview
        return PreviewPayload(item: item, text: text, imageURL: store.imageURL(for: item))
    }

    /// 图片识别出的文字,右键菜单据此决定出现哪些动作;没有识别出文字(或还没识别完)为 nil。
    func recognizedText(of item: ClipItem) -> String? {
        guard item.kind == .image, let text = try? store.recognizedText(of: item.id), !text.isEmpty else { return nil }
        return text
    }

    /// Esc 逐层退出:预览 → 多选 → 搜索 → 离开面板(固定的面板只交还键盘焦点,不收起)。
    func handleEscape() {
        if isPreviewing {
            isPreviewing = false
        } else if selection.isMultiple {
            selection.clearMarks()
        } else if !searchText.isEmpty {
            searchText = ""
        } else {
            actions.dismiss()
        }
    }

    func requestSearchFocus() { focusToken += 1 }

    // MARK: - 固定

    func togglePin() { isPinned.toggle() }

    // MARK: - 删除与撤销

    func delete(_ item: ClipItem) { delete([item]) }

    func deleteSelected() { delete(selectedItems) }

    /// 删除进入回收区,可用 `undoDelete` 还原。删除后选中最靠前那条被删条目原来的位置。
    func delete(_ targets: [ClipItem]) {
        guard !targets.isEmpty else { return }
        let removed = Set(targets.map(\.id))
        let position = items.firstIndex { removed.contains($0.id) }
        guard run("delete items", { try store.moveToTrash(ids: Array(removed)) }) else { return }
        lastDeletedCount = removed.count
        selection.select(nil)
        reload()
        if let position, !items.isEmpty { selectedID = items[min(position, items.count - 1)].id }
    }

    var canUndoDelete: Bool { store.hasTrash }

    /// 还原最近一次删除,并选中被还原的条目。
    func undoDelete() {
        guard canUndoDelete else { return }
        var restored: [Int64] = []
        guard run("undo delete", { restored = try store.restoreFromTrash() }) else { return }
        lastDeletedCount = 0
        reload()
        selection.select(many: restored, in: items.map(\.id))
    }

    /// 页脚菜单的"清除历史记录…":先请宿主向用户确认,确认后才真正清空。
    func requestClearHistory() {
        actions.confirmClearHistory { [weak self] in self?.clearHistory() }
    }

    func clearHistory() {
        run("clear history") { try store.clearHistory() }
        lastDeletedCount = 0
        reload()
    }

    // MARK: - 手写文本与列表

    /// 把手写的文本存成一条剪贴。空白或超出大小限制的文本不会保存,返回 false。
    @discardableResult
    func addTextClip(_ text: String) -> Bool {
        guard let draft = ClipBuilder.draft(text: text) else { return false }
        return run("add text clip") {
            try store.save(draft)
            try store.trim(maxItems: settings.settings.maxItems, retentionDays: settings.settings.retentionDays)
        }
    }

    func isMember(_ item: ClipItem, of list: ClipList) -> Bool {
        memberships[item.id]?.contains(list.id) ?? false
    }

    /// 全部条目都在列表里才算"在列表里":菜单里勾选与否由它决定,点击会把整批加入或整批移出。
    func isMember(_ targets: [ClipItem], of list: ClipList) -> Bool {
        !targets.isEmpty && targets.allSatisfy { isMember($0, of: list) }
    }

    func setMembership(_ isMember: Bool, of targets: [ClipItem], in list: ClipList) {
        run("update membership") { try store.setMembership(clipIDs: targets.map(\.id), listID: list.id, isMember: isMember) }
    }

    func addToList(clipID: Int64, list: ClipList) {
        run("add to list") { try store.setMembership(clipID: clipID, listID: list.id, isMember: true) }
    }

    func deleteList(_ list: ClipList) {
        if case .list(let current) = scope, current.id == list.id { scope = .all }
        run("delete list") { try store.deleteList(id: list.id) }
    }

    /// 当前查看的是用户自己整理的列表(而不是"全部"或按规则自动生成的智能列表)。
    var isManualListScope: Bool {
        if case .list(let list) = scope { !list.isSmart } else { false }
    }

    /// 条目列表为空时该告诉用户什么:原因不同,下一步也不同。
    var emptyState: EmptyListState {
        if !searchText.isEmpty || kindFilter != nil { return .noResults }
        switch scope {
        case .all: return .nothingCopied
        case .list(let list): return list.isSmart ? .noMatches : .emptyList
        }
    }

    /// 手动列表里条目可以拖动换位置。搜索与类型筛选的结果只是列表的一部分,在其中换位没有明确含义,所以这两种情形不开放。
    var canReorderItems: Bool { isManualListScope && searchText.isEmpty && kindFilter == nil }

    /// 把条目移到 `target` 所在的位置(拖拽放下时调用)。
    func reorder(clipID: Int64, onto target: ClipItem) {
        guard canReorderItems, case .list(let list) = scope else { return }
        run("reorder items") { try store.moveListItem(clipID: clipID, to: target.id, in: list.id) }
    }

    func sortListByDate(_ list: ClipList) {
        run("sort list") { try store.sortListByDate(id: list.id) }
    }

    func canMoveList(_ list: ClipList, by offset: Int) -> Bool {
        guard let index = lists.firstIndex(where: { $0.id == list.id }) else { return false }
        return lists.indices.contains(index + offset)
    }

    func moveList(_ list: ClipList, by offset: Int) {
        run("move list") { try store.moveList(id: list.id, by: offset) }
    }

    /// ⌘L:按卡片 → 紧凑 → 网格的顺序切换,末尾回到卡片。顶栏切换器负责一步直达某个样式。
    func cycleListStyle() {
        let styles = ListStyle.allCases
        let next = styles[(styles.firstIndex(of: settings.settings.listStyle).map { $0 + 1 } ?? 0) % styles.count]
        settings.settings.listStyle = next
    }

    // MARK: - Private

    private func resetPaging() { loadedLimit = ItemQuery.pageSize }

    /// 在 `choices` 里从 `current` 起走 `offset` 步,首尾相接;`current` 不在其中时从第一项算起。
    private static func cycle<Choice: Equatable>(_ choices: [Choice], from current: Choice, by offset: Int) -> Choice {
        let index = choices.firstIndex(of: current) ?? 0
        return choices[((index + offset) % choices.count + choices.count) % choices.count]
    }

    /// 执行一次存储操作,失败只记日志;返回是否成功,调用方据此决定要不要继续后续步骤。
    @discardableResult
    private func run(_ action: String, _ body: () throws -> Void) -> Bool {
        do {
            try body()
            return true
        } catch {
            Log.error("\(action) failed: \(error)")
            return false
        }
    }
}

/// 条目列表为空的几种情形。
enum EmptyListState: Equatable {
    /// 历史里一条都没有。
    case nothingCopied
    /// 搜索没有命中。
    case noResults
    /// 手动列表里还没有加入条目。
    case emptyList
    /// 智能列表里没有条目满足条件。
    case noMatches
}
