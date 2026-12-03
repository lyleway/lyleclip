import SwiftUI

/// 智能列表编辑器里的一行条件。保留各字段各自的取值,切换字段再切回来不会丢失输入。
struct ConditionDraft: Identifiable, Equatable {
    enum Field: String, CaseIterable {
        case creationDate, sourceApp, contentType, textContains, fileExtension

        var label: LocalizedStringKey {
            switch self {
            case .creationDate: "Creation Date"
            case .sourceApp: "From the App"
            case .contentType: "Content Type"
            case .textContains: "Text Contains"
            case .fileExtension: "File Extension"
            }
        }
    }

    let id = UUID()
    var field: Field = .creationDate
    var period: DatePeriod = .today
    var appBundleID = ""
    var kind: ClipKind = .text
    var text = ""

    init() {}

    init(_ condition: SmartCondition) {
        switch condition {
        case .creationDate(let value): field = .creationDate; period = value
        case .sourceApp(let bundleID): field = .sourceApp; appBundleID = bundleID
        case .contentType(let value): field = .contentType; kind = value
        case .textContains(let value): field = .textContains; text = value
        case .fileExtension(let value): field = .fileExtension; text = value
        }
    }

    /// 条件尚未填完整(如没选应用)时为 nil,保存时被忽略。
    var condition: SmartCondition? {
        switch field {
        case .creationDate: .creationDate(period)
        case .sourceApp: appBundleID.isEmpty ? nil : .sourceApp(bundleID: appBundleID)
        case .contentType: .contentType(kind)
        case .textContains: text.isEmpty ? nil : .textContains(text)
        case .fileExtension: text.isEmpty ? nil : .fileExtension(text)
        }
    }
}

extension DatePeriod {
    var label: LocalizedStringKey {
        switch self {
        case .today: "is Today"
        case .yesterday: "is Yesterday"
        case .last7Days: "is in the Last 7 Days"
        case .last30Days: "is in the Last 30 Days"
        }
    }
}

extension ClipKind {
    var label: LocalizedStringKey {
        switch self {
        case .text: "Text"
        case .link: "Link"
        case .code: "Code"
        case .color: "Color"
        case .image: "Image"
        case .file: "File"
        }
    }
}

/// 智能列表编辑器:对应官网演示的 "Contains messages that match [All] of following conditions"。
struct SmartListEditorView: View {
    @State private var name: String
    @State private var color: ListColor
    @State private var match: SmartListRules.Match
    @State private var rows: [ConditionDraft]
    let apps: [SourceApp]
    let onSave: (String, ListColor, SmartListRules) -> Void
    let onCancel: () -> Void

    init(
        list: ClipList?, apps: [SourceApp],
        onSave: @escaping (String, ListColor, SmartListRules) -> Void, onCancel: @escaping () -> Void
    ) {
        _name = State(initialValue: list?.name ?? "")
        _color = State(initialValue: list?.color ?? .purple)
        _match = State(initialValue: list?.rules?.match ?? .all)
        let existing = list?.rules?.conditions.map(ConditionDraft.init) ?? []
        _rows = State(initialValue: existing.isEmpty ? [ConditionDraft()] : existing)
        self.apps = apps
        self.onSave = onSave
        self.onCancel = onCancel
    }

    private var trimmedName: String { name.trimmingCharacters(in: .whitespacesAndNewlines) }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            TextField("List Name", text: $name).textFieldStyle(.roundedBorder)
            ColorSwatchRow(selection: $color)

            HStack(spacing: 6) {
                Text("Contains items that match")
                Picker("", selection: $match) {
                    Text("All").tag(SmartListRules.Match.all)
                    Text("Any").tag(SmartListRules.Match.any)
                }
                .labelsHidden()
                .fixedSize()
                Text("of the following conditions:")
            }

            VStack(spacing: 8) {
                ForEach($rows) { $row in
                    ConditionRowView(row: $row, apps: apps, canRemove: rows.count > 1,
                                     onRemove: { rows.removeAll { $0.id == row.id } },
                                     onAdd: { addRow(after: row.id) })
                }
            }
            .padding(10)
            .background(RoundedRectangle(cornerRadius: 8, style: .continuous).stroke(Color.primary.opacity(0.15)))

            FormButtons(canSave: !trimmedName.isEmpty, onSave: save, onCancel: onCancel)
        }
        .padding(18)
        .frame(width: 560)
    }

    private func addRow(after id: UUID) {
        let index = rows.firstIndex { $0.id == id }.map { $0 + 1 } ?? rows.count
        rows.insert(ConditionDraft(), at: index)
    }

    private func save() {
        onSave(trimmedName, color, SmartListRules(match: match, conditions: rows.compactMap(\.condition)))
    }
}

private struct ConditionRowView: View {
    @Binding var row: ConditionDraft
    let apps: [SourceApp]
    let canRemove: Bool
    let onRemove: () -> Void
    let onAdd: () -> Void

    var body: some View {
        HStack(spacing: 8) {
            Picker("", selection: $row.field) {
                ForEach(ConditionDraft.Field.allCases, id: \.self) { Text($0.label).tag($0) }
            }
            .labelsHidden()
            .frame(width: 160)

            valueEditor.frame(maxWidth: .infinity, alignment: .leading)

            roundButton("minus", action: onRemove).disabled(!canRemove)
            roundButton("plus", action: onAdd)
        }
    }

    @ViewBuilder private var valueEditor: some View {
        switch row.field {
        case .creationDate:
            Picker("", selection: $row.period) {
                ForEach(DatePeriod.allCases, id: \.self) { Text($0.label).tag($0) }
            }.labelsHidden()
        case .sourceApp:
            Picker("", selection: $row.appBundleID) {
                Text("Choose App…").tag("")
                ForEach(appChoices) { Text(verbatim: $0.name).tag($0.bundleID) }
            }.labelsHidden()
        case .contentType:
            Picker("", selection: $row.kind) {
                ForEach(ClipKind.allCases, id: \.self) { Text($0.label).tag($0) }
            }.labelsHidden()
        case .textContains, .fileExtension:
            TextField(row.field == .fileExtension ? "pdf" : "Text", text: $row.text).textFieldStyle(.roundedBorder)
        }
    }

    /// 已保存的规则可能引用历史里已经没有的应用,仍要出现在选项里,否则选择器会显示空白。
    private var appChoices: [SourceApp] {
        guard !row.appBundleID.isEmpty, !apps.contains(where: { $0.bundleID == row.appBundleID }) else { return apps }
        return [SourceApp(bundleID: row.appBundleID, name: row.appBundleID)] + apps
    }

    private func roundButton(_ symbol: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: symbol).font(.system(size: 10, weight: .semibold)).frame(width: 20, height: 20)
                .overlay(Circle().stroke(Color.primary.opacity(0.25)))
        }
        .buttonStyle(.plain)
    }
}
