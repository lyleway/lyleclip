import SwiftUI

/// 表单底部的"取消 / 保存"按钮。
struct FormButtons: View {
    var canSave: Bool
    /// 多行编辑器里回车要用来换行,保存改用 ⌘↩;单行表单保持回车保存。
    var saveWithCommand = false
    let onSave: () -> Void
    let onCancel: () -> Void

    var body: some View {
        HStack {
            Spacer()
            Button("Cancel", action: onCancel)
                .keyboardShortcut(.cancelAction)
            Button("Save", action: onSave)
                .keyboardShortcut(saveWithCommand ? KeyboardShortcut(.return, modifiers: .command) : .defaultAction)
                .buttonStyle(.borderedProminent)
                .disabled(!canSave)
        }
    }
}

struct TextEditorForm: View {
    @State private var text: String
    @FocusState private var isFocused: Bool
    /// 当前文本能不能保存。新建文本剪贴要求有实际内容,编辑已有文本只要求非空。
    let canSave: (String) -> Bool
    let onSave: (String) -> Void
    let onCancel: () -> Void

    init(
        text: String,
        canSave: @escaping (String) -> Bool = { !$0.isEmpty },
        onSave: @escaping (String) -> Void,
        onCancel: @escaping () -> Void
    ) {
        _text = State(initialValue: text)
        self.canSave = canSave
        self.onSave = onSave
        self.onCancel = onCancel
    }

    var body: some View {
        VStack(spacing: 12) {
            TextEditor(text: $text)
                .focused($isFocused)
                .font(.system(size: 13, design: .monospaced))
                .scrollContentBackground(.hidden)
                .padding(6)
                .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Color(nsColor: .textBackgroundColor)))
                .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).stroke(Color.primary.opacity(0.12)))
                .frame(height: 260)
            FormButtons(canSave: canSave(text), saveWithCommand: true, onSave: { onSave(text) }, onCancel: onCancel)
        }
        .padding(16)
        .frame(width: 520)
        .onAppear { isFocused = true }
    }
}

struct TitleEditorForm: View {
    @State private var title: String
    let onSave: (String?) -> Void
    let onCancel: () -> Void

    init(title: String?, onSave: @escaping (String?) -> Void, onCancel: @escaping () -> Void) {
        _title = State(initialValue: title ?? "")
        self.onSave = onSave
        self.onCancel = onCancel
    }

    var body: some View {
        VStack(spacing: 14) {
            TextField("Title", text: $title)
                .textFieldStyle(.roundedBorder)
                .onSubmit { onSave(title) }
            // 标题为空即清除标题,所以保存永远可用
            FormButtons(canSave: true, onSave: { onSave(title) }, onCancel: onCancel)
        }
        .padding(16)
        .frame(width: 360)
    }
}

/// 新建 / 编辑手动列表:名称 + 颜色。
struct ListEditorForm: View {
    @State private var name: String
    @State private var color: ListColor
    let onSave: (String, ListColor) -> Void
    let onCancel: () -> Void

    init(name: String, color: ListColor, onSave: @escaping (String, ListColor) -> Void, onCancel: @escaping () -> Void) {
        _name = State(initialValue: name)
        _color = State(initialValue: color)
        self.onSave = onSave
        self.onCancel = onCancel
    }

    private var trimmedName: String { name.trimmingCharacters(in: .whitespacesAndNewlines) }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            TextField("List Name", text: $name)
                .textFieldStyle(.roundedBorder)
                .onSubmit(save)
            ColorSwatchRow(selection: $color)
            FormButtons(canSave: !trimmedName.isEmpty, onSave: save, onCancel: onCancel)
        }
        .padding(16)
        .frame(width: 360)
    }

    private func save() {
        guard !trimmedName.isEmpty else { return }
        onSave(trimmedName, color)
    }
}

struct ColorSwatchRow: View {
    @Binding var selection: ListColor

    var body: some View {
        HStack(spacing: 10) {
            ForEach(ListColor.allCases, id: \.self) { color in
                Button { selection = color } label: {
                    Circle()
                        .fill(color.swiftUIColor)
                        .frame(width: 20, height: 20)
                        .overlay(Circle().strokeBorder(Color.primary.opacity(selection == color ? 0.8 : 0), lineWidth: 2).padding(-3))
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Text(color.rawValue))
            }
        }
    }
}
