import Foundation
import Testing

@MainActor
@Suite struct PanelKindFilterTests {
    /// 样例库在「全部」里看:链接 1、文本 2、代码 1、颜色 1、图片 1。
    private func makeModel() throws -> PanelViewModel {
        let model = try makeSampleModel()
        model.showScope(.all)
        return model
    }

    @Test func filteringKeepsOnlyThatKindAndRecountsTheItems() throws {
        let model = try makeModel()
        #expect(model.itemCount == 6)

        model.showKind(.text)
        #expect(model.kindFilter == .text)
        #expect(model.itemCount == 2 && model.items.allSatisfy { $0.kind == .text })

        model.showKind(nil)
        #expect(model.kindFilter == nil && model.itemCount == 6)
    }

    @Test func filteringMovesTheSelectionToTheFirstMatch() throws {
        let model = try makeModel()
        model.select(try #require(model.items.last))

        model.showKind(.text)

        #expect(model.selectedItem == model.items.first, "原来选中的条目可能已被筛掉,↩ 应该粘贴筛选结果里最新的一条")
        #expect(model.selection.count == 1)
    }

    @Test func theKindStacksWithSearchAndTheCurrentList() throws {
        let model = try makeModel()
        model.showKind(.text)
        model.searchText = "ship"
        #expect(model.items.map(\.preview) == ["Let's ship the beta on Friday and collect feedback over the weekend."])

        model.showKind(.link)
        #expect(model.items.isEmpty, "搜索词与类型要同时满足")

        let work = try model.store.createList(name: "Work", color: .blue)
        model.searchText = ""
        model.setMembership(true, of: [try #require(model.items.first)], in: work)
        model.reload()
        model.showScope(.list(work))
        #expect(model.items.count == 1 && model.kindFilter == .link, "切换列表不清掉类型筛选")
        model.showKind(.code)
        #expect(model.items.isEmpty)
    }

    @Test func cycleKindWalksEveryTypeInMenuOrderAndWrapsAroundBothWays() throws {
        let model = try makeModel()

        var forward: [ClipKind?] = []
        for _ in 0..<8 {
            model.cycleKind(by: 1)
            forward.append(model.kindFilter)
        }
        #expect(forward == [.text, .link, .code, .color, .image, .file, nil, .text])

        var backward: [ClipKind?] = []
        for _ in 0..<3 {
            model.cycleKind(by: -1)
            backward.append(model.kindFilter)
        }
        #expect(backward == [nil, .file, .image])
    }

    @Test func theKeyboardCommandsCycleTheKind() throws {
        let model = try makeModel()
        model.perform(.cycleKind(1))
        #expect(model.kindFilter == .text)
        model.perform(.cycleKind(-1))
        #expect(model.kindFilter == nil)
    }

    @Test func showingThePanelAgainClearsTheKindButKeepsTheList() throws {
        let model = try makeModel()
        let work = try model.store.createList(name: "Work", color: .blue)
        model.reload()
        model.showScope(.list(work))
        model.showKind(.image)

        model.prepareForShow()

        #expect(model.kindFilter == nil, "否则 ↩ 粘贴的就不再是最近一次复制的内容")
        #expect(model.scope == .list(work))
    }

    @Test func aFilterWithoutMatchesSaysNoResults() throws {
        let model = try makeModel()
        model.showKind(.file)
        #expect(model.items.isEmpty && model.emptyState == .noResults, "没有搜索词,空也是因为没有符合筛选的条目")
    }

    @Test func reorderingIsClosedWhileFilteringAList() throws {
        let model = try makeModel()
        let work = try model.store.createList(name: "Work", color: .blue)
        model.reload()
        model.showScope(.list(work))
        #expect(model.canReorderItems)

        model.showKind(.text)
        #expect(!model.canReorderItems, "筛选结果只是列表的一部分,其中换位没有明确含义")

        model.showKind(nil)
        #expect(model.canReorderItems)
    }

    @Test func theFilterSurvivesStoreChanges() throws {
        let model = try makeModel()
        model.showKind(.text)

        // 样例里"今天"的条目停在固定的钟点,新条目要比它们都新,结果才不取决于测试在几点运行
        let tomorrow = Date.now + 86_400
        try model.store.save(makeDraft("https://example.com/new", kind: .link, date: tomorrow))
        try model.store.save(makeDraft("fresh note", kind: .text, date: tomorrow + 1))
        model.reload()

        #expect(model.items.allSatisfy { $0.kind == .text } && model.itemCount == 3)
        #expect(model.items.first?.preview == "fresh note")
    }
}
