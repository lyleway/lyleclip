import Foundation

/// 把条目交给宿主:粘贴到当前应用,或只放进剪贴板。
extension PanelViewModel {
    /// ⌘1…⌘9:position 从 1 开始。
    func quickPaste(position: Int) {
        guard items.indices.contains(position - 1) else { return }
        paste(items[position - 1])
    }

    func pasteSelected(mode: PasteMode? = nil) {
        paste(selectedItems, mode: mode)
    }

    func paste(_ item: ClipItem, mode: PasteMode? = nil) {
        paste([item], mode: mode)
    }

    func paste(_ targets: [ClipItem], mode: PasteMode? = nil) {
        guard let delivery = delivery(of: targets, mode: mode) else { return }
        actions.paste(delivery.items, delivery.mode)
    }

    /// ⌘C:只放进剪贴板,不向当前应用发送粘贴。
    func copySelected(mode: PasteMode? = nil) {
        copy(selectedItems, mode: mode)
    }

    /// 返回内容是否真的写进了剪贴板。预览里的拷贝按钮据此告诉用户成没成功。
    @discardableResult
    func copy(_ targets: [ClipItem], mode: PasteMode? = nil) -> Bool {
        guard let delivery = delivery(of: targets, mode: mode) else { return false }
        return actions.copy(delivery.items, delivery.mode)
    }

    /// ⇧↩ 使用与默认相反的粘贴方式。
    var alternatePasteMode: PasteMode {
        settings.settings.plainTextByDefault ? .original : .plainText
    }

    /// 多条的顺序:手动列表按用户排好的顺序(排序就是为了决定顺序);其余视图按复制的先后(最早的在最前),
    /// 因为列表里最新的在上面,而编号列表和连续引用都应该是 1、2、3 的顺序,而不是倒过来。
    private func delivery(of targets: [ClipItem], mode: PasteMode?) -> (items: [ClipItem], mode: PasteMode)? {
        guard !targets.isEmpty else { return nil }
        let defaultMode: PasteMode = settings.settings.plainTextByDefault ? .plainText : .original
        let ordered = isManualListScope ? targets : targets.sorted { ($0.date, $0.id) < ($1.date, $1.id) }
        return (ordered, mode ?? defaultMode)
    }
}
