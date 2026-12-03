import AppKit
import SwiftUI
import Testing

/// 列表样式(卡片 / 紧凑 / 网格)的切换:顶栏切换器直达任一样式,切换后选中项仍在视野里。
@MainActor
@Suite(.keyWindow) struct PanelLayoutSwitchTests {
    private let viewport = CGSize(width: 360, height: 400)

    /// 与 PanelView 一样上报选中卡片的位置;列表独占整个窗口,这个位置就是它在视口里的位置。
    private struct ReportingList: View {
        @Bindable var model: PanelViewModel

        var body: some View {
            ClipListView(model: model)
                .coordinateSpace(name: PanelView.coordinateSpace)
                .onPreferenceChange(SelectedFramePreferenceKey.self) { model.selectedCardFrame = $0 }
        }
    }

    private func expectSelectedCardInView(_ model: PanelViewModel, _ context: String, sourceLocation: SourceLocation = #_sourceLocation) {
        guard let frame = model.selectedCardFrame else {
            Issue.record("\(context):没有上报选中卡片的位置", sourceLocation: sourceLocation)
            return
        }
        #expect(
            frame.minY >= -1 && frame.maxY <= viewport.height + 1,
            "\(context):选中卡片在 \(frame),视口高 \(viewport.height)", sourceLocation: sourceLocation
        )
    }

    // MARK: - 选中项保持可见

    @Test func selectedCardStaysInViewAcrossStyleChanges() throws {
        let (model, _) = try makePanelModel((0..<30).map { "item \($0)" })
        let rig = OffscreenMouseRig(ReportingList(model: model), size: viewport)
        defer { rig.close() }

        // 列表里的第 25 张,远在首屏之外
        model.select(try model.item("item 5"))
        rig.settle()
        expectSelectedCardInView(model, "卡片样式下选中后")

        for style in [ListStyle.grid, .compact, .cards, .grid] {
            model.settings.settings.listStyle = style
            rig.settle()
            expectSelectedCardInView(model, "切到 \(style) 后")
        }
    }

    // MARK: - 顶栏切换器

    /// 切换器在顶栏里的位置:贴着左边距,上边距 12 pt;垂直方向取切换器中线。
    private func segmentCenter(of style: ListStyle) -> CGPoint {
        let index = CGFloat(ListStyle.allCases.firstIndex(of: style) ?? 0)
        let segment = ListStyleSwitcher.segmentSize
        return CGPoint(
            x: Theme.listInset + ListStyleSwitcher.inset + index * (segment.width + ListStyleSwitcher.segmentSpacing) + segment.width / 2,
            y: 12 + segment.height / 2 + ListStyleSwitcher.inset
        )
    }

    @Test func clickingASegmentSwitchesStraightToThatStyle() throws {
        let (model, _) = try makePanelModel(["a"])
        let rig = OffscreenMouseRig(PanelHeaderView(model: model), size: CGSize(width: Theme.panelWidth, height: 60))
        defer { rig.close() }

        // 卡片 → 网格 → 紧凑 → 卡片 → 网格:每次点击都直达被点的样式,不必按顺序经过中间的样式
        for style in [ListStyle.grid, .compact, .cards, .grid] {
            rig.click(at: segmentCenter(of: style))
            #expect(model.settings.settings.listStyle == style, "点击 \(style) 之后")
        }
        #expect(model.columns == 2)
    }

    @Test(arguments: ListStyle.allCases)
    func everyStyleHasAnExistingSymbolAndAName(style: ListStyle) {
        #expect(NSImage(systemSymbolName: style.symbolName, accessibilityDescription: nil) != nil, "\(style.symbolName) 不是系统符号")
        #expect(!style.title.isEmpty)
    }
}
