import AppKit
import SwiftUI

/// 设置、查看器、各类编辑窗口与系统授权页的装配。
extension AppContext {
    func showSettings() {
        panelController.dismiss()
        let actions = SettingsActions(
            clearHistory: { [weak self] in self?.model.clearHistory() },
            revealDataFolder: { NSWorkspace.shared.activateFileViewerSelecting([DataDirectory.url()]) },
            exportBackup: { [weak self] progress in try await self?.exportBackup(progress: progress) },
            importBackup: { [weak self] progress in try await self?.importBackup(progress: progress) },
            importFromMaccy: { [weak self] progress in try await self?.importHistory(of: .maccy, progress: progress) },
            importFromPasteNow: { [weak self] progress in try await self?.importHistory(of: .pasteNow, progress: progress) },
            commandLineTool: CLIInstaller.standard,
            updates: updates
        )
        windows.presentSingleton(id: "settings") {
            SettingsWindow.make(
                store: settings, actions: actions,
                in: NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
            )
        }
    }

    func showPasteboardViewer() {
        panelController.dismiss()
        windows.presentSingleton(
            id: "viewer", title: String(localized: "Pasteboard Viewer"),
            content: PasteboardViewerView(inspector: PasteboardInspector())
        )
    }

    /// 面板上的「授予权限…」:面板退场,把用户带到系统设置里的授权列表。
    func requestAccessibility() {
        panelController.dismiss()
        Task { await AccessibilityPermission.requestAccess() }
    }

    func editText(of item: ClipItem) {
        panelController.dismiss()
        guard let text = try? store.fullContent(of: item.id) else { return }
        windows.presentTransient(title: String(localized: "Edit Text")) { [store] close in
            TextEditorForm(
                text: text,
                onSave: { newText in
                    run("edit text") { try store.setText(newText, for: item.id) }
                    close()
                },
                onCancel: close
            )
        }
    }

    func newTextClip() {
        panelController.dismiss()
        windows.presentTransient(title: String(localized: "New Text Clip")) { [model] close in
            TextEditorForm(
                text: "",
                canSave: { ClipBuilder.draft(text: $0) != nil },
                onSave: { text in
                    model.addTextClip(text)
                    close()
                },
                onCancel: close
            )
        }
    }

    /// 清空历史无法撤销:先让面板退场,再弹出确认框。取消键是默认键,误按回车不会清空。
    func confirmClearHistory(_ proceed: @escaping () -> Void) {
        panelController.dismiss()
        NSApp.activate()
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = String(localized: "Clear all clipboard history?")
        alert.informativeText = String(localized: "Items added to a list are kept.")
        alert.addButton(withTitle: String(localized: "Cancel"))
        let clear = alert.addButton(withTitle: String(localized: "Clear History"))
        clear.hasDestructiveAction = true
        if alert.runModal() == .alertSecondButtonReturn { proceed() }
    }

    func editTitle(of item: ClipItem) {
        panelController.dismiss()
        windows.presentTransient(title: String(localized: "Title")) { [store] close in
            TitleEditorForm(
                title: item.title,
                onSave: { newTitle in
                    run("set title") { try store.setTitle(newTitle, for: item.id) }
                    close()
                },
                onCancel: close
            )
        }
    }

    /// list 为 nil 表示新建。
    func editList(_ list: ClipList?) {
        panelController.dismiss()
        let title = list == nil ? String(localized: "New List") : String(localized: "Edit List")
        windows.presentTransient(title: title) { [store] close in
            ListEditorForm(
                name: list?.name ?? "", color: list?.color ?? .blue,
                onSave: { name, color in
                    run("save list") {
                        if var existing = list {
                            existing.name = name
                            existing.color = color
                            try store.update(existing)
                        } else {
                            try store.createList(name: name, color: color)
                        }
                    }
                    close()
                },
                onCancel: close
            )
        }
    }

    func editSmartList(_ list: ClipList?) {
        panelController.dismiss()
        let apps = (try? store.sourceApps()) ?? []
        let title = list == nil ? String(localized: "New Smart List") : String(localized: "Edit Smart List")
        windows.presentTransient(title: title) { [store] close in
            SmartListEditorView(
                list: list, apps: apps,
                onSave: { name, color, rules in
                    run("save smart list") {
                        if var existing = list {
                            existing.name = name
                            existing.color = color
                            existing.rules = rules
                            try store.update(existing)
                        } else {
                            try store.createList(name: name, color: color, rules: rules)
                        }
                    }
                    close()
                },
                onCancel: close
            )
        }
    }
}

private func run(_ action: String, _ body: () throws -> Void) {
    do { try body() } catch { Log.error("\(action) failed: \(error)") }
}
