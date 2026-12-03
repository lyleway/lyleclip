import AppKit

/// 轮询系统剪贴板的 changeCount:macOS 没有剪贴板变化通知,轮询是所有剪贴板管理器的通用做法。
/// 只比较一个整数,间隔 0.4s 时 CPU 开销可忽略;仅当 changeCount 变化才读取内容。
@MainActor
final class PasteboardMonitor {
    private static let pollInterval: TimeInterval = 0.4

    private let store: ClipStore
    private let settings: SettingsStore
    private let reader: PasteboardReader
    private var timer: Timer?
    private var lastChangeCount: Int
    private var compiledRules: ExclusionRules?
    private var policy = ExclusionPolicy(rules: ExclusionRules())

    private(set) var isPaused = false
    /// 一条新内容写入历史后触发,供图片文字识别等后续处理挂接。
    var didCapture: ((ClipDraft) -> Void)?

    init(store: ClipStore, settings: SettingsStore, reader: PasteboardReader = PasteboardReader()) {
        self.store = store
        self.settings = settings
        self.reader = reader
        lastChangeCount = reader.changeCount
    }

    func start() {
        stop()
        let timer = Timer(timeInterval: Self.pollInterval, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.poll() }
        }
        timer.tolerance = 0.15
        RunLoop.main.add(timer, forMode: .common)
        self.timer = timer
    }

    func stop() {
        timer?.invalidate()
        timer = nil
    }

    func setPaused(_ paused: Bool) {
        isPaused = paused
    }

    /// 单次轮询。唤出面板前会立即调用一次,让刚复制的内容不必等下一个定时器周期;测试也直接驱动它。
    func poll() {
        let changeCount = reader.changeCount
        guard changeCount != lastChangeCount else { return }
        let previousChangeCount = lastChangeCount
        lastChangeCount = changeCount
        guard !isPaused else { return }
        // 写入方先 clearContents 再 setString,而 setString 不会再改变 changeCount:
        // 恰好在两步之间读到空剪贴板时必须保留"未处理"状态,否则这条内容永远不会被采集。
        guard !reader.isEmpty else {
            lastChangeCount = previousChangeCount
            return
        }

        let frontmost = NSWorkspace.shared.frontmostApplication
        guard let snapshot = reader.snapshot(sourceBundleID: frontmost?.bundleIdentifier, sourceName: frontmost?.localizedName) else { return }
        refreshPolicyIfNeeded()
        guard let draft = ClipBuilder.draft(from: snapshot, policy: policy) else { return }
        do {
            try store.save(draft)
            didCapture?(draft)
            try store.trim(maxItems: settings.settings.maxItems, retentionDays: settings.settings.retentionDays)
        } catch {
            Log.error("capture failed: \(error)")
        }
    }

    /// 规则变化时才重新编译正则。
    private func refreshPolicyIfNeeded() {
        let rules = settings.settings.exclusion
        guard rules != compiledRules else { return }
        policy = ExclusionPolicy(rules: rules)
        compiledRules = rules
    }
}
