import SwiftUI

/// 设置里的一行:触发导入 / 导出的按钮,右侧显示进度、结果或失败原因。
struct TransferRow: View {
    let title: LocalizedStringKey
    let runningTitle: LocalizedStringKey
    var model: DataTransferModel
    let failureMessage: (DataTransferModel.Failure) -> LocalizedStringKey

    var body: some View {
        HStack {
            Button(title) { Task { await model.start() } }
                .disabled(model.isRunning)
            Spacer()
            status
        }
    }

    /// 结果和失败原因可能很长:纵向按内容撑开而不是截断,自适应大小的窗口才会随之长高。
    @ViewBuilder private var status: some View {
        switch model.state {
        case .idle:
            EmptyView()
        case .running(let done, let total):
            HStack(spacing: 8) {
                Text(runningTitle).foregroundStyle(.secondary)
                if total > 0 { ProgressView(value: Double(done), total: Double(total)).frame(width: 90) }
            }
        case .finished(.imported(let summary)):
            VStack(alignment: .trailing, spacing: 2) {
                done(summary.imported == 1 ? "Imported 1 item" : "Imported \(summary.imported) items")
                if summary.skipped > summary.leftOutByLimits {
                    note("\(summary.skipped - summary.leftOutByLimits) skipped: already in your history, excluded by your settings, or not supported")
                }
                if summary.leftOutByLimits > 0 {
                    note("\(summary.leftOutByLimits) didn't fit your history limits. Loosen “Keep up to” or “Delete items older than” in Settings → Storage, then import again.")
                }
            }
        case .finished(.exported(let items)):
            done(items == 1 ? "Exported 1 item" : "Exported \(items) items")
        case .failed(let failure):
            Label(failureMessage(failure), systemImage: "exclamationmark.triangle.fill")
                .foregroundStyle(.orange)
                .multilineTextAlignment(.trailing)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private func done(_ message: LocalizedStringKey) -> some View {
        Label(message, systemImage: "checkmark.circle.fill").foregroundStyle(.green)
    }

    private func note(_ message: LocalizedStringKey) -> some View {
        Text(message)
            .font(.footnote)
            .foregroundStyle(.secondary)
            .multilineTextAlignment(.trailing)
            .fixedSize(horizontal: false, vertical: true)
    }
}
