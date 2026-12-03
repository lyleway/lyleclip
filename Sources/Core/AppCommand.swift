import Foundation

/// `lyleclip://<命令>` 能触发的动作:快捷指令的「打开 URL」、Alfred、Raycast 与终端都靠它驱动 LyleClip。
/// 命令名是对外契约:可以新增,改名会让用户已有的自动化失效。
enum AppCommand: String, CaseIterable {
    case show
    case showCursor = "show-cursor"
    case toggle
    case settings
    case viewer
    /// 暂停与继续各自独立、可重复执行:自动化里"确保处于某个状态"不必先查询当前状态。
    case pause
    case resume

    static let scheme = "lyleclip"

    init?(url: URL) {
        guard url.scheme?.lowercased() == Self.scheme, let host = url.host?.lowercased() else { return nil }
        self.init(rawValue: host)
    }
}
