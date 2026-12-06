import AppKit
import Foundation

/// `work` 在当前线程上消耗的 CPU 秒数。性能用例用它而不是墙钟:机器负载、并行的其他用例造成的等待不会算进来,
/// 只拦截代码自身的退化。被测代码必须在调用线程上同步执行。
func cpuSeconds(of work: () throws -> Void) rethrows -> Double {
    func now() -> Double { Double(clock_gettime_nsec_np(CLOCK_THREAD_CPUTIME_ID)) / 1_000_000_000 }
    let start = now()
    try work()
    return now() - start
}

extension RunLoop {
    /// 让运行循环至少转满 `interval` 秒。单次 `run(until:)` 遇到任何一次 `CFRunLoopStop`(合成事件的 `postEvent` 内部就会调用)
    /// 都会提前返回,等待被截短,界面还没落定测试就读到了旧状态。
    func spin(for interval: TimeInterval) {
        let deadline = Date(timeIntervalSinceNow: interval)
        while Date() < deadline { run(mode: .default, before: deadline) }
    }
}

/// 等到 `condition` 成立,最多 `timeout` 秒,返回条件最终是否成立。
/// 状态变化靠稍后才送达的回调落地:观察回调是主 actor 上的任务,测试函数占着主 actor 时只转运行循环送不出它,
/// 所以每一圈先 `Task.yield()` 让出主 actor,再转一小段运行循环处理窗口通知。固定时长的睡眠在机器忙时不够,闲时又白等。
/// 超时给得很宽:整套测试并行时别的用例会占着主线程好几秒(Intel 架构经 Rosetta 运行时更久),
/// 条件正常一两秒就成立,超时只在真的坏了的时候才会走到。
@MainActor
func waitUntil(timeout: TimeInterval = 60, _ condition: () -> Bool) async -> Bool {
    let deadline = Date(timeIntervalSinceNow: timeout)
    while !condition(), Date() < deadline {
        await Task.yield()
        turnRunLoop(for: 0.01)
    }
    return condition()
}

/// `RunLoop.current` 不能在 async 函数里直接用,转运行循环的动作放在同步函数里。
@MainActor
private func turnRunLoop(for interval: TimeInterval) {
    RunLoop.current.run(mode: .default, before: Date(timeIntervalSinceNow: interval))
}

/// 版本 1 发布时的结构原样保留在测试里:迁移与备份导入都必须能处理真实用户手里的旧库,这份定义永远不能改。
let shippedVersionOneSchema = [
    """
    CREATE TABLE clips(
        id INTEGER PRIMARY KEY AUTOINCREMENT, kind TEXT NOT NULL, content TEXT NOT NULL, search_text TEXT NOT NULL,
        title TEXT, hash TEXT NOT NULL, source_bundle_id TEXT, source_name TEXT, date REAL NOT NULL,
        image_file TEXT, rtf BLOB, html BLOB, byte_size INTEGER NOT NULL
    )
    """,
    "CREATE INDEX clips_date ON clips(date DESC)",
    "CREATE INDEX clips_hash ON clips(hash)",
    "CREATE TABLE lists(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, color TEXT NOT NULL, rules TEXT, position INTEGER NOT NULL)",
    """
    CREATE TABLE list_items(
        list_id INTEGER NOT NULL REFERENCES lists(id) ON DELETE CASCADE,
        clip_id INTEGER NOT NULL REFERENCES clips(id) ON DELETE CASCADE,
        PRIMARY KEY(list_id, clip_id)
    ) WITHOUT ROWID
    """,
    "CREATE INDEX list_items_clip ON list_items(clip_id)",
]

/// 内存数据库 + 临时图片目录(进程退出时统一删除)。
func makeStore() throws -> ClipStore {
    try ClipStore(databasePath: ":memory:", imagesDirectory: TestArtifacts.reserveDirectory())
}

func makeDraft(
    _ content: String,
    kind: ClipKind? = nil,
    source: String? = nil,
    date: Date = .now
) -> ClipDraft {
    let kind = kind ?? ContentClassifier.classify(content)
    return ClipDraft(
        kind: kind,
        content: content,
        hash: ClipBuilder.hash(kind: kind, content: content),
        sourceBundleID: source,
        sourceName: source,
        date: date
    )
}

/// 内容靠 `tag` 区分的图片草稿(不同 tag 得到不同哈希与图片文件)。
/// 不传 `imageData` 时文件内容只是 tag 的字节,不是真正的图片。
func makeImageDraft(_ tag: String, date: Date = .now, imageData: Data? = nil) -> ClipDraft {
    ClipDraft(
        kind: .image, content: "", hash: ClipBuilder.hash(kind: .image, content: tag),
        imageData: imageData ?? Data(tag.utf8), imageExtension: "png", date: date
    )
}

/// 导入器:默认不限数量与期限,按需传入以验证保留设置;应用名加前缀,便于断言来源。
@MainActor
func makeHistoryImporter(
    _ store: ClipStore,
    policy: ExclusionPolicy = ExclusionPolicy(rules: ExclusionRules()),
    maxItems: Int = 0,
    retentionDays: Int = 0,
    now: Date = .now
) -> HistoryImporter {
    HistoryImporter(
        store: store, policy: policy, maxItems: maxItems, retentionDays: retentionDays, now: now,
        appName: { "App \($0)" }
    )
}

func ids(_ items: [ClipItem]) -> [Int64] { items.map(\.id) }

/// 独立的 UserDefaults 域,测试之间与真实设置互不影响;plist 落在临时目录,进程退出时删除。
func makeIsolatedDefaults(name: String = TestArtifacts.makeDefaultsDomain()) -> UserDefaults {
    let defaults = UserDefaults(suiteName: name)!
    defaults.removePersistentDomain(forName: name)
    return defaults
}

/// 私有命名剪贴板:测试读写它,不会碰用户的系统剪贴板。
func makePasteboard() -> NSPasteboard {
    NSPasteboard(name: NSPasteboard.Name("io.github.lyleway.lyleclip.tests.\(UUID().uuidString)"))
}

/// 纯色小 PNG,足够作为"图片"类剪贴板内容。
func makePNGData(side: Int = 4, red: CGFloat = 1) -> Data {
    makePNGData(width: side, height: side, red: red)
}

/// 宽高可以不同的纯色 PNG。
func makePNGData(width: Int, height: Int, red: CGFloat = 1) -> Data {
    let rep = NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: width, pixelsHigh: height, bitsPerSample: 8, samplesPerPixel: 4,
        hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
    )!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    NSColor(red: red, green: 0, blue: 0, alpha: 1).setFill()
    NSRect(x: 0, y: 0, width: width, height: height).fill()
    NSGraphicsContext.restoreGraphicsState()
    return rep.representation(using: .png, properties: [:])!
}

/// 与 `makePNGData` 同样的纯色图,编码成 JPEG。
func makeJPEGData(side: Int = 8, red: CGFloat = 1) -> Data {
    NSBitmapImageRep(data: makePNGData(side: side, red: red))!.representation(using: .jpeg, properties: [:])!
}

/// 把图片数据写进已登记的临时目录(进程退出时统一删除),返回文件地址。
func writeTestImage(_ data: Data, pathExtension: String = "png") throws -> URL {
    let directory = TestArtifacts.reserveDirectory()
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let url = directory.appendingPathComponent("image.\(pathExtension)")
    try data.write(to: url)
    return url
}

func makeRTFData(_ text: String) -> Data {
    let attributed = NSAttributedString(string: text, attributes: [.font: NSFont.boldSystemFont(ofSize: 12)])
    return attributed.rtf(from: NSRange(location: 0, length: attributed.length), documentAttributes: [:]) ?? Data()
}

extension NSPasteboard {
    /// 用单一字符串内容覆盖剪贴板(会令 changeCount 变化)。
    func replace(with string: String, extraTypes: [NSPasteboard.PasteboardType] = []) {
        clearContents()
        setString(string, forType: .string)
        for type in extraTypes { setData(Data(), forType: type) }
    }
}
