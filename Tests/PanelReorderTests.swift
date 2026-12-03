import Foundation
import Testing

@MainActor
@Suite struct PanelReorderTests {
    /// 手动列表 Steps 含 a、b、c(列表里从上到下是 c、b、a),并已切换到该列表;"other" 不在列表里。
    private func makeListedModel() throws -> (PanelViewModel, PanelRecorder, ClipList) {
        let (model, recorder) = try makePanelModel(["a", "b", "c", "other"])
        let list = try model.store.createList(name: "Steps", color: .blue)
        model.setMembership(true, of: try ["a", "b", "c"].map { try model.item($0) }, in: list)
        model.reload()
        model.showScope(.list(list))
        return (model, recorder, list)
    }

    @Test func onlyManualListsWithoutASearchAcceptReordering() throws {
        let (model, _, _) = try makeListedModel()
        #expect(model.canReorderItems)

        model.searchText = "a"
        #expect(!model.canReorderItems, "搜索结果只是列表的一部分,不能在其中换位")

        model.searchText = ""
        model.showScope(.all)
        #expect(!model.canReorderItems)

        let smart = try model.store.createList(name: "Smart", color: .green, rules: SmartListRules(conditions: [.creationDate(.today)]))
        model.reload()
        model.showScope(.list(smart))
        #expect(!model.canReorderItems)
    }

    @Test func droppingACardOntoAnotherMovesItToThatPosition() throws {
        let (model, _, _) = try makeListedModel()
        #expect(model.items.map(\.preview) == ["c", "b", "a"])

        model.reorder(clipID: try model.item("a").id, onto: try model.item("c"))
        model.reload()

        #expect(model.items.map(\.preview) == ["a", "c", "b"])
    }

    @Test func reorderingWhereItIsNotAllowedChangesNothing() throws {
        let (model, _, list) = try makeListedModel()
        model.showScope(.all)
        model.reorder(clipID: try model.item("a").id, onto: try model.item("other"))

        model.showScope(.list(list))
        #expect(model.items.map(\.preview) == ["c", "b", "a"])
    }

    @Test func pastingFromAnArrangedListFollowsTheListOrder() throws {
        let (model, recorder, _) = try makeListedModel()
        model.reorder(clipID: try model.item("a").id, onto: try model.item("c"))
        model.reload()

        model.selectAll()
        model.pasteSelected()

        #expect(recorder.pasted == [PastedBatch(previews: ["a", "c", "b"], mode: .original)])
    }

    @Test func sortingByTimePutsTheNewestOnTopAgain() throws {
        let (model, _, list) = try makeListedModel()
        model.reorder(clipID: try model.item("a").id, onto: try model.item("c"))
        model.reload()
        #expect(model.items.map(\.preview) == ["a", "c", "b"])

        model.sortListByDate(list)
        model.reload()

        #expect(model.items.map(\.preview) == ["c", "b", "a"])
    }
}
