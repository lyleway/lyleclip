import Foundation

/// 自动检查更新的节奏:启动后稍等片刻再查,之后每天一次;没查成功(多半是没联网)就隔一小时再试。
enum UpdateSchedule {
    /// 启动时各项工作还在争抢资源,检查晚几秒对用户毫无影响。
    static let startupDelay: TimeInterval = 30
    static let interval: TimeInterval = 24 * 3600
    static let retryInterval: TimeInterval = 3600

    /// 启动后要等多久才做第一次检查:距上次成功的检查不满一天就等到满一天,但不短于 `startupDelay`。
    /// 记录的时间在未来(系统时间被改过)时按没查过处理,否则要等到那个时间才会检查。
    static func firstDelay(afterLastCheck lastCheck: Date?, now: Date) -> TimeInterval {
        guard let lastCheck, lastCheck <= now else { return startupDelay }
        return max(startupDelay, interval - now.timeIntervalSince(lastCheck))
    }
}
