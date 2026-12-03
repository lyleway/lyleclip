import Foundation
import Testing

/// 一次粘贴动作:按顺序传给宿主的条目预览与粘贴方式。
struct PastedBatch: Equatable {
    let previews: [String]
    let mode: PasteMode
}

@MainActor
final class PanelRecorder {
    var pasted: [PastedBatch] = []
    var copied: [PastedBatch] = []
    var dismissCount = 0
    /// 模拟剪贴板写入失败(条目已被删除、图片文件丢失等)。
    var copySucceeds = true
}

/// 内存库里按顺序存入 `texts`(越靠后越新),列表因此按相反顺序展示。粘贴与关闭动作记录在返回的 recorder 里。
@MainActor
func makePanelModel(_ texts: [String]) throws -> (PanelViewModel, PanelRecorder) {
    let store = try makeStore()
    let base = Date(timeIntervalSince1970: 1_700_000_000)
    for (offset, text) in texts.enumerated() {
        try store.save(makeDraft(text, date: base + Double(offset)))
    }
    let model = PanelViewModel(store: store, settings: SettingsStore(defaults: makeIsolatedDefaults()))
    let recorder = PanelRecorder()
    model.actions.paste = { recorder.pasted.append(PastedBatch(previews: $0.map(\.preview), mode: $1)) }
    model.actions.copy = {
        recorder.copied.append(PastedBatch(previews: $0.map(\.preview), mode: $1))
        return recorder.copySucceeds
    }
    model.actions.dismiss = { recorder.dismissCount += 1 }
    return (model, recorder)
}

/// 顶栏上各控件的落点(面板坐标系,原点在左上角):按顶栏的布局推算,点击测试据此落点。
extension PanelHeaderView {
    /// 顶栏一行的垂直中线,取切换器的中线。
    static var rowCenterY: CGFloat { 12 + ListStyleSwitcher.segmentSize.height / 2 + ListStyleSwitcher.inset }

    /// 图钉在右侧,挨着设置按钮的左边。
    static var pinButtonCenter: CGPoint {
        CGPoint(x: Theme.panelWidth - Theme.listInset - iconButtonSize * 1.5 - iconButtonSpacing, y: rowCenterY)
    }

    static var gearButtonCenter: CGPoint {
        CGPoint(x: Theme.panelWidth - Theme.listInset - iconButtonSize / 2, y: rowCenterY)
    }

    /// 搜索框里偏左的一点:切换器之后、放大镜图标之后。
    static var searchFieldPoint: CGPoint {
        let segment = ListStyleSwitcher.segmentSize
        let count = CGFloat(ListStyle.allCases.count)
        let switcherWidth = count * segment.width + (count - 1) * ListStyleSwitcher.segmentSpacing + 2 * ListStyleSwitcher.inset
        return CGPoint(x: Theme.listInset + switcherWidth + 10 + 40, y: rowCenterY)
    }
}

extension PanelViewModel {
    /// 当前选中项的预览文字,按列表顺序。
    var selectedPreviews: [String] { selectedItems.map(\.preview) }

    func item(_ preview: String) throws -> ClipItem {
        try #require(items.first { $0.preview == preview })
    }
}
