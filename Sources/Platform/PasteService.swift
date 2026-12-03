import AppKit

/// 选中条目后的完整粘贴流程:写剪贴板 → 面板让出键盘焦点 → 向原应用发送 ⌘V。只拷贝时止于让出焦点。
@MainActor
final class PasteService {
    private let store: ClipStore
    private let settings: SettingsStore
    private let writer: PasteboardWriter
    private let dismissPanel: () -> Void

    /// - Parameter dismissPanel: 让面板离开键盘焦点(普通面板收起,固定的面板留在屏幕上)。
    ///   它必须在返回时就已完成,合成的 ⌘V 会发给当前持有键盘焦点的窗口。
    init(store: ClipStore, settings: SettingsStore, pasteboard: NSPasteboard = .general, dismissPanel: @escaping () -> Void) {
        self.store = store
        self.settings = settings
        self.dismissPanel = dismissPanel
        writer = PasteboardWriter(pasteboard: pasteboard, store: store)
    }

    /// `items` 按粘贴顺序给出(多条时最早复制的在前)。
    func paste(_ items: [ClipItem], mode: PasteMode) {
        guard putOnPasteboard(items, mode: mode) else { return }
        guard settings.settings.autoPaste else { return }
        // 没有权限时内容已在剪贴板里,用户手动 ⌘V 即可;授权入口是面板顶部的提示条和设置页,这里不打扰
        guard AccessibilityPermission.isTrusted else { return }
        // 面板让出焦点后原应用才会重新成为按键的接收方,等一小会儿再发送按键
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.08) { KeystrokeInjector.pasteShortcut() }
    }

    /// 只放进剪贴板,不向原应用发送 ⌘V。返回是否写入成功。
    @discardableResult
    func copy(_ items: [ClipItem], mode: PasteMode) -> Bool {
        putOnPasteboard(items, mode: mode)
    }

    /// 写入剪贴板并让面板让出键盘焦点;写入失败时什么都不改变,返回 false。
    @discardableResult
    private func putOnPasteboard(_ items: [ClipItem], mode: PasteMode) -> Bool {
        do {
            try writer.write(items, mode: mode)
        } catch {
            Log.error("paste failed: \(error)")
            return false
        }
        // 提到最前只是整理历史,失败不能连累已经写好的内容
        if settings.settings.moveToTopAfterPasting {
            do { try store.touch(ids: items.map(\.id)) } catch { Log.error("move to top after paste failed: \(error)") }
        }
        dismissPanel()
        return true
    }
}
