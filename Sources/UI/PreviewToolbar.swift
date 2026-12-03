import SwiftUI

/// 预览底部的工具栏:拷贝按钮。拷贝之后按钮如实反馈结果,到点恢复原样。
struct PreviewToolbar: View {
    static let buttonSize = CGSize(width: 28, height: 24)

    /// 代码预览是深色底,图标要用浅色才看得清。
    let onDarkBackground: Bool
    let actions: PreviewActions
    /// 拷贝之后,按钮上的结果反馈保持多久再恢复原样。
    var feedbackDuration: Duration = .seconds(1.5)

    @State private var copyResult = CopyResult.idle

    private enum CopyResult {
        case idle, copied, failed
    }

    var body: some View {
        HStack {
            Spacer(minLength: 0)
            ToolbarIcon(symbol: copySymbol, help: copyHelp, tint: copyTint) {
                copyResult = actions.copy() ? .copied : .failed
            }
        }
        // 反馈到点恢复。再次点击会换掉 id,上一轮的等待随之取消,不会提前把新的反馈清掉。
        .task(id: copyResult) {
            guard copyResult != .idle else { return }
            do { try await Task.sleep(for: feedbackDuration) } catch { return }
            copyResult = .idle
        }
    }

    private var idleTint: Color { onDarkBackground ? Color.white.opacity(0.65) : Color.secondary }

    private var copySymbol: String {
        switch copyResult {
        case .idle: "doc.on.doc"
        case .copied: "checkmark"
        case .failed: "exclamationmark.triangle"
        }
    }

    private var copyHelp: LocalizedStringKey {
        switch copyResult {
        case .idle: "Copy"
        case .copied: "Copied"
        case .failed: "Couldn't copy"
        }
    }

    private var copyTint: Color {
        switch copyResult {
        case .idle: idleTint
        case .copied: .green
        case .failed: .orange
        }
    }
}

private struct ToolbarIcon: View {
    let symbol: String
    let help: LocalizedStringKey
    let tint: Color
    let action: () -> Void

    @State private var isHovering = false

    var body: some View {
        Button(action: action) {
            Image(systemName: symbol)
                .font(.system(size: 13))
                .foregroundStyle(tint)
                .frame(width: PreviewToolbar.buttonSize.width, height: PreviewToolbar.buttonSize.height)
                .background(RoundedRectangle(cornerRadius: 6, style: .continuous).fill(tint.opacity(isHovering ? 0.16 : 0)))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { isHovering = $0 }
        .help(help)
        .accessibilityLabel(help)
    }
}
