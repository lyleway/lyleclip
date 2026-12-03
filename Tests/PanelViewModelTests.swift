import Foundation
import Testing

@MainActor
@Suite struct PanelViewModelTests {
    @Test func selectionStartsAtNewestAndClampsAtBothEnds() throws {
        let (model, _) = try makePanelModel(["a", "b", "c"])
        #expect(model.selectedItem?.preview == "c")

        model.moveSelection(by: -1)
        #expect(model.selectedItem?.preview == "c")
        model.moveSelection(by: 1)
        model.moveSelection(by: 1)
        model.moveSelection(by: 1)
        #expect(model.selectedItem?.preview == "a")
    }

    @Test func gridStyleStepsByRows() throws {
        let (model, _) = try makePanelModel(["a", "b", "c", "d"])
        model.settings.settings.listStyle = .grid
        #expect(model.columns == 2)
        model.moveSelection(by: model.columns)
        #expect(model.selectedItem?.preview == "b")
    }

    @Test func quickPasteIsOneBasedAndIgnoresOutOfRange() throws {
        let (model, recorder) = try makePanelModel(["a", "b"])
        model.quickPaste(position: 2)
        model.quickPaste(position: 3)
        model.quickPaste(position: 0)
        #expect(recorder.pasted == [PastedBatch(previews: ["a"], mode: .original)])
    }

    @Test func pasteModeFollowsSettingAndCanBeOverridden() throws {
        let (model, recorder) = try makePanelModel(["a"])
        model.pasteSelected()
        model.settings.settings.plainTextByDefault = true
        model.pasteSelected()
        model.pasteSelected(mode: .original)
        #expect(recorder.pasted.map(\.mode) == [.original, .plainText, .original])
    }

    @Test func escapeClosesPreviewThenClearsSearchThenDismisses() throws {
        let (model, recorder) = try makePanelModel(["apple", "banana"])
        model.searchText = "ban"
        model.togglePreview()
        #expect(model.isPreviewing)

        model.handleEscape()
        #expect(!model.isPreviewing && model.searchText == "ban")
        model.handleEscape()
        #expect(model.searchText.isEmpty && recorder.dismissCount == 0)
        model.handleEscape()
        #expect(recorder.dismissCount == 1)
    }

    @Test func thePreviewCarriesTheWholeText() throws {
        let long = String(repeating: "x", count: 300_000)
        let (model, _) = try makePanelModel(["short", long])
        #expect(model.previewPayload() == nil, "没进入预览时气泡没有内容")

        model.select(try model.item("short"))
        model.togglePreview()
        #expect(model.previewPayload()?.text == "short")

        model.select(try #require(model.items.first { $0.preview != "short" }))
        #expect(model.previewPayload()?.text == long, "长文本不截断,预览里滚动即可看全")
    }

    /// 预览每次刷新(选中项、卡片位置变化)都会重新取一遍全文,最大的 2 MB 文本也要取得很快。
    @Test func fetchingTheWholeTextOfTheLargestClipIsCheap() throws {
        // 存储上限是 2,000,000 字节:60 万字节的汉字加 140 万字节的英文正好顶满
        let largest = String(repeating: "剪", count: 200_000) + String(repeating: "x", count: 1_400_000)
        let (model, _) = try makePanelModel([largest])
        model.select(try #require(model.items.first))
        model.togglePreview()

        var payload: PreviewPayload?
        let cost = cpuSeconds { payload = model.previewPayload() }
        print(String(format: "PayloadCost 2 MB: %.1f ms", cost * 1_000))
        #expect(payload?.text == largest)
        #expect(cost < 0.25, "取 2 MB 全文花了 \(cost) 秒")
    }

    @Test func anEmptyListSaysWhyItIsEmpty() throws {
        let (model, _) = try makePanelModel([])
        #expect(model.emptyState == .nothingCopied)

        let manual = try model.store.createList(name: "Work", color: .blue)
        let smart = try model.store.createList(name: "Today", color: .green, rules: SmartListRules(conditions: [.creationDate(.today)]))
        model.reload()
        model.showScope(.list(manual))
        #expect(model.emptyState == .emptyList)
        model.showScope(.list(smart))
        #expect(model.emptyState == .noMatches)

        model.searchText = "zzz"
        #expect(model.emptyState == .noResults, "有搜索词时空是因为没搜到,与身在哪个列表无关")
        model.showScope(.all)
        #expect(model.emptyState == .noResults)
    }

    @Test func copyReportsWhetherTheClipboardWasWritten() throws {
        let (model, recorder) = try makePanelModel(["a"])
        let item = try model.item("a")

        #expect(model.copy([item]))
        recorder.copySucceeds = false
        #expect(!model.copy([item]), "宿主没写成功,按钮就不能显示成功")
        #expect(!model.copy([]))
        #expect(recorder.copied.count == 2, "没有条目时不应触达宿主")
    }

    @Test func searchFiltersAndKeepsSelectionValid() throws {
        let (model, _) = try makePanelModel(["apple", "banana"])
        model.searchText = "apple"
        #expect(model.items.map(\.preview) == ["apple"])
        #expect(model.selectedItem?.preview == "apple")
        model.searchText = "zzz"
        #expect(model.items.isEmpty && model.selectedID == nil)
        model.togglePreview()
        #expect(!model.isPreviewing, "没有选中项时不能进入预览")
    }

    @Test func deleteMovesSelectionToTheNeighbour() throws {
        let (model, _) = try makePanelModel(["a", "b", "c"])
        model.moveSelection(by: 1)
        let selected = try #require(model.selectedItem)
        #expect(selected.preview == "b")

        model.delete(selected)
        #expect(model.items.map(\.preview) == ["c", "a"])
        #expect(model.selectedItem?.preview == "a")
        #expect(model.itemCount == 2)
    }

    @Test func listScopeFallsBackToAllWhenTheListIsDeleted() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        let list = try model.store.createList(name: "Work", color: .blue)
        let item = try #require(model.items.first)
        model.setMembership(true, of: [item], in: list)
        model.reload()
        #expect(model.isMember(item, of: list))

        model.showScope(.list(list))
        #expect(model.items.map(\.id) == [item.id])

        model.deleteList(list)
        model.reload()
        #expect(model.scope == .all)
        #expect(model.items.count == 2)
    }

    // MARK: - 切换列表

    @Test func cycleScopeWalksAllThenEveryListAndWrapsAroundBothWays() throws {
        let (model, _) = try makePanelModel(["a"])
        let work = try model.store.createList(name: "Work", color: .blue)
        let code = try model.store.createList(name: "Code", color: .purple)
        model.reload()

        var forward: [ListScope] = []
        for _ in 0..<4 {
            model.cycleScope(by: 1)
            forward.append(model.scope)
        }
        #expect(forward == [.list(work), .list(code), .all, .list(work)])

        var backward: [ListScope] = []
        for _ in 0..<3 {
            model.cycleScope(by: -1)
            backward.append(model.scope)
        }
        #expect(backward == [.all, .list(code), .list(work)])
    }

    @Test func cycleScopeDoesNothingWithoutLists() throws {
        let (model, _) = try makePanelModel(["a"])
        model.cycleScope(by: 1)
        model.cycleScope(by: -1)
        #expect(model.scope == .all)
    }

    @Test func cycleScopeReachesSmartListsAndReloadsItsItems() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        let smart = try model.store.createList(name: "Today", color: .green, rules: SmartListRules(conditions: [.creationDate(.today)]))
        model.reload()

        model.cycleScope(by: 1)
        #expect(model.scope == .list(smart))
        #expect(model.items.isEmpty, "样例条目建于 2023 年,不满足「今天」")

        model.cycleScope(by: 1)
        #expect(model.scope == .all)
        #expect(model.items.count == 2 && model.selectedItem != nil)
    }

    @Test func cycleScopeStartsOverFromAllAfterTheCurrentListIsDeleted() throws {
        let (model, _) = try makePanelModel(["a"])
        let work = try model.store.createList(name: "Work", color: .blue)
        let code = try model.store.createList(name: "Code", color: .purple)
        model.reload()
        model.showScope(.list(code))

        model.deleteList(code)
        model.reload()
        #expect(model.scope == .all)

        model.cycleScope(by: 1)
        #expect(model.scope == .list(work))
    }

    @Test func prepareForShowResetsTransientState() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        model.searchText = "a"
        model.togglePreview()
        let token = model.focusToken

        model.prepareForShow()
        #expect(model.searchText.isEmpty)
        #expect(!model.isPreviewing)
        #expect(model.selectedItem?.preview == "b")
        #expect(model.focusToken == token + 1)
    }

    @Test func cyclingListStyleWrapsAround() throws {
        let (model, _) = try makePanelModel([])
        var seen: [ListStyle] = []
        for _ in ListStyle.allCases {
            model.cycleListStyle()
            seen.append(model.settings.settings.listStyle)
        }
        #expect(seen == [.compact, .grid, .cards])
    }

    // MARK: - 分页

    @Test func listLoadsOnePageAtATimeWhileTheFooterCountsEverything() throws {
        let model = try makeBulkModel(count: 700)
        #expect(model.items.count == ItemQuery.pageSize)
        #expect(model.itemCount == 700)

        model.loadMoreIfNeeded(visibleIndex: 0)
        #expect(model.items.count == ItemQuery.pageSize, "离末尾还远,不应预取")

        model.loadMoreIfNeeded(visibleIndex: model.items.count - 1)
        #expect(model.items.count == 2 * ItemQuery.pageSize)
        model.loadMoreIfNeeded(visibleIndex: model.items.count - 1)
        #expect(model.items.count == 700)
        model.loadMoreIfNeeded(visibleIndex: model.items.count - 1)
        #expect(model.items.count == 700, "已经全部加载")
        #expect(model.items.first?.preview == "item 699" && model.items.last?.preview == "item 0")
    }

    @Test func movingTheSelectionNearTheEndLoadsTheNextPageAndKeepsTheSelection() throws {
        let model = try makeBulkModel(count: 400)
        model.moveSelection(by: ItemQuery.pageSize - 20)
        #expect(model.items.count == 400)
        #expect(model.selectedItem?.preview == "item \(399 - (ItemQuery.pageSize - 20))")
    }

    @Test func newQueriesAndNewShowsGoBackToTheFirstPage() throws {
        let model = try makeBulkModel(count: 700)
        let lastOfPage = ItemQuery.pageSize - 1

        model.moveSelection(by: lastOfPage)
        #expect(model.items.count == 2 * ItemQuery.pageSize)
        model.searchText = "item"
        #expect(model.itemCount == 700)
        #expect(model.items.count == ItemQuery.pageSize, "换了查询就从第一页重新开始,而不是沿用之前翻到的页数")

        model.moveSelection(by: lastOfPage)
        model.showScope(.all)
        #expect(model.items.count == ItemQuery.pageSize)

        model.moveSelection(by: lastOfPage)
        model.prepareForShow()
        #expect(model.items.count == ItemQuery.pageSize)
    }

    // MARK: - 唤出面板

    @Test func panelCapturesTheClipboardBeforeListingItems() throws {
        let (model, _) = try makePanelModel(["old"])
        model.actions.captureClipboard = { [store = model.store] in _ = try? store.save(makeDraft("fresh")) }

        model.prepareForShow()
        #expect(model.items.map(\.preview) == ["fresh", "old"])
        #expect(model.selectedItem?.preview == "fresh", "刚复制的内容必须是默认选中项,按 ↩ 才不会粘贴到旧内容")
    }

    @Test func accessibilityHintAppearsOnlyWhenAutoPasteLacksPermission() throws {
        let (model, _) = try makePanelModel([])
        model.actions.isAccessibilityGranted = { false }
        model.prepareForShow()
        #expect(model.needsAccessibilityGrant)

        model.settings.settings.autoPaste = false
        model.prepareForShow()
        #expect(!model.needsAccessibilityGrant, "关闭自动粘贴后不需要权限")

        model.settings.settings.autoPaste = true
        model.actions.isAccessibilityGranted = { true }
        model.prepareForShow()
        #expect(!model.needsAccessibilityGrant)
    }
}
