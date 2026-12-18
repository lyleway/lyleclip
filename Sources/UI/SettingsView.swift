import SwiftUI

/// 设置窗口需要宿主完成的动作(涉及存储、Finder、系统权限)。
struct SettingsActions {
    var clearHistory: () -> Void = {}
    var revealDataFolder: () -> Void = {}
    var exportBackup: DataTransferModel.Runner = { _ in nil }
    var importBackup: DataTransferModel.Runner = { _ in nil }
    var importFromMaccy: DataTransferModel.Runner = { _ in nil }
    var importFromPasteNow: DataTransferModel.Runner = { _ in nil }
    /// 命令行工具的安装位置;宿主不提供时设置里不出现这一项。
    var commandLineTool: CLIInstaller?
    /// 新版本的检查与提示;宿主不提供时「关于」页不出现这一块。
    var updates: UpdateModel?
}

struct GeneralSettingsTab: View {
    @Bindable var store: SettingsStore
    @State private var launchAtLogin = LoginItem.isEnabled
    @State private var accessibilityGranted = AccessibilityPermission.isTrusted

    var body: some View {
        Form {
            Section("Startup") {
                Toggle("Launch at Login", isOn: $launchAtLogin)
                    .onChange(of: launchAtLogin) { _, enabled in
                        do { try LoginItem.setEnabled(enabled) } catch {
                            Log.error("login item failed: \(error)")
                            launchAtLogin = LoginItem.isEnabled
                        }
                    }
            }
            Section("Appearance") {
                Toggle("Show Menu Bar Icon", isOn: $store.settings.showsMenuBarIcon)
                if !store.settings.showsMenuBarIcon {
                    Text("When hidden, use your shortcut to open the panel, or open LyleClip again to get to Settings. The icon still appears while recording is paused.")
                        .font(.footnote).foregroundStyle(.secondary)
                }
                Picker("Panel Position", selection: $store.settings.placement) {
                    Text("Right Edge").tag(PanelPlacement.right)
                    Text("Left Edge").tag(PanelPlacement.left)
                }
                Picker("List Style", selection: $store.settings.listStyle) {
                    ForEach(ListStyle.allCases, id: \.self) { Text($0.title).tag($0) }
                }
                Picker("Language", selection: $store.settings.language) {
                    Text("System Default").tag(AppLanguage.system)
                    // 语言名用各自的语言书写,不随界面语言翻译
                    Text(verbatim: "English").tag(AppLanguage.english)
                    Text(verbatim: "简体中文").tag(AppLanguage.simplifiedChinese)
                }
                Text("Language changes take effect after restarting LyleClip.")
                    .font(.footnote).foregroundStyle(.secondary)
            }
            Section("Pasting") {
                Toggle("Paste Automatically After Selecting", isOn: $store.settings.autoPaste)
                Toggle("Paste as Plain Text by Default", isOn: $store.settings.plainTextByDefault)
                Toggle("Move Items to the Top After Pasting", isOn: $store.settings.moveToTopAfterPasting)
                HStack {
                    Label(
                        accessibilityGranted ? "Accessibility access granted" : "Accessibility access is required for automatic pasting",
                        systemImage: accessibilityGranted ? "checkmark.circle.fill" : "exclamationmark.triangle.fill"
                    )
                    .foregroundStyle(accessibilityGranted ? Color.green : Color.orange)
                    Spacer()
                    if !accessibilityGranted {
                        Button("Grant Access…") { Task { await AccessibilityPermission.requestAccess() } }
                    }
                }
            }
            Section("Copying") {
                Toggle("Play a Sound When Something Is Copied", isOn: $store.settings.playsSoundOnCopy)
            }
        }
        .formStyle(.grouped)
        .onReceive(Timer.publish(every: 1.5, on: .main, in: .common).autoconnect()) { _ in
            accessibilityGranted = AccessibilityPermission.isTrusted
        }
    }
}

struct ShortcutsSettingsTab: View {
    @Bindable var store: SettingsStore
    var commandLineTool: CLIInstaller?

    var body: some View {
        Form {
            Section {
                LabeledContent("Show Panel") { HotKeyRecorder(spec: $store.settings.hotKey, isTaken: isTaken).fixedSize() }
                LabeledContent("Show Panel at Mouse Cursor") {
                    HotKeyRecorder(spec: $store.settings.cursorHotKey, isTaken: isTaken).fixedSize()
                }
                LabeledContent("Paste Latest as Plain Text") {
                    HotKeyRecorder(optionalSpec: $store.settings.pasteLatestPlainTextHotKey, isTaken: isTaken).fixedSize()
                }
                LabeledContent("Pause or Resume Recording") {
                    HotKeyRecorder(optionalSpec: $store.settings.pauseHotKey, isTaken: isTaken).fixedSize()
                }
            } footer: {
                Text("Click a field, then press the new key combination. It must include ⌘, ⌃ or ⌥. Press ⌫ to clear an optional shortcut.")
            }
            Section("In the Panel") {
                shortcutRow(String(localized: "Click"), "Select an item")
                shortcutRow(String(localized: "Double-click"), "Paste the item")
                shortcutRow(String(localized: "⇧ Click / ⌘ Click"), "Select several items")
                shortcutRow("↑ ↓", "Select an item")
                shortcutRow("⇧↑ ⇧↓", "Select several items")
                shortcutRow("⌘A", "Select all items")
                shortcutRow("⌃⇥ / ⌃⇧⇥", "Next / previous list")
                shortcutRow("⌥⇥ / ⌥⇧⇥", "Next / previous type")
                shortcutRow("↩", "Paste the selected items")
                shortcutRow("⇧↩", store.settings.plainTextByDefault ? "Paste with Original Formatting" : "Paste as Plain Text")
                shortcutRow("⌘1 – ⌘9", "Paste the Nth item")
                shortcutRow("Space / ⇧Space", "Preview the selected item")
                shortcutRow("⌘P", "Pin or unpin the panel")
                shortcutRow("⌘L", "Switch list style")
                shortcutRow("⌘N", "New text clip")
                shortcutRow("⌘⌫", "Delete the selected items")
                shortcutRow("⌘Z", "Undo delete")
                shortcutRow("Esc", "Clear selection and search, then close")
            }
            Section("Automation") {
                VStack(alignment: .leading, spacing: 6) {
                    Text("Shortcuts, Alfred and scripts can control LyleClip by opening these links:")
                        .foregroundStyle(.secondary)
                    // 一行一条、等宽显示:链接夹在句子里会在 "//" 处被折行
                    Text(verbatim: Self.automationLinks.joined(separator: "\n"))
                        .font(.system(.footnote, design: .monospaced))
                        .textSelection(.enabled)
                }
                .font(.footnote)
                if let commandLineTool { CommandLineToolRow(installer: commandLineTool) }
            }
            Section {
                Button("Restore Default Shortcuts") {
                    store.settings.hotKey = .defaultPanel
                    store.settings.cursorHotKey = .defaultCursor
                    store.settings.pasteLatestPlainTextHotKey = nil
                    store.settings.pauseHotKey = nil
                }
            }
        }
        .formStyle(.grouped)
    }

    private static let automationLinks = [AppCommand.pause, .resume, .show, .settings].map { "\(AppCommand.scheme)://\($0.rawValue)" }

    private var isTaken: (HotKeySpec) -> Bool { { [store] in store.settings.assignedHotKeys.contains($0) } }

    private func shortcutRow(_ keys: String, _ meaning: LocalizedStringKey) -> some View {
        LabeledContent { Text(keys).font(.system(.body, design: .monospaced)).foregroundStyle(.secondary) } label: { Text(meaning) }
    }
}

struct AboutSettingsTab: View {
    @Bindable var store: SettingsStore
    var updates: UpdateModel?
    private var version: String { AppIdentity.versionDisplay(of: .main) }

    var body: some View {
        VStack(spacing: 10) {
            Image(nsImage: .appIcon)
                .resizable()
                .frame(width: 84, height: 84)
            Text(verbatim: "LyleClip").font(.title2.weight(.semibold))
            Text("Version \(version)").foregroundStyle(.secondary)
            if let updates { UpdateSection(model: updates, store: store).padding(.top, 6) }
            AboutMetadata()
                .padding(.top, 10)
        }
        .padding(.vertical, 28)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

/// 关于页的作者、协议与链接,样式对齐 Agy 管家。
private struct AboutMetadata: View {
    private static let repositoryURL = URL(string: "https://github.com/lyleway/lyleclip")!
    private static let xURL = URL(string: "https://x.com/lylewayio")!

    var body: some View {
        Grid(alignment: .leading, horizontalSpacing: 16, verticalSpacing: 6) {
            valueRow("Author", value: "Lyleway")
            valueRow("License", value: "MIT License")
            linkRow("GitHub Repository", label: "lyleway/lyleclip", url: Self.repositoryURL)
            linkRow("X (Twitter)", label: "@lylewayio", url: Self.xURL)
        }
        .font(.footnote)
    }

    private func valueRow(_ label: LocalizedStringKey, value: String) -> some View {
        GridRow {
            Text(label).foregroundStyle(.secondary)
            Text(verbatim: value).textSelection(.enabled)
        }
    }

    private func linkRow(_ label: LocalizedStringKey, label value: String, url: URL) -> some View {
        GridRow {
            Text(label).foregroundStyle(.secondary)
            Link(destination: url) {
                HStack(spacing: 3) {
                    Text(verbatim: value)
                    Image(systemName: "arrow.up.right")
                }
            }
        }
    }
}
