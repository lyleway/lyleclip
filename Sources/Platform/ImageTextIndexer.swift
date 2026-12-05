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

    private static let requeuedLargeImagesKey = "lyleclip.largeImagesRequeued"

    init(store: ClipStore, recognize: @escaping Recognizer) {
        self.store = store
        self.recognize = recognize
    }

    /// 让已识别的大图重新排队识别一次:它们的结果来自只读整图的版本,常常漏得很多,甚至整张读成"没有文字"。
    /// 每个用户只做一次;之后入库的大图本来就会切块读,再来一遍只是白耗电。
    func requeueLargeImagesOnce(defaults: UserDefaults = .standard) {
        guard !defaults.bool(forKey: Self.requeuedLargeImagesKey),
              (try? store.requeueRecognition(where: ImageTextRecognizer.readsInTiles(at:))) != nil
        else { return }
        defaults.set(true, forKey: Self.requeuedLargeImagesKey)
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
