import Observation

/// 持续观察一组 @Observable 属性:每次变化回调一次,并自动重新订阅。
///
/// `withObservationTracking` 只触发一次。手写"回调里再订阅"时,若外部每次显示面板都再订阅一次,
/// 上一轮还没触发的订阅会和新订阅并存,一次变化就回调 N 次(N = 面板显示过的次数)。
/// 这里用 `isArmed` 保证任意时刻最多一个订阅在等待,`start` 可以重复调用。
@MainActor
final class ObservationLoop {
    private let track: @MainActor () -> Void
    private let onChange: @MainActor () -> Void
    private var isRunning = false
    private var isArmed = false

    /// - Parameters:
    ///   - track: 读取需要观察的属性;其中读到的属性发生变化时触发 `onChange`。
    ///   - onChange: 变化发生后(新值已可读)在下一个主线程周期调用。
    init(track: @escaping @MainActor () -> Void, onChange: @escaping @MainActor () -> Void) {
        self.track = track
        self.onChange = onChange
    }

    func start() {
        isRunning = true
        arm()
    }

    /// 停止回调。已经在等待的那一次订阅会在触发时直接结束,不会再重新订阅。
    func stop() {
        isRunning = false
    }

    private func arm() {
        guard isRunning, !isArmed else { return }
        isArmed = true
        withObservationTracking {
            track()
        } onChange: { [weak self] in
            // onChange 发生在属性变更之前:延后到下个周期再读取新值并重新订阅
            Task { @MainActor in self?.handleChange() }
        }
    }

    private func handleChange() {
        isArmed = false
        guard isRunning else { return }
        onChange()
        arm()
    }
}
