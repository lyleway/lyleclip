import AppKit
import Testing

/// 卡片点击的含义:单击选中,双击粘贴,空格预览选中的那一条。
@MainActor
@Suite(.keyWindow) struct PanelClickTests {
    // makePanelModel 的列表按相反顺序展示:["a", "b", "c"] 在界面上是 c、b、a。

    // MARK: - 含义(与界面无关)

    @Test func singleClickOnlySelects() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c"])
        model.click(try model.item("b"), count: 1)

        #expect(model.selectedItem?.preview == "b")
        #expect(recorder.pasted.isEmpty && recorder.dismissCount == 0, "单击不粘贴、不关闭面板")
    }

    @Test func doubleClickPastesTheClickedItem() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c"])
        let target = try model.item("b")
        model.click(target, count: 1)
        model.click(target, count: 2)

        #expect(recorder.pasted == [PastedBatch(previews: ["b"], mode: .original)])
    }

    @Test func doubleClickInsideAMultiSelectionPastesOnlyTheClickedItem() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c", "d"])
        model.selectAll()
        let target = try model.item("c")
        model.click(target, count: 1)
        model.click(target, count: 2)

        #expect(recorder.pasted == [PastedBatch(previews: ["c"], mode: .original)])
    }

    @Test func modifierClicksBuildASelectionAndNeverPaste() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c", "d"])
        model.click(try model.item("d"), count: 1)
        model.click(try model.item("b"), count: 2, command: true)
        #expect(model.selectedPreviews == ["d", "b"])

        model.click(try model.item("a"), count: 2, shift: true)
        #expect(model.selectedPreviews == ["b", "a"])
        #expect(recorder.pasted.isEmpty)
    }

    @Test func spaceAfterAClickPreviewsTheClickedItem() throws {
        let (model, _) = try makePanelModel(["a", "b", "c"])
        model.click(try model.item("b"), count: 1)

        let space = PanelKeyboard.command(
            keyCode: KeyCode.space, characters: " ", modifiers: [], context: .init(columns: 1, searchIsEmpty: true)
        )
        model.perform(try #require(space))
        #expect(model.previewPayload()?.item.preview == "b")

        model.click(try model.item("a"), count: 1)
        #expect(model.previewPayload()?.item.preview == "a", "预览打开时单击另一条,预览跟着换")
    }

    // MARK: - 真实鼠标事件

    /// 点在第一张卡片内部(列表顶部有 4 pt 留白),远离右侧的快捷键角标。
    private let firstCard = CGPoint(x: 100, y: 24)
    private let listSize = CGSize(width: 360, height: 400)

    /// 最后一条("a")先被选中,于是选区的变化只可能来自这次点击,点击没有落在卡片上时测试不会白白通过。
    private func makeList() throws -> (model: PanelViewModel, recorder: PanelRecorder, rig: OffscreenMouseRig) {
        let (model, recorder) = try makePanelModel(["a", "b", "c"])
        model.select(try model.item("a"))
        return (model, recorder, OffscreenMouseRig(ClipListView(model: model), size: listSize))
    }

    @Test func realSingleClickSelectsTheClickedCardWithoutPasting() throws {
        let (model, recorder, rig) = try makeList()
        defer { rig.close() }

        rig.click(at: firstCard)

        #expect(model.selectedItem?.preview == "c")
        #expect(recorder.pasted.isEmpty, "单击不该粘贴")
    }

    @Test func realDoubleClickPastesTheClickedCardExactlyOnce() throws {
        let (model, recorder, rig) = try makeList()
        defer { rig.close() }

        rig.click(at: firstCard, count: 2)

        #expect(recorder.pasted == [PastedBatch(previews: ["c"], mode: .original)], "粘贴的是被点的卡片,而不是原来选中的那条")
        #expect(model.selectedItem?.preview == "c")
    }

    /// 第一下点击选中后列表会滚动到该卡片可见;滚动不能把第二下点击带到别的卡片上。
    @Test func realDoubleClickOnAPartlyVisibleCardStillPastesThatCard() throws {
        let (model, recorder) = try makePanelModel((0..<12).map { "item \($0)" })
        // 卡片 72 pt 高、间隔 8 pt,顶部留白 4 pt:从上数第 5 张占 324–396,高度 360 时只露出上半截
        let rig = OffscreenMouseRig(ClipListView(model: model), size: CGSize(width: 360, height: 360))
        defer { rig.close() }

        rig.click(at: CGPoint(x: 100, y: 340), count: 2)

        #expect(recorder.pasted == [PastedBatch(previews: ["item 7"], mode: .original)])
    }

    @Test func realShiftClicksExtendTheSelectionAndNeverPaste() throws {
        let (model, recorder, rig) = try makeList()
        defer { rig.close() }

        rig.click(at: firstCard, count: 2, modifiers: .shift)

        #expect(model.selectedPreviews == ["c", "b", "a"], "⇧ 点击从已选的那条扩到被点的卡片")
        #expect(recorder.pasted.isEmpty)
    }

    @Test func realCommandClicksToggleTheSelectionAndNeverPaste() throws {
        let (model, recorder, rig) = try makeList()
        defer { rig.close() }

        rig.click(at: firstCard, modifiers: .command)
        #expect(model.selectedPreviews == ["c", "a"], "⌘ 点击把被点的卡片加进选区")

        rig.click(at: firstCard, count: 2, modifiers: .command)
        #expect(model.selectedPreviews == ["c", "a"], "两下 ⌘ 点击先移出再加入,选区回到原样")
        #expect(recorder.pasted.isEmpty)
    }
}
