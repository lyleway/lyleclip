import Foundation
import Observation

/// 新版本的发现与提示:界面(关于页、菜单栏)只呈现它的状态。
/// 自动检查静悄悄地进行,失败了不打扰用户;只有用户亲手点「检查更新」时,失败才会显示出来。
@MainActor @Observable
final class UpdateModel {
    enum Phase: Equatable {
        /// 这次运行还没有检查过。
        case idle
        case checking
        /// 读到了结果;有没有新版本看 `availableRelease`。
        case checked
        case failed
    }

    private(set) var phase = Phase.idle
    /// 比当前版本新的发布。检查失败时沿用此前确知的情况,不让一次断网抹掉已经发现的新版本。
    private(set) var availableRelease: ReleaseInfo?

    private static let lastCheckKey = "lyleclip.updates.lastCheck"

    /// 当前版本读不出来时无从比较,宁可什么都不提示。
    @ObservationIgnored private let currentVersion: ReleaseVersion?
    @ObservationIgnored private let defaults: UserDefaults
    @ObservationIgnored private let isAutomaticEnabled: () -> Bool
    @ObservationIgnored private let fetchLatest: @Sendable () async throws -> ReleaseInfo?
    @ObservationIgnored private let openURL: (URL) -> Void
    @ObservationIgnored private let now: () -> Date
    @ObservationIgnored private let sleep: @Sendable (TimeInterval) async throws -> Void
    @ObservationIgnored private var automaticChecks: Task<Void, Never>?

    init(
        currentVersion: ReleaseVersion?,
        defaults: UserDefaults = .standard,
        isAutomaticEnabled: @escaping () -> Bool,
        fetchLatest: @escaping @Sendable () async throws -> ReleaseInfo?,
        openURL: @escaping (URL) -> Void,
        now: @escaping () -> Date = Date.init,
        sleep: @escaping @Sendable (TimeInterval) async throws -> Void = { try await Task.sleep(for: .seconds($0)) }
    ) {
        self.currentVersion = currentVersion
        self.defaults = defaults
        self.isAutomaticEnabled = isAutomaticEnabled
        self.fetchLatest = fetchLatest
        self.openURL = openURL
        self.now = now
        self.sleep = sleep
    }

    /// 按节奏在后台自动检查。已经在检查、或用户关闭了自动检查时什么都不做,可以放心重复调用。
    func startAutomaticChecks() {
        guard automaticChecks == nil, isAutomaticEnabled() else { return }
        automaticChecks = Task { await runAutomaticChecks() }
    }

    func stopAutomaticChecks() {
        automaticChecks?.cancel()
        automaticChecks = nil
    }

    /// 「自动检查更新」开关变化后调用:打开就开始按节奏检查;关闭就停下,并撤掉它带来的提示。
    func automaticChecksSettingDidChange() {
        if isAutomaticEnabled() {
            startAutomaticChecks()
        } else {
            stopAutomaticChecks()
            availableRelease = nil
            if phase != .checking { phase = .idle }
        }
    }

    /// 用户主动检查:立刻就问,不受节奏限制;没检查成功会明明白白告诉他。
    func checkNow() async {
        await refresh(userInitiated: true)
    }

    func openAvailableRelease() {
        if let release = availableRelease { openURL(release.url) }
    }

    // MARK: - Private

    private var lastCheck: Date? {
        let seconds = defaults.double(forKey: Self.lastCheckKey)
        return seconds > 0 ? Date(timeIntervalSince1970: seconds) : nil
    }

    private func runAutomaticChecks() async {
        var delay = UpdateSchedule.firstDelay(afterLastCheck: lastCheck, now: now())
        while !Task.isCancelled {
            do { try await sleep(delay) } catch { return }
            guard isAutomaticEnabled() else {
                automaticChecks = nil
                return
            }
            delay = await refresh(userInitiated: false) ? UpdateSchedule.interval : UpdateSchedule.retryInterval
        }
    }

    /// 返回是否读到了结果。已经有一次检查在进行时不再重复发出:它的结果同样是我们要的。
    /// 失败只对用户亲手发起的检查显示:后台检查没成功(多半是没联网)时界面保持原样,不凭空冒出一条警告。
    @discardableResult
    private func refresh(userInitiated: Bool) async -> Bool {
        guard phase != .checking else { return true }
        let before = phase
        phase = .checking
        do {
            let latest = try await fetchLatest()
            availableRelease = latest.flatMap(isNewer)
            phase = .checked
            defaults.set(now().timeIntervalSince1970, forKey: Self.lastCheckKey)
            return true
        } catch {
            if Task.isCancelled {
                // 只有关闭自动检查才会取消它:一切回到没检查过的样子
                phase = .idle
            } else {
                phase = userInitiated ? .failed : before
            }
            return false
        }
    }

    private func isNewer(_ release: ReleaseInfo) -> ReleaseInfo? {
        guard let currentVersion, release.version > currentVersion else { return nil }
        return release
    }
}
