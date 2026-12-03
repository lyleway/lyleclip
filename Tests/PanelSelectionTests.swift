import Foundation
import Testing

@MainActor
@Suite struct PanelSelectionTests {
    // makePanelModel 的列表按相反顺序展示:["a", "b", "c", "d"] 在界面上是 d、c、b、a。

    // MARK: - 选择

    @Test func shiftArrowsGrowAndShrinkTheSelectionFromTheCursor() throws {
        let (model, _) = try makePanelModel(["a", "b", "c", "d"])
        model.moveSelection(by: 1, extending: true)
        model.moveSelection(by: 1, extending: true)
        #expect(model.selectedPreviews == ["d", "c", "b"])

        model.moveSelection(by: -1, extending: true)
        #expect(model.selectedPreviews == ["d", "c"])
        #expect(model.selectedItem?.preview == "c", "光标跟随最后操作的那一条")
    }

    @Test func plainArrowsCollapseTheSelectionBackToOneItem() throws {
        let (model, _) = try makePanelModel(["a", "b", "c", "d"])
        model.moveSelection(by: 2, extending: true)
        model.moveSelection(by: 1)
        #expect(model.selectedPreviews == ["a"] && !model.selection.isMultiple)
    }

    @Test func commandAndShiftClicksBuildASelection() throws {
        let (model, _) = try makePanelModel(["a", "b", "c", "d"])
        model.select(try model.item("d"))
        model.toggleSelection(of: try model.item("b"))
        #expect(model.selectedPreviews == ["d", "b"])

        model.extendSelection(to: try model.item("a"))
        #expect(model.selectedPreviews == ["b", "a"], "⇧ 点击从最近一次点击的位置起算")
    }

    @Test func selectAllReachesItemsBeyondTheFirstPage() throws {
        let model = try makeBulkModel(count: 700)
        #expect(model.items.count == ItemQuery.pageSize)

        model.selectAll()
        #expect(model.items.count == 700 && model.selection.count == 700)
        #expect(model.selectedItems.count == 700)
    }

    @Test func changingTheSearchDropsTheMultiSelection() throws {
        let (model, _) = try makePanelModel(["apple", "apricot", "banana"])
        model.selectAll()
        #expect(model.selection.count == 3)

        model.searchText = "ap"
        #expect(!model.selection.isMultiple && model.selectedItem?.preview == "apricot")
    }

    @Test func escapePeelsOffPreviewThenSelectionThenSearchThenThePanel() throws {
        let (model, recorder) = try makePanelModel(["apple", "apricot", "banana"])
        model.searchText = "ap"
        model.selectAll()
        model.togglePreview()
        #expect(model.isPreviewing && model.selection.count == 2)

        model.handleEscape()
        #expect(!model.isPreviewing && model.selection.count == 2)
        model.handleEscape()
        #expect(!model.selection.isMultiple && model.searchText == "ap")
        model.handleEscape()
        #expect(model.searchText.isEmpty && recorder.dismissCount == 0)
        model.handleEscape()
        #expect(recorder.dismissCount == 1)
    }

    @Test func contextMenuTargetsFollowTheSelection() throws {
        let (model, _) = try makePanelModel(["a", "b", "c", "d"])
        model.select(try model.item("d"))
        model.extendSelection(to: try model.item("c"))

        #expect(model.contextTargets(for: try model.item("c")).map(\.preview) == ["d", "c"])
        #expect(model.contextTargets(for: try model.item("a")).map(\.preview) == ["a"], "在选区之外右键只作用于被点的那一条")
    }

    // MARK: - 粘贴

    @Test func pastingSeveralItemsKeepsTheOrderTheyWereCopiedIn() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c", "d"])
        model.selectAll()
        model.pasteSelected()
        #expect(recorder.pasted == [PastedBatch(previews: ["a", "b", "c", "d"], mode: .original)])
    }

    @Test func listModesAreForwardedToThePasteAction() throws {
        let (model, recorder) = try makePanelModel(["a", "b"])
        model.selectAll()
        model.pasteSelected(mode: .list(.numbered))
        model.settings.settings.plainTextByDefault = true
        model.pasteSelected()
        #expect(recorder.pasted.map(\.mode) == [.list(.numbered), .plainText])
    }

    @Test func pastingNothingDoesNotCallTheHost() throws {
        let (model, recorder) = try makePanelModel([])
        model.pasteSelected()
        model.paste([])
        model.copySelected()
        #expect(recorder.pasted.isEmpty && recorder.copied.isEmpty)
    }

    @Test func copyUsesTheSameOrderAndDefaultModeButNeverPastes() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c"])
        model.settings.settings.plainTextByDefault = true
        model.selectAll()

        model.copySelected()
        model.copy([try model.item("b")], mode: .original)

        #expect(recorder.copied == [
            PastedBatch(previews: ["a", "b", "c"], mode: .plainText),
            PastedBatch(previews: ["b"], mode: .original),
        ])
        #expect(recorder.pasted.isEmpty)
    }

    // MARK: - 删除与撤销

    @Test func deletingTheSelectionTrashesItAndUndoBringsItBack() throws {
        let (model, _) = try makePanelModel(["a", "b", "c", "d"])
        model.select(try model.item("c"))
        model.extendSelection(to: try model.item("b"))

        model.deleteSelected()
        #expect(model.items.map(\.preview) == ["d", "a"])
        #expect(model.lastDeletedCount == 2 && model.canUndoDelete)
        #expect(model.selectedItem?.preview == "a", "选中被删条目原来的位置")

        model.undoDelete()
        #expect(model.items.map(\.preview) == ["d", "c", "b", "a"])
        #expect(model.selectedPreviews == ["c", "b"])
        #expect(model.lastDeletedCount == 0 && !model.canUndoDelete)
    }

    @Test func undoWithoutADeletionChangesNothing() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        model.undoDelete()
        #expect(model.items.count == 2 && model.lastDeletedCount == 0)
    }

    @Test func showingThePanelAgainRetiresTheUndoBanner() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        model.delete(try model.item("a"))
        #expect(model.lastDeletedCount == 1)

        model.prepareForShow()
        #expect(model.lastDeletedCount == 0)
    }

    @Test func clearHistoryAsksForConfirmationBeforeDeletingAnything() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        var proceed: (() -> Void)?
        model.actions.confirmClearHistory = { proceed = $0 }

        model.requestClearHistory()
        #expect(model.itemCount == 2, "确认之前不能动任何数据")

        let confirm = try #require(proceed)
        confirm()
        #expect(model.itemCount == 0 && model.items.isEmpty)
    }

    @Test func clearHistoryDoesNothingWhenTheHostNeverConfirms() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        model.requestClearHistory()
        #expect(model.itemCount == 2)
    }

    @Test func clearHistoryAlsoRetiresTheUndoBanner() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        model.delete(try model.item("a"))
        model.clearHistory()
        #expect(model.lastDeletedCount == 0 && !model.canUndoDelete)
    }

    // MARK: - 手写文本与列表

    @Test func textClipsAreSavedAndBlankOnesAreRejected() throws {
        let (model, _) = try makePanelModel(["old"])
        #expect(model.addTextClip("hello world"))
        model.reload()
        #expect(model.items.map(\.preview) == ["hello world", "old"])

        #expect(!model.addTextClip("  \n "))
        model.reload()
        #expect(model.items.count == 2)
    }

    @Test func listMembershipAppliesToTheWholeBatch() throws {
        let (model, _) = try makePanelModel(["a", "b", "c"])
        let list = try model.store.createList(name: "Work", color: .blue)
        let targets = [try model.item("c"), try model.item("b")]

        model.setMembership(true, of: targets, in: list)
        model.reload()
        #expect(model.isMember(targets, of: list))
        #expect(!model.isMember([try model.item("a")] + targets, of: list), "只要有一条不在列表里,整批就不算在列表里")

        model.setMembership(false, of: targets, in: list)
        model.reload()
        #expect(!model.isMember(targets, of: list) && !model.isMember([], of: list))
    }

    @Test func listsCanBeReorderedFromTheTabBar() throws {
        let (model, _) = try makePanelModel(["a"])
        let work = try model.store.createList(name: "Work", color: .blue)
        _ = try model.store.createList(name: "Code", color: .purple)
        model.reload()
        #expect(!model.canMoveList(work, by: -1) && model.canMoveList(work, by: 1))

        model.moveList(work, by: 1)
        model.reload()
        #expect(model.lists.map(\.name) == ["Code", "Work"])
        #expect(model.canMoveList(work, by: -1) && !model.canMoveList(work, by: 1))
    }
}
