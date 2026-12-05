import SwiftUI
import Testing

@MainActor
@Suite(.serialized) struct SnapshotTests {
    private let size = CGSize(width: Theme.panelWidth + 32, height: 660)

    @Test func rendersCardsPanelWithEveryContentKind() throws {
        let model = try makeSampleModel()
        let rep = try Snapshot.render(PanelBackdrop(dark: false) { PanelView(model: model) }, size: size, name: "panel-cards-light")
        // 颜色卡片按 #5F2EEA 填充,代码卡片为近黑底:像素级确认两种特殊卡片确实画出来了
        #expect(rep.countPixels(red: 95, green: 46, blue: 234, tolerance: 12) > 3_000)
        #expect(rep.countPixels(red: 10, green: 10, blue: 12, tolerance: 10) > 3_000)
    }

    @Test func rendersSelectionOutline() throws {
        let model = try makeSampleModel(selectFirst: true)
        let rep = try Snapshot.render(PanelBackdrop(dark: false) { PanelView(model: model) }, size: size, name: "panel-selected-light")
        let accent = try #require(NSColor.controlAccentColor.usingColorSpace(.deviceRGB))
        let outlinePixels = rep.countPixels(
            red: Int((accent.redComponent * 255).rounded()), green: Int((accent.greenComponent * 255).rounded()),
            blue: Int((accent.blueComponent * 255).rounded()), tolerance: 16
        )
        #expect(outlinePixels > 200)
    }

    @Test func everyMarkedCardGetsTheSelectionOutline() throws {
        let single = try makeSampleModel(selectFirst: true)
        let several = try makeSampleModel(selectFirst: true)
        several.moveSelection(by: 1, extending: true)
        #expect(several.selection.count == 2)

        let accent = try #require(NSColor.controlAccentColor.usingColorSpace(.deviceRGB))
        func outlinePixels(_ model: PanelViewModel, name: String) throws -> Int {
            try Snapshot.render(PanelBackdrop(dark: false) { PanelView(model: model) }, size: size, name: name).countPixels(
                red: Int((accent.redComponent * 255).rounded()), green: Int((accent.greenComponent * 255).rounded()),
                blue: Int((accent.blueComponent * 255).rounded()), tolerance: 16
            )
        }
        let one = try outlinePixels(single, name: "panel-selected-single")
        let two = try outlinePixels(several, name: "panel-selected-multiple")
        #expect(two > one * 3 / 2, "第二张被选中的卡片也要画出描边")
    }

    @Test func hoverDrawsAFainterOutlineThanSelection() throws {
        let model = try makeSampleModel()
        let item = try #require(model.items.first { $0.kind == .text })
        func render(hovering: Bool, selected: Bool, name: String) throws -> NSBitmapImageRep {
            try Snapshot.render(
                ClipCardView(item: item, shortcut: 1, style: .cards, isSelected: selected, isHovering: hovering, imageURL: nil).padding(16),
                size: CGSize(width: 300, height: 110), name: name
            )
        }
        let idle = try render(hovering: false, selected: false, name: "card-idle")
        let hovered = try render(hovering: true, selected: false, name: "card-hovered")
        let selected = try render(hovering: false, selected: true, name: "card-selected")

        let hoverChange = hovered.countPixelsDiffering(from: idle, tolerance: 8)
        let selectionChange = selected.countPixelsDiffering(from: idle, tolerance: 8)
        #expect(hoverChange > 500, "悬停应画出描边")
        #expect(selectionChange > hoverChange, "选中描边应比悬停更醒目")
    }

    @Test func scrollingToTheEndOfTheListLoadsTheNextPage() throws {
        let model = try makeBulkModel(count: 700)
        let host = OffscreenHost(PanelView(model: model), size: CGSize(width: Theme.panelWidth, height: 660))
        host.settle()
        #expect(model.items.count == ItemQuery.pageSize, "还没滚动,不应预取")

        // 视图出现之后才改选中项(绕过 moveSelection):ScrollViewReader 把末尾卡片滚出来,由卡片自己的 onAppear 触发预取
        model.selectedID = model.items.last?.id
        host.settle()
        #expect(model.items.count == 2 * ItemQuery.pageSize)
        try host.snapshot(name: "panel-scrolled-to-end")
    }

    @Test func switchingListsByKeyboardScrollsTheSelectedTabIntoView() throws {
        let model = try makeBulkModel(count: 3)
        for number in 1...11 { try model.store.createList(name: "List \(number)", color: .gray) }
        try model.store.createList(name: "Last", color: .red)
        model.reload()
        let host = OffscreenHost(PanelView(model: model), size: CGSize(width: Theme.panelWidth, height: 660))
        host.settle()

        func redPixels(_ name: String) throws -> Int {
            try host.snapshot(name: name).countPixels(red: 230, green: 64, blue: 64, tolerance: 12)
        }
        #expect(try redPixels("tabs-before-switch") < 10, "最后一个标签在窄面板里本应滚出视野")

        model.cycleScope(by: -1)
        host.settle()
        #expect(model.scope != .all)
        #expect(try redPixels("tabs-after-switch") > 300, "切到最后一个列表后,它的标签必须出现在视野里")
    }

    @Test func rendersAccessibilityHintOnlyWhenPermissionIsMissing() throws {
        let granted = try makeSampleModel()
        let missing = try makeSampleModel()
        missing.actions.isAccessibilityGranted = { false }
        missing.prepareForShow()

        func orangePixels(_ model: PanelViewModel, name: String) throws -> Int {
            try Snapshot.render(PanelView(model: model), size: CGSize(width: Theme.panelWidth, height: 660), name: name)
                .countPixels(red: 255, green: 149, blue: 0, tolerance: 45)
        }
        #expect(try orangePixels(missing, name: "panel-accessibility-hint") > 40)
        #expect(try orangePixels(granted, name: "panel-accessibility-granted") < 10)
    }

    @Test func rendersDarkAndAlternativeStyles() throws {
        let dark = try makeSampleModel()
        let compact = try makeSampleModel(style: .compact)
        let grid = try makeSampleModel(style: .grid)
        let gridDark = try makeSampleModel(style: .grid)
        try Snapshot.render(PanelBackdrop(dark: true) { PanelView(model: dark) }, size: size, dark: true, name: "panel-cards-dark")
        try Snapshot.render(PanelBackdrop(dark: true) { PanelView(model: gridDark) }, size: size, dark: true, name: "panel-grid-dark")
        try Snapshot.render(PanelBackdrop(dark: false) { PanelView(model: compact) }, size: size, name: "panel-compact-light")
        try Snapshot.render(PanelBackdrop(dark: false) { PanelView(model: grid) }, size: size, name: "panel-grid-light")
    }

    @Test func rendersPreviewBubbles() throws {
        let model = try makeSampleModel()
        for kind in [ClipKind.code, .color, .image, .text] {
            model.selectedID = try #require(model.items.first { $0.kind == kind }).id
            model.isPreviewing = true
            let payload = try #require(model.previewPayload())
            try Snapshot.render(
                PreviewBubbleView(payload: payload, arrowOnTrailingEdge: true, arrowCenterY: 60).padding(8),
                size: CGSize(width: 520, height: 400), name: "preview-\(kind.rawValue)"
            )
        }
    }

    /// 长文本在气泡里撑满视口(滚动才能看到其余部分),视口下半部分也有文字;短文本只占开头一行。
    @Test func rendersLongPreviewTextAcrossTheWholeViewport() throws {
        let model = try makeSampleModel()
        let item = try #require(model.items.first { $0.kind == .text })
        // 白底:位图默认透明、读出来是黑色,会把背景也算成文字
        func render(_ text: String, name: String) throws -> NSBitmapImageRep {
            try Snapshot.render(
                PreviewBubbleView(payload: PreviewPayload(item: item, text: text), arrowOnTrailingEdge: true, arrowCenterY: 60)
                    .padding(8).background(Color.white),
                size: CGSize(width: 520, height: 600), name: name
            )
        }
        // 画面上方 300 到 450 pt 是视口的下半部分(位图是 2 倍图)
        let lowerViewport = 600..<900
        let short = try render("A short note.", name: "preview-text-short")
        let long = try render(RenderCorpus.englishPassages.text(characters: 6_000), name: "preview-text-long")
        #expect(short.countPixels(red: 0, green: 0, blue: 0, tolerance: 90, rows: lowerViewport) == 0)
        #expect(long.countPixels(red: 0, green: 0, blue: 0, tolerance: 90, rows: lowerViewport) > 1_000)
    }

    @Test func rendersLongCodePreviewWithSyntaxColours() throws {
        let model = try makeSampleModel()
        let item = try #require(model.items.first { $0.kind == .code })
        let rep = try Snapshot.render(
            PreviewBubbleView(
                payload: PreviewPayload(item: item, text: RenderCorpus.codeLines.text(characters: 20_000)),
                arrowOnTrailingEdge: true, arrowCenterY: 60
            ).padding(8),
            size: CGSize(width: 520, height: 600), name: "preview-code-long"
        )
        #expect(rep.countPixels(red: 64, green: 168, blue: 245, tolerance: 40) > 100, "关键字的蓝色应画出来")
    }

    /// 同一块空白区域,四种情形各有各的提示:全部为空、手动列表为空、智能列表没有匹配、搜索无结果。
    @Test func rendersADifferentMessageForEachKindOfEmptyList() throws {
        let (model, _) = try makePanelModel([])
        let manual = try model.store.createList(name: "Work", color: .blue)
        let smart = try model.store.createList(name: "Today", color: .green, rules: SmartListRules(conditions: [.creationDate(.today)]))
        model.reload()

        func render(_ scope: ListScope, search: String = "", name: String) throws -> NSBitmapImageRep {
            model.showScope(scope)
            model.searchText = search
            return try Snapshot.render(PanelBackdrop(dark: false) { PanelView(model: model) }, size: size, name: name)
        }
        let all = try render(.all, name: "panel-empty-all")
        let list = try render(.list(manual), name: "panel-empty-list")
        let match = try render(.list(smart), name: "panel-empty-smart")
        let search = try render(.all, search: "zzz", name: "panel-empty-search")

        let renders = [all, list, match, search]
        for (index, first) in renders.enumerated() {
            for second in renders[(index + 1)...] {
                #expect(first.countPixelsDiffering(from: second, tolerance: 12) > 100)
            }
        }
    }

    /// 页脚的筛选按钮与状态文字:筛选时换成强调色并写明类型,没有筛选时全是灰色。
    @Test func theFooterShowsWhenATypeFilterIsActive() throws {
        let model = try makeSampleModel()
        model.showScope(.all)
        let accent = try #require(NSColor.controlAccentColor.usingColorSpace(.deviceRGB))
        func accentPixels(_ name: String) throws -> Int {
            try Snapshot.render(PanelFooterView(model: model), size: CGSize(width: Theme.panelWidth, height: 30), name: name).countPixels(
                red: Int((accent.redComponent * 255).rounded()), green: Int((accent.greenComponent * 255).rounded()),
                blue: Int((accent.blueComponent * 255).rounded()), tolerance: 16
            )
        }
        #expect(try accentPixels("panel-footer-unfiltered") < 10)

        model.showKind(.image)
        #expect(try accentPixels("panel-footer-filtered") > 40)
        try Snapshot.render(PanelBackdrop(dark: false) { PanelView(model: model) }, size: size, name: "panel-filtered-light")
        try Snapshot.render(PanelBackdrop(dark: true) { PanelView(model: model) }, size: size, dark: true, name: "panel-filtered-dark")
    }

    @Test func rendersDragPreviewCard() throws {
        let model = try makeSampleModel()
        let item = try #require(model.items.first { $0.title != nil })
        try Snapshot.render(DragPreviewCard(item: item).padding(16), size: CGSize(width: 290, height: 90), name: "drag-preview")
    }
}
