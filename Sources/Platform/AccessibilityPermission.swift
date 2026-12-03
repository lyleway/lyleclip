import AppKit
import ApplicationServices

/// 辅助功能授权。自动粘贴靠合成 ⌘V 实现,没有这项授权,系统会直接丢弃合成的按键。
enum AccessibilityPermission {
    static var isTrusted: Bool { AXIsProcessTrusted() }

    /// 用户点「授予权限…」后的完整流程:清掉本应用的旧记录 → 重新登记 → 打开系统设置里的授权列表。
    ///
    /// 不能只调用系统的授权引导接口,原因有两个:
    /// - 授权记录绑定代码签名。签名变过之后,列表里会残留一条失效记录(开关显示已开,实际不生效),
    ///   这时引导接口既不重新登记也不弹窗,点击毫无反应,所以必须先清掉旧记录。
    /// - 系统只在应用处于前台时才把引导弹窗显示出来,而面板不抢焦点,
    ///   所以最后一律直接打开授权列表,保证每次点击都有看得见的结果。
    @MainActor
    static func requestAccess(using steps: Steps = .system) async {
        guard !steps.isTrusted() else { return }
        await steps.resetOwnRecord()
        steps.register()
        steps.openSettingsPane()
    }

    /// 授权流程里依赖系统的动作。抽成闭包,先后顺序才能脱离真实系统来测试。
    struct Steps {
        var isTrusted: () -> Bool
        var resetOwnRecord: () async -> Void
        var register: () -> Void
        var openSettingsPane: () -> Void

        static let system = Steps(
            isTrusted: { AccessibilityPermission.isTrusted },
            resetOwnRecord: { await AccessibilityPermission.resetOwnRecord() },
            register: { AccessibilityPermission.register() },
            openSettingsPane: { AccessibilityPermission.openSettingsPane() }
        )
    }

    private static let settingsPaneURL = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")!
    /// 系统工具偶发卡住时按钮也不能失去响应,超时后直接结束它。
    private static let resetTimeout: TimeInterval = 3

    /// 让本应用出现在授权列表里;没有记录时才会新建,已有记录不会被改动。
    private static func register() {
        let promptKey = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
        _ = AXIsProcessTrustedWithOptions([promptKey: true] as CFDictionary)
    }

    /// 用系统自带的 tccutil 清除本应用的辅助功能记录,无需管理员权限。失败只记日志:
    /// 后面的登记和打开授权列表照常进行,用户仍可以在列表里手动处理。
    private static func resetOwnRecord() async {
        guard let bundleID = Bundle.main.bundleIdentifier else { return }
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/usr/bin/tccutil")
        process.arguments = ["reset", "Accessibility", bundleID]
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice
        await withCheckedContinuation { (finished: CheckedContinuation<Void, Never>) in
            process.terminationHandler = { exited in
                if exited.terminationStatus != 0 { Log.error("accessibility reset failed: status \(exited.terminationStatus)") }
                finished.resume()
            }
            do {
                try process.run()
            } catch {
                // 没有启动成功就不会触发 terminationHandler,必须在这里结束等待
                Log.error("accessibility reset failed to start: \(error)")
                finished.resume()
                return
            }
            DispatchQueue.global().asyncAfter(deadline: .now() + resetTimeout) {
                if process.isRunning { process.terminate() }
            }
        }
    }

    private static func openSettingsPane() {
        if !NSWorkspace.shared.open(settingsPaneURL) { Log.error("could not open the accessibility settings pane") }
    }
}
