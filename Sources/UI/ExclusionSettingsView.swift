import AppKit
import SwiftUI

/// 忽略规则:来源应用、剪贴板类型、文本正则(与官网 "Exclusion Rules" 对应)。
struct ExclusionSettingsTab: View {
    @Bindable var store: SettingsStore

    var body: some View {
        Form {
            Section {
                Toggle("Ignore Content from Other Devices", isOn: $store.settings.exclusion.ignoresOtherDevices)
            } footer: {
                Text("Content copied on your iPhone, iPad or another Mac and shared through Universal Clipboard is not recorded.")
            }
            Section {
                ForEach(store.settings.exclusion.bundleIDs, id: \.self) { bundleID in
                    HStack(spacing: 8) {
                        appIcon(bundleID)
                        Text(verbatim: AppInfo.name(for: bundleID))
                        Spacer()
                        removeButton { store.settings.exclusion.bundleIDs.removeAll { $0 == bundleID } }
                    }
                }
                addAppMenu
            } header: {
                Text("Ignored Apps")
            } footer: {
                Text("Nothing copied from these apps is recorded. Password managers are ignored by default.")
            }

            StringListSection(
                title: "Ignored Pasteboard Types",
                footer: "Apps mark secrets with types such as org.nspasteboard.ConcealedType.",
                placeholder: "com.example.type",
                items: $store.settings.exclusion.pasteboardTypes,
                isValid: { !$0.isEmpty }
            )
            StringListSection(
                title: "Ignored Text Patterns",
                footer: "Copied text matching any regular expression is not recorded.",
                placeholder: "^sk-[A-Za-z0-9]+$",
                items: $store.settings.exclusion.regexPatterns,
                isValid: ExclusionPolicy.isValidPattern
            )
            Section {
                Button("Restore Default Rules") { store.settings.exclusion = ExclusionRules() }
            }
        }
        .formStyle(.grouped)
    }

    private var addAppMenu: some View {
        Menu("Add App…") {
            Button("Choose Application…", action: chooseApplication)
            let candidates = AppInfo.runningApps().filter { !store.settings.exclusion.bundleIDs.contains($0.bundleID) }
            if !candidates.isEmpty {
                Divider()
                ForEach(candidates) { app in
                    Button(app.name) { store.settings.exclusion.bundleIDs.append(app.bundleID) }
                }
            }
        }
        .fixedSize()
    }

    private func chooseApplication() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.application]
        panel.directoryURL = URL(fileURLWithPath: "/Applications")
        panel.allowsMultipleSelection = false
        guard panel.runModal() == .OK, let url = panel.url, let bundleID = AppInfo.bundleID(at: url),
              !store.settings.exclusion.bundleIDs.contains(bundleID) else { return }
        store.settings.exclusion.bundleIDs.append(bundleID)
    }

    @ViewBuilder private func appIcon(_ bundleID: String) -> some View {
        if let icon = IconCache.appIcon(bundleID: bundleID) {
            Image(nsImage: icon).resizable().frame(width: 20, height: 20)
        } else {
            Image(systemName: "app.dashed").frame(width: 20, height: 20).foregroundStyle(.secondary)
        }
    }
}

private func removeButton(action: @escaping () -> Void) -> some View {
    Button(action: action) { Image(systemName: "minus.circle.fill").foregroundStyle(.secondary) }
        .buttonStyle(.plain)
}

/// 可增删字符串的列表分区,带输入校验。
private struct StringListSection: View {
    let title: LocalizedStringKey
    let footer: LocalizedStringKey
    let placeholder: String
    @Binding var items: [String]
    let isValid: (String) -> Bool
    @State private var draft = ""

    private var trimmed: String { draft.trimmingCharacters(in: .whitespaces) }
    private var canAdd: Bool { !trimmed.isEmpty && isValid(trimmed) && !items.contains(trimmed) }

    var body: some View {
        Section {
            ForEach(items, id: \.self) { item in
                HStack {
                    Text(verbatim: item).font(.system(.body, design: .monospaced)).lineLimit(1).truncationMode(.middle)
                    Spacer()
                    removeButton { items.removeAll { $0 == item } }
                }
            }
            HStack {
                TextField(placeholder, text: $draft)
                    .textFieldStyle(.roundedBorder)
                    .onSubmit(add)
                Button("Add", action: add).disabled(!canAdd)
            }
            if !trimmed.isEmpty && !isValid(trimmed) {
                Text("Invalid pattern").font(.footnote).foregroundStyle(.red)
            }
        } header: {
            Text(title)
        } footer: {
            Text(footer)
        }
    }

    private func add() {
        guard canAdd else { return }
        items.append(trimmed)
        draft = ""
    }
}
