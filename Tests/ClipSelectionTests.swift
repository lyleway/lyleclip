import Testing

@Suite struct ClipSelectionTests {
    /// 列表顺序:10 在最上面,50 在最下面。
    private let order: [Int64] = [10, 20, 30, 40, 50]

    private func selecting(_ id: Int64) -> ClipSelection {
        var selection = ClipSelection()
        selection.select(id)
        return selection
    }

    @Test func singleSelectionHasACursorButNoMarks() {
        var selection = selecting(20)
        #expect(selection.cursor == 20 && selection.count == 1 && !selection.isMultiple)
        #expect(selection.contains(20) && !selection.contains(10))

        selection.select(nil)
        #expect(selection.cursor == nil && selection.count == 0 && !selection.contains(20))
    }

    @Test func togglingAddsAndRemovesItemsAndFallsBackToASingleSelection() {
        var selection = selecting(20)
        selection.toggle(40, in: order)
        #expect(selection.isMultiple && selection.count == 2)
        #expect(selection.cursor == 40 && selection.contains(20) && selection.contains(40))

        selection.toggle(20, in: order)
        #expect(!selection.isMultiple && selection.count == 1)
        #expect(selection.cursor == 40 && selection.contains(40) && !selection.contains(20))

        selection.toggle(40, in: order)
        #expect(selection.cursor == 40 && selection.count == 1, "唯一选中的那条不能被取消,否则光标会悬空")
    }

    @Test func togglingWithoutAnyCursorStartsASelection() {
        var selection = ClipSelection()
        selection.toggle(30, in: order)
        #expect(selection.cursor == 30 && selection.count == 1)
    }

    @Test func extendingSelectsTheRangeFromTheAnchorInBothDirections() {
        var selection = selecting(30)
        selection.extend(to: 50, in: order)
        #expect(selection.ids(in: order) == [30, 40, 50] && selection.cursor == 50)

        selection.extend(to: 10, in: order)
        #expect(selection.ids(in: order) == [10, 20, 30] && selection.cursor == 10, "锚点不动,方向反过来选区随之换边")
    }

    @Test func extendingBackTowardsTheAnchorShrinksTheSelection() {
        var selection = selecting(20)
        selection.extend(to: 40, in: order)
        selection.extend(to: 30, in: order)
        #expect(selection.ids(in: order) == [20, 30] && selection.cursor == 30)

        selection.extend(to: 20, in: order)
        #expect(selection.ids(in: order) == [20] && !selection.isMultiple && selection.cursor == 20)
    }

    @Test func extendingToAnItemThatIsNotListedJustSelectsIt() {
        var selection = selecting(20)
        selection.extend(to: 99, in: order)
        #expect(selection.cursor == 99 && selection.count == 1)
    }

    @Test func selectAllCoversTheWholeListAndKeepsTheCursor() {
        var selection = selecting(30)
        selection.selectAll(in: order)
        #expect(selection.count == 5 && selection.isMultiple && selection.cursor == 30)

        var fresh = ClipSelection()
        fresh.selectAll(in: order)
        #expect(fresh.count == 5 && fresh.cursor == 10)

        var empty = ClipSelection()
        empty.selectAll(in: [])
        #expect(empty.count == 0 && empty.cursor == nil)
    }

    @Test func selectedIDsComeBackInListOrder() {
        var selection = selecting(40)
        selection.toggle(10, in: order)
        selection.toggle(30, in: order)
        #expect(selection.ids(in: order) == [10, 30, 40])
    }

    @Test func selectingManyPutsTheCursorOnTheFirstListedItem() {
        var selection = ClipSelection()
        selection.select(many: [40, 20, 99], in: order)
        #expect(selection.ids(in: order) == [20, 40] && selection.cursor == 20)

        selection.select(many: [99], in: order)
        #expect(selection.ids(in: order) == [20, 40], "全都不在列表里时保持原选择")
    }

    @Test func clearingMarksKeepsTheCursor() {
        var selection = selecting(20)
        selection.extend(to: 40, in: order)
        selection.clearMarks()
        #expect(!selection.isMultiple && selection.cursor == 40 && selection.count == 1)

        selection.extend(to: 50, in: order)
        #expect(selection.ids(in: order) == [40, 50], "清除多选后锚点就是光标")
    }

    @Test func pruningDropsMissingItemsAndRehomesTheCursor() {
        var selection = selecting(20)
        selection.extend(to: 40, in: order)

        selection.prune(to: [10, 20, 30])
        #expect(selection.ids(in: [10, 20, 30]) == [20, 30] && selection.cursor == 20, "光标项没了,落到最靠前的幸存者")

        selection.prune(to: [10])
        #expect(selection.cursor == 10 && selection.count == 1)

        selection.prune(to: [])
        #expect(selection.cursor == nil && selection.count == 0)
    }

    @Test func pruningAFreshSelectionLandsOnTheFirstItem() {
        var selection = ClipSelection()
        selection.prune(to: order)
        #expect(selection.cursor == 10 && selection.count == 1)
    }
}
