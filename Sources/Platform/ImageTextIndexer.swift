import Foundation

/// 在后台给图片补齐文字识别结果,让截图可以按图中文字搜到。
/// 识别逐张串行执行,结果回到主线程写库:ClipStore 只允许主线程使用。
@MainActor
final class ImageTextIndexer {
    typealias Recognizer = @Sendable (URL) async -> String?

    private let store: ClipStore
    private let recognize: Recognizer
    private var task: Task<Void, Never>?
    /// 本次运行中识别失败的图片。不跳过它们,同一批失败的图片会被反复取出而永远轮不到后面的。
    private var failed: Set<Int64> = []

    private static let appliedRevisionKey = "lyleclip.recognitionRevision"

    init(store: ClipStore, recognize: @escaping Recognizer) {
        self.store = store
        self.recognize = recognize
    }

    /// 识别比上次运行时更完整了(`ImageTextRecognizer.revision` 变大):让已识别的图片重新识别一遍,
    /// 只有新版本才读得到的内容,老图片上才搜得到。每个版本只做一次;
    /// 之后入库的图片本来就按新版本识别,再来一遍只是白耗电。
    /// 「做过哪一版」记在偏好设置里,说的却是默认位置的历史库:换了数据目录运行(开发、冒烟测试)时不读不写,
    /// 否则临时库会替真实的历史把这一版记成做过,真实的老图片就再也等不到重新识别。
    func requeueOutdatedImages(
        defaults: UserDefaults = .standard,
        environment: [String: String] = ProcessInfo.processInfo.environment
    ) {
        guard !DataDirectory.isOverridden(environment: environment),
              defaults.integer(forKey: Self.appliedRevisionKey) < ImageTextRecognizer.revision,
              (try? store.requeueRecognizedImages()) != nil
        else { return }
        defaults.set(ImageTextRecognizer.revision, forKey: Self.appliedRevisionKey)
    }

    /// 启动时与每次采到新图片后调用。已有任务在跑时直接返回:它会把新图片一并处理。
    func start() {
        guard task == nil else { return }
        task = Task { await drain() }
    }

    /// 等待当前队列处理完,测试用。
    func waitUntilIdle() async {
        await task?.value
    }

    private func drain() async {
        // 取空队列的检查与清除 task 之间没有挂起点,start() 不会在两者之间插入而漏掉新图片
        defer { task = nil }
        while !Task.isCancelled {
            let pending = (try? store.imagesAwaitingRecognition(limit: failed.count + 1)) ?? []
            guard let next = pending.first(where: { !failed.contains($0.id) }) else { return }
            if let text = await recognize(next.url), (try? store.setRecognizedText(text, for: next.id)) != nil { continue }
            failed.insert(next.id)
        }
    }
}
