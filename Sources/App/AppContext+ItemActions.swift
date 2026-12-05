import AppKit
import UniformTypeIdentifiers

/// 卡片右键菜单里按内容出现的动作:打开链接、在访达中显示、另存为文件、复制图片里的文字、打开图片里的网址。
extension AppContext {
    func perform(_ action: ClipItemAction, on item: ClipItem) {
        panelController.dismiss()
        switch action {
        case .openLink: openLink(item)
        case .showInFinder: revealInFinder(item)
        case .saveToFile: saveToFile(item)
        case .copyImageText: copyImageText(of: item)
        case .openImageLink(let url): NSWorkspace.shared.open(url)
        }
    }

    /// 与粘贴历史一样带上内部标记,复制出来的文字不会被当成新的剪贴板记录再存一遍。
    private func copyImageText(of item: ClipItem) {
        guard let text = try? store.recognizedText(of: item.id), !text.isEmpty else { return }
        PasteboardWriter(store: store).write(text: text)
    }

    private func openLink(_ item: ClipItem) {
        guard let text = try? store.fullContent(of: item.id),
              let url = URL(string: text.trimmingCharacters(in: .whitespacesAndNewlines)) else { return }
        NSWorkspace.shared.open(url)
    }

    /// 文件条目的内容是换行分隔的路径;已被移走的文件访达会自行忽略。
    private func revealInFinder(_ item: ClipItem) {
        guard let paths = try? store.fullContent(of: item.id) else { return }
        NSWorkspace.shared.activateFileViewerSelecting(paths.split(separator: "\n").map { URL(fileURLWithPath: String($0)) })
    }

    private func saveToFile(_ item: ClipItem) {
        let file: SavableFile
        do { file = try savableFile(for: item) } catch {
            Log.error("save file failed: \(error)")
            return
        }
        NSApp.activate()
        let panel = NSSavePanel()
        panel.allowedContentTypes = [file.type]
        panel.nameFieldStringValue = file.name
        panel.canCreateDirectories = true
        guard panel.runModal() == .OK, let url = panel.url else { return }
        do {
            try file.data.write(to: url, options: .atomic)
        } catch {
            Log.error("save file failed: \(error)")
            showFailureAlert(String(localized: "The file could not be saved."))
        }
    }

    private struct SavableFile {
        let data: Data
        let name: String
        let type: UTType
    }

    /// 图片原样存出(保留原有格式);文本以 UTF-8 存成 .txt,有标题时用标题作文件名。
    private func savableFile(for item: ClipItem) throws -> SavableFile {
        if let imageURL = store.imageURL(for: item) {
            let fileExtension = imageURL.pathExtension
            return SavableFile(
                data: try Data(contentsOf: imageURL),
                name: "\(String(localized: "Image")).\(fileExtension)",
                type: UTType(filenameExtension: fileExtension) ?? .png
            )
        }
        guard let text = try store.fullContent(of: item.id) else { throw PasteboardWriteError.contentUnavailable(item.id) }
        let title = item.title.flatMap { $0.isEmpty ? nil : $0 } ?? String(localized: "Text")
        return SavableFile(data: Data(text.utf8), name: "\(title).txt", type: .plainText)
    }

    /// 不添加按钮时 AppKit 自带一个随系统语言本地化的"好"按钮。
    func showFailureAlert(_ message: String) {
        NSApp.activate()
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = message
        alert.runModal()
    }
}
