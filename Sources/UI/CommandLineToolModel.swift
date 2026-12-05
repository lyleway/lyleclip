import Observation

/// 设置里命令行工具一项的状态与动作:界面只负责呈现它。
@MainActor @Observable
final class CommandLineToolModel {
    private(set) var status: CLIInstaller.Status
    /// 最近一次安装或卸载没成功的原因;下一次成功后清除。
    private(set) var failure: CLIInstaller.Failure?

    @ObservationIgnored private let installer: CLIInstaller

    init(installer: CLIInstaller) {
        self.installer = installer
        status = installer.status()
    }

    /// 要向用户说明的问题:操作失败的原因;或者位置本来就被别的文件占着,按钮也因此不出现。
    var problem: CLIInstaller.Failure? {
        failure ?? (status == .occupied ? .occupied : nil)
    }

    /// 装好了就卸掉,否则装上(指向别处的旧链接会改指当前这份)。
    func toggle() {
        do {
            if status == .installed { try installer.uninstall() } else { try installer.install() }
            failure = nil
        } catch {
            failure = error as? CLIInstaller.Failure ?? .systemError
        }
        status = installer.status()
    }
}
