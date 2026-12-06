import SwiftUI

/// 设置「关于」页里的更新一块:检查结果、检查按钮、自动检查开关。
struct UpdateSection: View {
    var model: UpdateModel
    @Bindable var store: SettingsStore

    var body: some View {
        VStack(spacing: 8) {
            status
            HStack {
                Button("Check for Updates") { Task { await model.checkNow() } }
                    .disabled(model.phase == .checking)
                if model.availableRelease != nil {
                    Button("View Release…") { model.openAvailableRelease() }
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

    /// 一次只说一件事:正在检查 > 刚才没检查成 > 有新版本 > 已是最新。从没检查过就什么都不说。
    @ViewBuilder private var status: some View {
        if model.phase == .checking {
            HStack(spacing: 6) {
                ProgressView().controlSize(.small)
                Text("Checking for updates…")
            }
            .foregroundStyle(.secondary)
        } else if model.phase == .failed {
            Label("Couldn't check for updates. Try again later.", systemImage: "exclamationmark.triangle.fill")
                .foregroundStyle(Color.orange)
        } else if let release = model.availableRelease {
            Label("Version \(release.version.text) is available.", systemImage: "arrow.down.circle.fill")
                .foregroundStyle(Color.accentColor)
        } else if model.phase == .checked {
            Label("LyleClip is up to date.", systemImage: "checkmark.circle.fill")
                .foregroundStyle(Color.green)
        }
    }
}
