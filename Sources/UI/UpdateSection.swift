import SwiftUI

/// 设置「关于」页里的更新一块:检查结果、检查按钮、自动检查开关。
struct UpdateSection: View {
    /// 检查结果一行里说的话。
    enum Status: Equatable {
        case hidden, checking, failed, upToDate
        case available(version: String)
    }

    var model: UpdateModel
    @Bindable var store: SettingsStore

    /// 一次只说一件事:正在检查 > 刚才没检查成 > 有新版本 > 已是最新。从没检查过就什么都不说。
    static func status(of model: UpdateModel) -> Status {
        if model.phase == .checking { return .checking }
        if model.phase == .failed { return .failed }
        if let release = model.availableRelease { return .available(version: release.version.text) }
        return model.phase == .checked ? .upToDate : .hidden
    }

    var body: some View {
        VStack(spacing: 8) {
            statusLine
            HStack {
                Button("Check for Updates") { Task { await model.checkNow() } }
                    .disabled(model.phase == .checking)
                if model.availableRelease != nil {
                    Button("View Release…") { model.openAvailableRelease() }
                        .buttonStyle(.borderedProminent)
                }
            }
            Toggle("Check for Updates Automatically", isOn: $store.settings.checksForUpdates)
            Text("Once a day, LyleClip asks GitHub whether a newer version exists. Nothing about you or your clipboard is sent.")
                .font(.footnote)
                .multilineTextAlignment(.center)
                .foregroundStyle(.secondary)
        }
        .frame(maxWidth: 360)
    }

    @ViewBuilder private var statusLine: some View {
        switch Self.status(of: model) {
        case .hidden:
            EmptyView()
        case .checking:
            HStack(spacing: 6) {
                ProgressView().controlSize(.small)
                Text("Checking for updates…")
            }
            .foregroundStyle(.secondary)
        case .failed:
            Label("Couldn't check for updates. Try again later.", systemImage: "exclamationmark.triangle.fill")
                .foregroundStyle(Color.orange)
        case .available(let version):
            Label("Version \(version) is available.", systemImage: "arrow.down.circle.fill")
                .foregroundStyle(Color.accentColor)
        case .upToDate:
            Label("LyleClip is up to date.", systemImage: "checkmark.circle.fill")
                .foregroundStyle(Color.green)
        }
    }
}
