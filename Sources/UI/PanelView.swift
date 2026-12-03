import SwiftUI

/// 面板根视图。背景(毛玻璃、圆角、阴影)由宿主窗口提供,这里保持透明。
struct PanelView: View {
    static let coordinateSpace = "lyleclip.panel"

    @Bindable var model: PanelViewModel

    var body: some View {
        VStack(spacing: 0) {
            PanelHeaderView(model: model)
            ListTabsView(model: model)
            if model.needsAccessibilityGrant { AccessibilityHintBar(model: model) }
            ClipListView(model: model)
            PanelFooterView(model: model)
        }
        .frame(width: Theme.panelWidth)
        .frame(maxHeight: .infinity)
        .coordinateSpace(name: Self.coordinateSpace)
        .onPreferenceChange(SelectedFramePreferenceKey.self) { model.selectedCardFrame = $0 }
    }
}
