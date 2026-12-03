import AppKit
import UniformTypeIdentifiers

/// 备份与迁移:选择文件的面板在这里弹出,读写由 Core 的 `ClipArchive` 与 `HistoryImporter` 完成。
/// 各入口都返回 nil 表示用户在文件选择面板或确认对话框里取消了。
extension AppContext {
    private static var backupType: UTType {
        UTType(filenameExtension: ClipArchive.fileExtension, conformingTo: .data) ?? .data
    }

    func exportBackup(progress: @escaping (Int, Int) -> Void) async throws -> DataTransferModel.Outcome? {
        let panel = NSSavePanel()
        panel.allowedContentTypes = [Self.backupType]
        panel.nameFieldStringValue = "LyleClip Backup \(Date.now.formatted(.iso8601.year().month().day())).\(ClipArchive.fileExtension)"
        panel.canCreateDirectories = true
        guard panel.runModal() == .OK, let url = panel.url else { return nil }
        return .exported(items: try await ClipArchive(store: store).export(to: url, progress: progress))
    }

    func importBackup(progress: @escaping (Int, Int) -> Void) async throws -> DataTransferModel.Outcome? {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [Self.backupType]
        panel.prompt = String(localized: "Import")
        panel.allowsMultipleSelection = false
        guard panel.runModal() == .OK, let url = panel.url else { return nil }

        let current = settings.settings
        let summary = try await ClipArchive(store: store).importBackup(
            from: url, maxItems: current.maxItems, retentionDays: current.retentionDays, progress: progress
        )
        imageIndexer.start()
        return .imported(summary)
    }

    func importHistory(of app: ExternalApp, progress: @escaping (Int, Int) -> Void) async throws -> DataTransferModel.Outcome? {
        let panel = NSOpenPanel()
        panel.message = app.chooserMessage
        panel.prompt = String(localized: "Import")
        panel.canChooseFiles = true
        panel.canChooseDirectories = true
        panel.allowsMultipleSelection = false
        if FileManager.default.fileExists(atPath: app.defaultFolder.path) {
            panel.directoryURL = app.defaultFolder
        }
        guard panel.runModal() == .OK, let url = panel.url else { return nil }

        let library = try await app.openLibrary(at: url)
        guard try confirmHistoryLimit(for: app, itemCount: library.headers().count) else { return nil }

        let current = settings.settings
        let importer = HistoryImporter(
            store: store,
            policy: ExclusionPolicy(rules: current.exclusion),
            maxItems: current.maxItems,
            retentionDays: current.retentionDays,
            appName: { AppInfo.name(for: $0) }
        )
        let summary = try await importer.importHistory(from: library, progress: progress)
        imageIndexer.start()
        return .imported(summary)
    }

    /// 要导入的历史比"最多保留"还多时,让用户当场选择:调高上限后全部导入,还是只导入最新的。
    /// 返回 false 表示用户取消。
    private func confirmHistoryLimit(for app: ExternalApp, itemCount: Int) throws -> Bool {
        let current = settings.settings
        let needed = current.historyLimit(toHold: try store.clipCount() + itemCount)
        guard needed != current.maxItems else { return true }

        let newLimit = needed == 0 ? String(localized: "Unlimited") : String(localized: "\(needed) items")
        let alert = NSAlert()
        alert.alertStyle = .informational
        alert.messageText = String(localized: "This history is larger than LyleClip keeps")
        alert.informativeText = String(
            localized: "\(app.displayName) has \(itemCount) items, but LyleClip keeps up to \(current.maxItems). You can import all of them and set “Keep up to” to \(newLimit), or import only the newest."
        )
        alert.addButton(withTitle: String(localized: "Import All"))
        alert.addButton(withTitle: String(localized: "Import Newest Only"))
        alert.addButton(withTitle: String(localized: "Cancel"))
        switch alert.runModal() {
        case .alertFirstButtonReturn:
            settings.settings.maxItems = needed
            return true
        case .alertSecondButtonReturn:
            return true
        default:
            return false
        }
    }
}

/// 可以迁移历史的其他剪贴板应用。
enum ExternalApp: CaseIterable {
    case pasteNow, maccy

    var displayName: String {
        switch self {
        case .pasteNow: "PasteNow"
        case .maccy: "Maccy"
        }
    }

    var bundleIdentifier: String {
        switch self {
        case .pasteNow: "app.pastenow.PasteNow"
        case .maccy: "org.p0deje.Maccy"
        }
    }

    /// 只向系统查询应用是否存在,不碰对方的数据目录,因此不会触发 macOS 的"访问其他应用数据"授权提示。
    var isInstalled: Bool {
        NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleIdentifier) != nil
    }

    var defaultFolder: URL {
        switch self {
        case .maccy: MaccyLibrary.defaultFolder
        case .pasteNow: PasteNowLibrary.defaultFolder
        }
    }

    /// 选目录比选单个文件更稳妥:历史库旁边还有存放大数据的隐藏目录,整个目录一并读取才完整。
    var chooserMessage: String {
        switch self {
        case .maccy: String(localized: "Choose the folder that holds Maccy's history, then click Import.")
        case .pasteNow: String(localized: "Choose the folder that holds PasteNow's history, then click Import.")
        }
    }

    func openLibrary(at url: URL) async throws -> any ExternalHistory {
        switch self {
        case .maccy: try await MaccyLibrary.open(copying: url, pinnedListName: String(localized: "Pinned in Maccy"))
        case .pasteNow: try await PasteNowLibrary.open(copying: url)
        }
    }
}
