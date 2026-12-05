import Foundation

/// 应用的身份信息。命令行进程的 `Bundle.main` 不是应用包(经符号链接启动时它指向链接所在的目录),
/// 所以需要它们的地方不能依赖 `Bundle.main`。
enum AppIdentity {
    /// 与 `Info.plist` 的 `CFBundleIdentifier` 一致,由测试保证。
    static let bundleID = "io.github.lyleway.lyleclip"

    /// 形如 "1.1.1 (20)"。设置的「关于」页与命令行的 `--version` 用同一种写法。
    static func versionDisplay(of bundle: Bundle) -> String {
        let info = bundle.infoDictionary
        return "\(info?["CFBundleShortVersionString"] as? String ?? "1.0") (\(info?["CFBundleVersion"] as? String ?? "1"))"
    }
}
