import SwiftUI

/// 设置「存储」页:历史保留策略、备份与迁移、数据位置。
struct StorageSettingsTab: View {
    @Bindable var store: SettingsStore
    let actions: SettingsActions
    @State private var confirmingClear = false
    @State private var backupExport: DataTransferModel
    @State private var backupImport: DataTransferModel
    @State private var pasteNowImport: DataTransferModel
    @State private var maccyImport: DataTransferModel

    init(store: SettingsStore, actions: SettingsActions) {
        self.store = store
        self.actions = actions
        _backupExport = State(initialValue: DataTransferModel(runner: actions.exportBackup))
        _backupImport = State(initialValue: DataTransferModel(runner: actions.importBackup))
        _pasteNowImport = State(initialValue: DataTransferModel(runner: actions.importFromPasteNow))
        _maccyImport = State(initialValue: DataTransferModel(runner: actions.importFromMaccy))
    }

    var body: some View {
        Form {
            Section("History") {
                Picker("Keep up to", selection: $store.settings.maxItems) {
                    ForEach(AppSettings.historyLimitChoices, id: \.self) { Text("\($0) items").tag($0) }
                    Text("Unlimited").tag(0)
                }
                Picker("Delete items older than", selection: $store.settings.retentionDays) {
                    Text("Never").tag(0)
                    Text("1 day").tag(1)
                    Text("7 days").tag(7)
                    Text("30 days").tag(30)
                    Text("90 days").tag(90)
                    Text("1 year").tag(365)
                }
                Text("Items added to a list are never deleted automatically.")
                    .font(.footnote).foregroundStyle(.secondary)
            }
            Section {
                TransferRow(
                    title: "Export Backup…", runningTitle: "Exporting…", model: backupExport,
                    failureMessage: { _ in "The backup could not be saved." }
                )
                TransferRow(
                    title: "Import Backup…", runningTitle: "Importing…", model: backupImport,
                    failureMessage: ImportFailureMessages.backup
                )
            } header: {
                Text("Backup")
            } footer: {
                Text("A backup is one file with your history, lists and images. Import it on another Mac to pick up where you left off.")
            }
            Section {
                TransferRow(
                    title: "Import from PasteNow…", runningTitle: "Importing…", model: pasteNowImport,
                    failureMessage: ImportFailureMessages.pasteNow
                )
                TransferRow(
                    title: "Import from Maccy…", runningTitle: "Importing…", model: maccyImport,
                    failureMessage: ImportFailureMessages.maccy
                )
            } header: {
                Text("Import")
            } footer: {
                Text("Brings in your history from another clipboard app, along with its lists and pinned items. The original app's data is not changed.")
            }
            Section("Data") {
                Button("Show Data Folder in Finder", action: actions.revealDataFolder)
                Button("Clear History…", role: .destructive) { confirmingClear = true }
            }
        }
        .formStyle(.grouped)
        .confirmationDialog("Clear all clipboard history?", isPresented: $confirmingClear) {
            Button("Clear History", role: .destructive, action: actions.clearHistory)
        } message: {
            Text("Items added to a list are kept.")
        }
    }
}
