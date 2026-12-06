import Foundation

/// 菜单栏图标与它的菜单里随状态变化的部分。「暂停记录」与「有新版本」是两件互不相干的事,各有各的呈现:
/// 暂停换符号,新版本加小圆点,两者可以同时存在。
struct StatusItemPresentation: Equatable {
    let symbolName: String
    let showsUpdateBadge: Bool
    let tooltip: String
    /// 菜单第一项的标题,点它去看新版本;没有新版本时为 nil,菜单里也就没有这一项。
    let updateMenuTitle: String?

    init(isPaused: Bool, availableVersion: String?) {
        symbolName = isPaused ? "pause.circle" : "doc.on.clipboard"
        showsUpdateBadge = availableVersion != nil
        let usage = String(localized: "Open LyleClip (right-click for more options)")
        if let version = availableVersion {
            tooltip = usage + "\n" + String(localized: "Version \(version) is available")
            updateMenuTitle = String(localized: "Version \(version) Is Available…")
        } else {
            tooltip = usage
            updateMenuTitle = nil
        }
    }
}
